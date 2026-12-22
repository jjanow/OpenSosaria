using System.Globalization;

namespace OpenSosaria.Core;

/// <summary>The equipment or spell selection command waiting for a digit.</summary>
public sealed record Ultima2EquipmentPrompt(Ultima2SurfaceCommand Command, string? Text);

internal readonly record struct Ultima2CombatState(byte PackedStrength, byte PackedAgility, int Weapon,
    int Experience, int Torches, int Tools);

internal enum Ultima2CombatMessage
{
    ReadyMenu, WearMenu, WeaponName, ArmourName, WeaponNotOwned, ArmourNotOwned, NotAgile, NotStrong,
    WeaponReady, ArmourReady, AttackPrompt, Paralysed, DirectionExpired, Miss, Hit, Killed, Experience, MinaxRelocated
}

internal sealed partial class Ultima2Surface
{
    private const int EquipmentThresholdPerId = 8;
    private const int AttackingWeaponDamage = 8;
    private const int CannonDamageBit = 0x20;
    private const int ArmourChoices = 6;
    private const int Wand = 1;
    private const int Helm = 5;
    private const int ExperienceLimit = 10_000;
    private const byte RelocatedMinaxSelector = 0x84;

    public int Weapon { get; private set; } = combat.Weapon;
    public int Armour { get; private set; } = armour;
    public int Experience { get; private set; } = combat.Experience;
    public int Torches { get; private set; } = combat.Torches;
    public int Tools { get; private set; } = combat.Tools;
    public bool IsVictorious => Ending is not null;
    public Ultima2EquipmentPrompt? EquipmentPrompt { get; private set; }

    private Ultima2SurfaceResult BeginEquipment(Ultima2SurfaceCommand command)
    {
        var text = command == Ultima2SurfaceCommand.Magic ? interiorText?.Invoke(Ultima2InteriorMessage.MagicMenu) :
            combatText?.Invoke(command == Ultima2SurfaceCommand.Ready ? Ultima2CombatMessage.ReadyMenu : Ultima2CombatMessage.WearMenu, 0);
        EquipmentPrompt = new(command, text);
        return Ultima2SurfaceResult.AwaitingEquipmentInput;
    }

    public Ultima2SurfaceResult PressEquipmentKey(char key)
    {
        if (EquipmentPrompt is not { } prompt)
            throw new InvalidOperationException("No equipment choice is waiting for input.");
        if (key is < '0' or > '9')
            return Ultima2SurfaceResult.AwaitingEquipmentInput;
        if (prompt.Command == Ultima2SurfaceCommand.Magic)
            return ReadySpell(key - '0');

        var ready = prompt.Command == Ultima2SurfaceCommand.Ready;
        var id = key - '0';
        if (!ready && id > ArmourChoices)
            id = 0;
        var stock = ready ? Trade.Weapons : Trade.Armour;
        var attribute = packedAttributes[(int)(ready ? Ultima2Attribute.Agility : Ultima2Attribute.Strength)];
        var result = Ultima2SurfaceResult.EquipmentReady;
        Ultima2CombatMessage message;
        if (id != 0 && stock[id - 1] == 0)
        {
            result = Ultima2SurfaceResult.EquipmentNotOwned;
            message = ready ? Ultima2CombatMessage.WeaponNotOwned : Ultima2CombatMessage.ArmourNotOwned;
        }
        else if (id * EquipmentThresholdPerId >= attribute)
        {
            result = Ultima2SurfaceResult.InsufficientAttribute;
            message = ready ? Ultima2CombatMessage.NotAgile : Ultima2CombatMessage.NotStrong;
        }
        else
        {
            if (ready)
                Weapon = id;
            else
                Armour = id;
            message = ready ? Ultima2CombatMessage.WeaponReady : Ultima2CombatMessage.ArmourReady;
        }

        LastDialogue = combatText is null ? null : combatText(ready ? Ultima2CombatMessage.WeaponName :
            Ultima2CombatMessage.ArmourName, id) + combatText(message, 0);
        EquipmentPrompt = null;
        ReportRefusal(result);
        UpdateWorld(InteriorMap is null ? Map.Cell(X, Y) : InteriorMap.Cell(Floor, X, Y));
        return IsDead ? Ultima2SurfaceResult.Died : result;
    }

    private Ultima2SurfaceResult ParalysedAttack()
    {
        LastDialogue = combatText is null ? null : combatText(Ultima2CombatMessage.AttackPrompt, 0) +
            combatText(Ultima2CombatMessage.Paralysed, 0);
        return Ultima2SurfaceResult.ArmParalysed;
    }

    private Ultima2SurfaceResult ResolveAttack(int dx, int dy, bool firing = false)
    {
        var x = X + dx;
        var y = Y + dy;
        var actors = Map.Actors;
        var slot = Array.FindLastIndex(actors, actor => actor.Tile != 0 && actor.X == x && actor.Y == y);
        if (!firing && Area != Ultima2EarthArea.Surface)
            AlertGuards(Math.Max(slot, 0));

        report?.Invoke(firing ? Ultima2TurnEvent.CannonFires : Ultima2TurnEvent.PlayerAttacks);
        DosSound(firing ? Ultima2SoundCue.MonsterApproach : Ultima2SoundCue.Attack);
        if (slot <= 0 || !firing && random() / 2 >= packedAttributes[(int)Ultima2Attribute.Agility])
        {
            LastDialogue = combatText?.Invoke(Ultima2CombatMessage.Miss, 0);
            return Ultima2SurfaceResult.AttackMissed;
        }

        var actor = actors[slot];
        // The settled DOS rule uses this damage calculation for every target.
        var damage = firing ? random() | CannonDamageBit :
            unchecked((byte)(Weapon * AttackingWeaponDamage + packedAttributes[(int)Ultima2Attribute.Strength])) / 4;
        if (!firing)
            LastDialogue = combatText?.Invoke(Ultima2CombatMessage.Hit, 0);
        DosSound(Ultima2SoundCue.Impact, Ultima2EffectPicture.HitMark, (dx, dy));
        if (damage <= actor.HitPoints)
        {
            actor = actor with { HitPoints = (byte)(actor.HitPoints - damage) };
            if (actor.Tile == MinaxTile)
            {
                Map.SetCell(actor.X, actor.Y, actor.Ground);
                actor = actor with { X = actor.Y, Y = actor.X, Selector = RelocatedMinaxSelector };
                Map.SetCell(actor.X, actor.Y, actor.Tile);
                actors[slot] = actor;
                DosSound(Ultima2SoundCue.Transition, Ultima2EffectPicture.Inverted);
                if (combatText is not null)
                    LastDialogue += combatText(Ultima2CombatMessage.MinaxRelocated, 0);
                report?.Invoke(Ultima2TurnEvent.TargetHit);
                report?.Invoke(Ultima2TurnEvent.MinaxFlees);
                return Ultima2SurfaceResult.MinaxRelocated;
            }

            actors[slot] = actor;
            report?.Invoke(Ultima2TurnEvent.TargetHit);
            return Ultima2SurfaceResult.AttackHit;
        }

        Map.SetCell(actor.X, actor.Y, actor.Ground);
        if (actor.Tile == MinaxTile)
        {
            // The original transfers to its ending before clearing the actor or granting loot.
            report?.Invoke(Ultima2TurnEvent.TargetHit);
            BeginEnding();
            return Ultima2SurfaceResult.Victorious;
        }

        GiveLoot(actor.Tile);
        actors[slot] = actor with { X = 0, Y = 0, HitPoints = 0, Tile = 0, Ground = 0 };
        var packedGold = (random() & 0x17) | 1;
        var gold = (packedGold >> 4) * 10 + (packedGold & 15);
        var gainedExperience = (random() & 3) + 1;
        Trade.Gold = (Trade.Gold + gold) % GoldLimit;
        Experience = (Experience + gainedExperience) % ExperienceLimit;
        if (combatText is not null)
            LastDialogue += combatText(Ultima2CombatMessage.Killed, 0) + gold.ToString("D2", CultureInfo.InvariantCulture) +
                combatText(Ultima2CombatMessage.Experience, 0) + gainedExperience.ToString("D2", CultureInfo.InvariantCulture);
        report?.Invoke(Ultima2TurnEvent.TargetHit);
        return Ultima2SurfaceResult.ActorKilled;
    }

    private void GiveLoot(byte tile)
    {
        switch (tile)
        {
            case GuardTile:
                Keys = (Keys + 2) % StockLimit;
                break;
            case ThiefTile:
                if (random() < 64)
                    Tools = (Tools + 1) % StockLimit;
                var item = random() & 15;
                if (item != Ring)
                    items[item] = (items[item] + 1) % StockLimit;
                break;
            case FighterTile:
                if (random() < 64)
                    items[Helm] = (items[Helm] + 1) % StockLimit;
                Torches = (Torches + (random() & 3) + 1) % StockLimit;
                break;
            case WizardTile:
                var spellItem = Wand + (random() & 1);
                items[spellItem] = (items[spellItem] + 1) % StockLimit;
                break;
        }
    }
}
