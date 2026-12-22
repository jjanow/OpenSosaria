using System.Globalization;

namespace OpenSosaria.Core;

public enum Ultima2InteriorDirection { East, South, West, North }
public readonly record struct Ultima2InteriorState(int Floor, Ultima2InteriorDirection Facing, int LightTurns);

internal enum Ultima2InteriorMessage
{
    Advance, Retreat, TurnLeft, TurnRight, Blocked, Trap, EscapedTrap, Dark, TorchBurnedOut,
    Ignite, NoTorch, Climb, Descend, NoLadder, Level, Chest, ChestGold, ChestTriLithium, ChestWeapon,
    AttackHit, AttackMiss, TorchBlownOut, StolenFood, StrongMagic,
    MagicMenu, SpellReady, Cast, NeedWandOrStaff, NoSpell, SpellFailed
}

internal sealed record Ultima2InteriorActor(byte X, byte Y, byte HitPoints, byte Monster, byte Floor,
    byte Selector = 0, byte CandidateX = 0, byte CandidateY = 0);

internal sealed record Ultima2InteriorMap(byte[] Cells, Ultima2InteriorActor[] Actors)
{
    public const int Width = 16;
    public const int Floors = 16;
    public static bool Contains(int floor, int x, int y) =>
        (uint)floor < Floors && (uint)x < Width && (uint)y < Width;

    public byte Cell(int floor, int x, int y) => Cells[(floor * Width + y) * Width + x];
    public void SetCell(int floor, int x, int y, byte cell) => Cells[(floor * Width + y) * Width + x] = cell;
}

internal sealed partial class Ultima2Surface
{
    private const int InteriorEntry = 5;
    private const int InteriorFoodCost = 10;
    private const int LightDuration = 150;
    private const byte MonsterBits = 0x07;
    private const byte OccupancyBits = 0x0F;
    private const byte Wall = 0x80;
    private const byte UpLadder = 0x10;
    private const byte DownLadder = 0x20;
    private const byte Chest = 0x40;
    private const int LastFloor = Ultima2InteriorMap.Floors - 1;

    internal Ultima2InteriorMap? InteriorMap { get; private set; }
    private int Floor { get; set; }
    private Ultima2InteriorDirection Facing { get; set; }
    private int LightTurns { get; set; }
    public Ultima2InteriorState? Interior => InteriorMap is null ? null : new(Floor, Facing, LightTurns);

    private (int X, int Y) Forward => Facing switch
    {
        Ultima2InteriorDirection.East => (1, 0),
        Ultima2InteriorDirection.South => (0, 1),
        Ultima2InteriorDirection.West => (-1, 0),
        _ => (0, -1)
    };

    private Ultima2SurfaceResult EnterInterior(Ultima2EarthArea destination)
    {
        var map = loadInterior?.Invoke(Planet, World, destination) ??
            throw new InvalidOperationException("The interior map loader is unavailable.");
        WriteEarthPlayerDisk(includeMap: true);
        entrySquare = (X, Y);
        InteriorMap = map;
        Area = destination;
        (X, Y) = (InteriorEntry, InteriorEntry);
        Floor = 0;
        Facing = Ultima2InteriorDirection.East;
        LightTurns = 0;
        return Ultima2SurfaceResult.Entered;
    }

    private Ultima2SurfaceResult StepInterior(Ultima2SurfaceCommand command)
    {
        LastDialogue = null;
        LastMerchantOutcome = null;
        var result = Ultima2SurfaceResult.Asleep;
        if (sleep > 0)
            sleep--;
        else
        {
            LastCommand = command;
            if (command is Ultima2SurfaceCommand.Ready or Ultima2SurfaceCommand.Wear or Ultima2SurfaceCommand.Magic)
                return BeginEquipment(command);

            result = command switch
            {
                Ultima2SurfaceCommand.North => MoveInterior(advance: true),
                Ultima2SurfaceCommand.South => MoveInterior(advance: false),
                Ultima2SurfaceCommand.West => TurnInterior(right: false),
                Ultima2SurfaceCommand.East => TurnInterior(right: true),
                Ultima2SurfaceCommand.Pass or Ultima2SurfaceCommand.PassLetter => Ultima2SurfaceResult.Passed,
                Ultima2SurfaceCommand.Climb => UseLadder(up: true),
                Ultima2SurfaceCommand.Descend => UseLadder(up: false),
                Ultima2SurfaceCommand.Get => OpenChest(),
                Ultima2SurfaceCommand.Ignite => IgniteTorch(),
                Ultima2SurfaceCommand.Attack => AttackInterior(),
                Ultima2SurfaceCommand.Cast => CastSpell(),
                Ultima2SurfaceCommand.Enter => Enter(0),
                Ultima2SurfaceCommand.Jump or Ultima2SurfaceCommand.Negate or Ultima2SurfaceCommand.Quit or
                Ultima2SurfaceCommand.View or Ultima2SurfaceCommand.Yell or Ultima2SurfaceCommand.Ztatus =>
                    SharedCommand(command),
                _ => Ultima2SurfaceResult.Blocked
            };
        }
        ReportRefusal(result);
        if (!IsDead && SharedPrompt is null)
            UpdateWorld(InteriorMap is null ? Map.Cell(X, Y) : InteriorMap.Cell(Floor, X, Y));
        return IsDead ? Ultima2SurfaceResult.Died : result;
    }

    private Ultima2SurfaceResult MoveInterior(bool advance)
    {
        AppendInteriorMessage(advance ? Ultima2InteriorMessage.Advance : Ultima2InteriorMessage.Retreat);
        var (dx, dy) = Forward;
        var nextX = X + (advance ? dx : -dx);
        var nextY = Y + (advance ? dy : -dy);
        if (!Ultima2InteriorMap.Contains(Floor, nextX, nextY))
            return InteriorReply(Ultima2SurfaceResult.Blocked, Ultima2InteriorMessage.Blocked);
        var cell = InteriorMap!.Cell(Floor, nextX, nextY);
        if (advance ? cell == Wall || (cell & OccupancyBits) != 0 : (cell & (Wall | OccupancyBits)) != 0)
            return InteriorReply(Ultima2SurfaceResult.Blocked, Ultima2InteriorMessage.Blocked);

        (X, Y) = (nextX, nextY);
        if (!advance || random() >= Floor)
            return Ultima2SurfaceResult.Moved;
        LightTurns = 0;
        AppendInteriorMessage(Ultima2InteriorMessage.Trap);
        Sound(Ultima2SoundCue.Trap, Ultima2EffectPicture.Cleared);
        for (var repeat = 0; repeat < 4; repeat++)
            Sound(Ultima2SoundCue.Damage, Ultima2EffectPicture.Cleared);
        if (Tools == 0)
        {
            Die();
            return Ultima2SurfaceResult.Died;
        }
        Tools--;
        return InteriorReply(Ultima2SurfaceResult.TrapEscaped, Ultima2InteriorMessage.EscapedTrap);
    }

    private Ultima2SurfaceResult TurnInterior(bool right)
    {
        Facing = (Ultima2InteriorDirection)(((int)Facing + (right ? 1 : 3)) % 4);
        return InteriorReply(Ultima2SurfaceResult.Turned, right ? Ultima2InteriorMessage.TurnRight : Ultima2InteriorMessage.TurnLeft);
    }

    private Ultima2SurfaceResult UseLadder(bool up)
    {
        AppendInteriorMessage(up ? Ultima2InteriorMessage.Climb : Ultima2InteriorMessage.Descend);
        if ((InteriorMap!.Cell(Floor, X, Y) & (up ? UpLadder : DownLadder)) == 0)
            return InteriorReply(Ultima2SurfaceResult.Blocked, Ultima2InteriorMessage.NoLadder);
        return ChangeFloor(up, magical: false);
    }

    private Ultima2SurfaceResult RefuseLadder(bool up)
    {
        AppendInteriorMessage(up ? Ultima2InteriorMessage.Climb : Ultima2InteriorMessage.Descend);
        return InteriorReply(Ultima2SurfaceResult.Blocked, Ultima2InteriorMessage.NoLadder);
    }

    private Ultima2SurfaceResult ChangeFloor(bool up, bool magical)
    {
        var deeper = up == (Area == Ultima2EarthArea.Tower);
        if (!deeper && Floor == 0)
            return ExitInterior();
        var destination = Floor + (deeper ? 1 : -1);
        // The retail physical ladder handler can address an unimported seventeenth floor.
        if (destination > LastFloor || magical && !MagicalLadderIsClear(destination))
            return magical ? MagicFailed() : InteriorReply(Ultima2SurfaceResult.Blocked, Ultima2InteriorMessage.NoLadder);
        Floor = destination;
        AppendInteriorMessage(Ultima2InteriorMessage.Level);
        if (interiorText is not null)
            LastDialogue += Floor.ToString("D2", CultureInfo.InvariantCulture);
        return Ultima2SurfaceResult.ChangedFloor;
    }

    private bool MagicalLadderIsClear(int floor)
    {
        // The DOS view leaves its last probe at the cell behind the player. Cast reuses it.
        var (dx, dy) = Forward;
        var x = X - dx;
        var y = Y - dy;
        return Ultima2InteriorMap.Contains(floor, x, y) && InteriorMap!.Cell(floor, x, y) == 0;
    }

    private Ultima2SurfaceResult ExitInterior()
    {
        InteriorMap = null;
        LightTurns = 0;
        return LeaveSettlement();
    }

    private Ultima2SurfaceResult IgniteTorch()
    {
        AppendInteriorMessage(Ultima2InteriorMessage.Ignite);
        if (Torches == 0)
            return InteriorReply(Ultima2SurfaceResult.NoTorch, Ultima2InteriorMessage.NoTorch);
        Torches--;
        LightTurns = LightDuration;
        return Ultima2SurfaceResult.TorchLit;
    }

    private Ultima2SurfaceResult OpenChest()
    {
        LastDialogue = exchangeText?.Invoke(Ultima2ExchangeMessage.Get);
        var map = InteriorMap!;
        if (map.Cell(Floor, X, Y) != Chest)
        {
            LastDialogue += exchangeText?.Invoke(Ultima2ExchangeMessage.NothingToGet);
            return Ultima2SurfaceResult.NothingToGet;
        }
        map.SetCell(Floor, X, Y, 0);
        AppendInteriorMessage(Ultima2InteriorMessage.Chest);
        if (Floor == LastFloor)
        {
            items[TriLithium] = (items[TriLithium] + 1) % StockLimit;
            return InteriorReply(Ultima2SurfaceResult.GotTriLithium, Ultima2InteriorMessage.ChestTriLithium);
        }
        if (random() >= 64)
        {
            var gold = PackedAmount(((random() & 31) + 2 * Floor) & 0x77);
            Trade.Gold = (Trade.Gold + gold) % GoldLimit;
            return InteriorReply(Ultima2SurfaceResult.GotGold, Ultima2InteriorMessage.ChestGold);
        }
        var weapon = Floor % 2 == 0;
        if (weapon)
            AppendInteriorMessage(Ultima2InteriorMessage.ChestWeapon);
        LastDialogue += exchangeText?.Invoke(weapon ? Ultima2ExchangeMessage.WeaponPile : Ultima2ExchangeMessage.ArmourPile);
        var id = random() & (weapon ? 7 : 3);
        if (id == 0)
        {
            LastDialogue += exchangeText?.Invoke(Ultima2ExchangeMessage.EmptyPile);
            return Ultima2SurfaceResult.EmptyPile;
        }
        AddStock(weapon ? Trade.Weapons : Trade.Armour, id, 1);
        return weapon ? Ultima2SurfaceResult.GotWeapon : Ultima2SurfaceResult.GotArmour;
    }

    private int AdjacentMonster()
    {
        var (dx, dy) = Forward;
        var x = X + dx;
        var y = Y + dy;
        return Array.FindLastIndex(InteriorMap!.Actors, actor => actor.Monster != 0 && actor.Floor == Floor &&
            actor.X == x && actor.Y == y);
    }

    private Ultima2SurfaceResult AttackInterior()
    {
        LastDialogue = combatText?.Invoke(Ultima2CombatMessage.AttackPrompt, 0);
        Sound(Ultima2SoundCue.Attack);
        var (dx, dy) = Forward;
        var map = InteriorMap!;
        if (!Ultima2InteriorMap.Contains(Floor, X + dx, Y + dy) ||
            (map.Cell(Floor, X + dx, Y + dy) & MonsterBits) == 0)
            return InteriorReply(Ultima2SurfaceResult.AttackMissed, Ultima2InteriorMessage.AttackMiss);
        var slot = AdjacentMonster();
        if (slot <= 0 || random() / 2 >= packedAttributes[(int)Ultima2Attribute.Agility])
            return InteriorReply(Ultima2SurfaceResult.AttackMissed, Ultima2InteriorMessage.AttackMiss);
        AppendInteriorMessage(Ultima2InteriorMessage.AttackHit);
        Sound(Ultima2SoundCue.Impact, Ultima2EffectPicture.HitMark, lastMonsterStep);
        var damage = unchecked((byte)(Weapon * AttackingWeaponDamage + packedAttributes[(int)Ultima2Attribute.Strength])) / 4;
        return DamageInteriorMonster(slot, damage);
    }

    private Ultima2SurfaceResult DamageInteriorMonster(int slot, int damage)
    {
        var map = InteriorMap!;
        var actor = map.Actors[slot];
        if (damage < actor.HitPoints)
        {
            map.Actors[slot] = actor with { HitPoints = (byte)(actor.HitPoints - damage) };
            return Ultima2SurfaceResult.AttackHit;
        }
        map.SetCell(actor.Floor, actor.X, actor.Y, (byte)(map.Cell(actor.Floor, actor.X, actor.Y) & ~OccupancyBits));
        map.Actors[slot] = actor with { HitPoints = 0, Monster = 0, Floor = 0 };
        var gold = PackedAmount((random() & 0x17) | 1);
        var experience = random() & 7;
        Trade.Gold = (Trade.Gold + gold) % GoldLimit;
        Experience = (Experience + experience) % ExperienceLimit;
        if (combatText is not null)
            LastDialogue += combatText(Ultima2CombatMessage.Killed, 0) + gold.ToString("D2", CultureInfo.InvariantCulture) +
                combatText(Ultima2CombatMessage.Experience, 0) + experience.ToString("D2", CultureInfo.InvariantCulture);
        return Ultima2SurfaceResult.ActorKilled;
    }

    private Ultima2SurfaceResult InteriorReply(Ultima2SurfaceResult result, Ultima2InteriorMessage message)
    {
        AppendInteriorMessage(message);
        return result;
    }

    private void AppendInteriorMessage(Ultima2InteriorMessage message, bool beeps = false)
    {
        if (interiorText is not null)
            LastDialogue += interiorText(message);
        if (beeps)
            DosSound(Ultima2SoundCue.Refused);
    }
}
