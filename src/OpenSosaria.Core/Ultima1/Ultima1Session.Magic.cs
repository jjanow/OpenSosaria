using static OpenSosaria.Core.Ultima1Text;

namespace OpenSosaria.Core;

public enum Ultima1CastOutcome
{
    Exhausted,
    DungeonOnly,
    InvalidDirection,
    Failed,
    Projectile,
    RestoredHitPoints,
    RestoredFood,
    RemovedMonster,
    NoEffect,
    UnavailableHere,
    OpenedContainer,
    CreatedLadder,
    Teleported,
    CreatedField,
    DestroyedField
}

public sealed record Ultima1CastPrompt(string SpellName, string Text);

public sealed record Ultima1CastResult(Ultima1CastOutcome Outcome, string SpellName, string Text,
    Ultima1AttackResult? Projectile = null, ushort RemovedObjectFrame = 0);

public sealed partial class Ultima1Session
{
    private const int PrayerRestoredAmount = 15;
    private const int KillDamage = 9999;
    private const int SpellRange = 3;

    public Ultima1CastPrompt? CastPrompt { get; private set; }
    public Ultima1CastResult? LastCastResult { get; private set; }

    /// <summary>Casts the readied spell or opens the direction prompt for a projectile spell.</summary>
    public void StartCast()
    {
        if (settlement is not null)
        {
            BeginSettlementCommand();
            var catalogue = RequireText();
            FinishCast(new(Ultima1CastOutcome.UnavailableHere, "", catalogue.Read(CastRefused) + catalogue.Read(PrayerNoEffect)));
            return;
        }

        var dungeon = AreaEntry as Ultima1DungeonEntry;
        if (dungeon is null)
            BeginCommand();
        else
            BeginDungeonCommand();

        var text = RequireText();
        var spell = Character.SpellIndex;
        if (spell >= Ultima1DosSave.SpellCount)
            throw new InvalidDataException("The readied spell index has no rules.");

        LastCastResult = null;
        var name = text.ReadName(Ultima1NameList.Spells, spell);
        if (spell == Ultima1Spell.Prayer)
        {
            if (dungeon is null)
                CastPrayer(name, text);
            else
                CastInDungeon(dungeon, name, text, spell);
            return;
        }

        var quantity = Character.GetSpellQuantity(spell);
        if (quantity == 0)
        {
            FinishCast(new(Ultima1CastOutcome.Exhausted, name, text.Read(SpellExhausted)));
            return;
        }

        Character = Character.WithSpellQuantity(spell, (ushort)(quantity - 1));
        if (dungeon is not null)
            CastInDungeon(dungeon, name, text, spell);
        else if (spell is Ultima1Spell.MagicMissile or Ultima1Spell.Kill)
            CastPrompt = new(name, text.Read(CastDirectionPromptPrefix) + name + text.Read(CastDirectionPromptSuffix));
        else
            FinishCast(new(Ultima1CastOutcome.DungeonOnly, name, text.Read(SpellDungeonOnly)));
    }

    /// <summary>Completes a projectile spell. Null is an invalid key and Wait is the direction deadline.</summary>
    public Ultima1CastResult ChooseCastDirection(OverworldAction? direction)
    {
        var prompt = CastPrompt ?? throw new InvalidOperationException("The Cast direction prompt is closed.");
        var text = RequireText();
        var spell = Character.SpellIndex;
        if (direction is null)
        {
            Character = Character.WithSpellQuantity(spell, (ushort)(Character.GetSpellQuantity(spell) + 1));
            return FinishCast(new(Ultima1CastOutcome.InvalidDirection, prompt.SpellName, text.Read(CastInvalidDirection)));
        }

        var step = DirectionStep(direction.Value);
        var directionIndex = direction switch
        {
            OverworldAction.West => 1,
            OverworldAction.East => 2,
            OverworldAction.North => 3,
            OverworldAction.South => 4,
            _ => 0
        };
        var damage = spell == Ultima1Spell.MagicMissile ? RollMissileDamage() : KillDamage;
        var directionName = text.ReadName(Ultima1NameList.Directions, directionIndex);
        var message = (directionName.Length > 0 ? directionName + "\n" : "") +
            text.Read(spell == Ultima1Spell.MagicMissile ? MagicMissileCast : KillCast);
        if (Character.ClassIndex != Ultima1Class.Cleric && random.Roll(1, 100) >= unchecked((short)(Character.Wisdom + 50)))
            return FinishCast(new(Ultima1CastOutcome.Failed, prompt.SpellName, message + text.Read(SpellFailed)));

        var projectile = TraceShot(step, SpellRange, accuracy: 101, damage);
        return FinishCast(new(Ultima1CastOutcome.Projectile, prompt.SpellName, message, projectile));
    }

    private Ultima1CastResult FinishCast(Ultima1CastResult result, ushort? restoredFood = null)
    {
        CastPrompt = null;
        LastCastResult = result;
        idlePolls = 0;
        var area = areas.ActiveArea;
        var player = area.State.Player;
        if (restoredFood is ushort food)
            player = player with { Food = food };
        area.TakeStationaryTurn(player);
        return result;
    }

    private void CastPrayer(string name, Ultima1TextCatalogue text)
    {
        var prayer = text.ReadName(Ultima1NameList.Incantations, 0) + "\n";
        if ((short)Character.HitPoints < PrayerRestoredAmount)
        {
            Character = Character.WithHitPoints(PrayerRestoredAmount);
            FinishCast(new(Ultima1CastOutcome.RestoredHitPoints, name, prayer + text.Read(PrayerAnswered)));
            return;
        }

        if ((short)Food < PrayerRestoredAmount)
        {
            FinishCast(new(Ultima1CastOutcome.RestoredFood, name, prayer + text.Read(PrayerAnswered)),
                restoredFood: PrayerRestoredAmount);
            return;
        }

        if (random.Roll(1, 100) < 25)
        {
            for (var index = 1; index < objects.Count; index++)
            {
                var monster = objects[index];
                if (!IsHostile(monster.Frame) || !IsWithinAttackRange(monster, Position))
                    continue;

                // Prayer compacts the first object at the target's coordinates and leaves the DOS spawn count alone.
                var removedIndex = objects.Find((monster.X, monster.Y), start: 1);
                var frame = objects[removedIndex].Frame;
                objects.RemoveAt(removedIndex);
                FinishCast(new(Ultima1CastOutcome.RemovedMonster, name, prayer + text.Read(PrayerRemovedMonster),
                    RemovedObjectFrame: frame));
                return;
            }
        }
        FinishCast(new(Ultima1CastOutcome.NoEffect, name, prayer + text.Read(PrayerNoEffect)));
    }

    private int RollMissileDamage()
    {
        var damage = random.Roll(1, Character.Intelligence);
        return Character.WeaponIndex switch
        {
            Ultima1Weapon.Amulet => damage * 3 / 2,
            Ultima1Weapon.Wand => damage * 2,
            Ultima1Weapon.Staff or Ultima1Weapon.Triangle => damage * 3,
            _ => damage
        };
    }
}
