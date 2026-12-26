namespace OpenSosaria.Core;

public enum AkalabethDungeonAction
{
    Unknown,
    Forward,
    TurnRight,
    TurnLeft,
    TurnAround,
    Climb,
    Attack,
    Pass,
    Statistics,
    TogglePause
}

public enum AkalabethDungeonOutcome
{
    Unrecognized,
    Moved,
    Blocked,
    Turned,
    Descended,
    Ascended,
    Exited,
    Fell,
    OpenedChest,
    Passed,
    Statistics,
    PauseChanged,
    Unavailable,
    RestartRequired,
    Attack
}

public enum AkalabethWeapon
{
    Hands,
    Rapier = 1,
    Axe = 2,
    Shield = 3,
    Bow = 4,
    Amulet = 5
}

public enum AkalabethWeaponResult
{
    Accepted,
    NotOwned,
    ClassRestricted
}

public enum AkalabethAmuletEffect
{
    UpLadder = 1,
    DownLadder,
    MagicAttack,
    Transformation
}

public enum AkalabethAttackOutcome
{
    Missed,
    Hit,
    Killed,
    UpLadder,
    DownLadder,
    Toad,
    Lizard,
    Backfire
}

public readonly record struct AkalabethAttackResult(AkalabethAttackOutcome Outcome, int? TargetType = null,
    int? TargetHitPoints = null, int GoldAward = 0);

public readonly record struct AkalabethChestReward(int Gold, string? ItemKey);

public enum AkalabethMonsterAction
{
    Missed,
    Hit,
    StoleFood,
    StoleItem,
    TheftStalled
}

public readonly record struct AkalabethMonsterEvent(int Type, AkalabethMonsterAction Action, int Amount = 0, int? Slot = null);

public readonly record struct AkalabethDungeonMonster(int Type, (int X, int Y) Position, int HitPoints, bool Active);

/// <summary>The current retail dungeon floor and the state retained between floors.</summary>
public sealed class AkalabethDungeon
{
    public const int Size = 11;
    internal const int MonsterTypes = 10;

    private const short Wall = 1;
    private const short Trap = 2;
    private const short Chest = 5;
    private const short DownLadder = 7;
    private const short UpLadder = 8;
    private const short Hole = 9;
    private static readonly double TrapThreshold = ApplesoftNumericInput.RoundForStorage(0.95);
    private static readonly double PassageThreshold = ApplesoftNumericInput.RoundForStorage(0.6);
    private static readonly double HoleThreshold = ApplesoftNumericInput.RoundForStorage(0.97);
    private static readonly double ChestThreshold = ApplesoftNumericInput.RoundForStorage(0.94);
    private static readonly double MonsterThreshold = ApplesoftNumericInput.RoundForStorage(0.4);
    private static readonly double DepthSeedFactor = ApplesoftNumericInput.RoundForStorage(31.4);

    private readonly short[] tiles = new short[Size * Size];
    private readonly AkalabethDungeonMonster[] monsters = new AkalabethDungeonMonster[MonsterTypes];
    private readonly ApplesoftRandom random;
    private readonly AkalabethPlayer player;
    private readonly double luckyNumber;
    private readonly int difficulty;
    private readonly AkalabethOptions options;

    internal AkalabethDungeon(ApplesoftRandom random, AkalabethPlayer player, double luckyNumber, int difficulty,
        AkalabethOptions options)
    {
        this.random = random;
        this.player = player;
        this.luckyNumber = luckyNumber;
        this.difficulty = difficulty;
        this.options = options;
        Monsters = Array.AsReadOnly(monsters);
    }

    public int Depth { get; private set; }
    public (int X, int Y) Position { get; private set; }
    public (int X, int Y) Facing { get; private set; }
    public IReadOnlyList<AkalabethDungeonMonster> Monsters { get; }

    /// <summary>The tiles in row-major order. The tens digit and above encode a monster type.</summary>
    public ReadOnlySpan<short> Tiles => tiles;

    public short this[int x, int y] => tiles[TileIndex(x, y)];

    public int PendingHitPoints { get; private set; }
    public AkalabethChestReward? LastChestReward { get; private set; }

    internal AkalabethDungeonSave ToSave() => new()
    {
        Depth = Depth, X = Position.X, Y = Position.Y, FacingX = Facing.X, FacingY = Facing.Y, PendingHitPoints = PendingHitPoints,
        Tiles = [.. tiles],
        Monsters = [.. monsters.Select(monster => new AkalabethMonsterSave(monster.Type, monster.Position.X, monster.Position.Y, monster.HitPoints, monster.Active))]
    };

    internal void Restore(AkalabethDungeonSave save)
    {
        // The rules look one cell ahead without asking, so the player stands inside the outer wall.
        if (save.Depth < 0 || save.X is < 1 or >= Size - 1 || save.Y is < 1 or >= Size - 1 || Math.Abs(save.FacingX) + Math.Abs(save.FacingY) != 1 ||
            save.Tiles.Length != tiles.Length || save.Monsters.Length != monsters.Length ||
            save.Monsters.Any(monster => monster.X is < 0 or >= Size || monster.Y is < 0 or >= Size))
            throw new InvalidDataException("The saved dungeon is damaged.");
        (Depth, Position, Facing, PendingHitPoints) = (save.Depth, (save.X, save.Y), (save.FacingX, save.FacingY), save.PendingHitPoints);
        save.Tiles.CopyTo(tiles, 0);
        for (var i = 0; i < monsters.Length; i++)
            monsters[i] = new(save.Monsters[i].Type, (save.Monsters[i].X, save.Monsters[i].Y), save.Monsters[i].HitPoints, save.Monsters[i].Active);
    }

    internal void Enter((int X, int Y) entrance)
    {
        Depth = 1;
        LastChestReward = null;
        Generate(entrance);
        Position = (1, 1);
        Facing = (1, 0);
    }

    internal AkalabethDungeonOutcome Climb((int X, int Y) entrance)
    {
        switch (this[Position.X, Position.Y])
        {
            case DownLadder:
            case Hole:
                Depth++;
                Generate(entrance);
                return AkalabethDungeonOutcome.Descended;
            case UpLadder when Depth > 1:
                Depth--;
                Generate(entrance);
                return AkalabethDungeonOutcome.Ascended;
            case UpLadder:
                Depth = 0;
                player.ChangeHitPoints(PendingHitPoints);
                PendingHitPoints = 0;
                return AkalabethDungeonOutcome.Exited;
            default:
                return AkalabethDungeonOutcome.Unrecognized;
        }
    }

    internal AkalabethDungeonOutcome Forward((int X, int Y) entrance)
    {
        var (x, y) = (Position.X + Facing.X, Position.Y + Facing.Y);
        var blocked = this[x, y] is Wall or >= 10;
        if (!blocked)
        {
            Position = (x, y);
        }

        switch (this[Position.X, Position.Y])
        {
            case Trap:
                player.ChangeHitPoints(-DrawInteger(Depth, 3));
                Depth++;
                Generate(entrance);
                return AkalabethDungeonOutcome.Fell;
            case Chest:
                SetTile(Position.X, Position.Y, 0);
                var draw = ApplesoftNumericInput.RoundForStorage(random.Rnd() * 5);
                var gold = Whole(draw * Depth + Depth);
                player.AddGold(gold);
                var slot = DrawInteger(AkalabethPlayer.RetailSlotCount);
                player.AddToSlot(slot, 1);
                LastChestReward = new(gold, player.ItemKeyAtSlot(slot));
                return AkalabethDungeonOutcome.OpenedChest;
            default:
                return blocked ? AkalabethDungeonOutcome.Blocked : AkalabethDungeonOutcome.Moved;
        }
    }

    internal AkalabethDungeonOutcome Rotate(AkalabethDungeonAction action)
    {
        var (x, y) = Facing;
        Facing = action switch
        {
            AkalabethDungeonAction.TurnRight => (-y, x),
            AkalabethDungeonAction.TurnLeft => (y, -x),
            _ => (-x, -y)
        };
        return AkalabethDungeonOutcome.Turned;
    }

    internal AkalabethAttackResult UseWeapon(AkalabethWeapon weapon, bool throwAxe = false)
    {
        if (throwAxe)
        {
            player.AddToSlot((int)AkalabethWeapon.Axe, -1);
        }

        var scale = weapon switch
        {
            AkalabethWeapon.Hands => 0,
            AkalabethWeapon.Rapier => 10,
            AkalabethWeapon.Axe => 5,
            AkalabethWeapon.Shield => 1,
            AkalabethWeapon.Bow => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(weapon))
        };
        return ResolvePlayerAttack(scale, ranged: throwAxe || weapon == AkalabethWeapon.Bow);
    }

    internal bool LastAmuletChargeSpent { get; private set; }

    internal AkalabethAttackResult UseAmulet(AkalabethAmuletEffect choice = AkalabethAmuletEffect.UpLadder)
    {
        LastAmuletChargeSpent = false;
        if (player.Class == AkalabethClass.Fighter)
        {
            choice = (AkalabethAmuletEffect)DrawInteger(4, 1);
        }
        else if (random.Rnd() > 0.75)
        {
            player.AddToSlot((int)AkalabethWeapon.Amulet, -1);
            LastAmuletChargeSpent = true;
        }

        switch (choice)
        {
            case AkalabethAmuletEffect.DownLadder:
                SetTile(Position.X, Position.Y, DownLadder);
                return new(AkalabethAttackOutcome.DownLadder);
            case AkalabethAmuletEffect.MagicAttack:
                return ResolvePlayerAttack(10 + Depth, ranged: true);
            case AkalabethAmuletEffect.Transformation:
                return TransformPlayer();
            default:
                // The retail dispatch also falls through to the up ladder on a draw of 1.
                SetTile(Position.X, Position.Y, UpLadder);
                return new(AkalabethAttackOutcome.UpLadder);
        }
    }

    private AkalabethAttackResult TransformPlayer()
    {
        switch (DrawInteger(3, 1))
        {
            case 2:
                player.BecomeLizard();
                return new(AkalabethAttackOutcome.Lizard);
            case 3:
                player.HalveHitPoints();
                return new(AkalabethAttackOutcome.Backfire);
            default:
                // The retail dispatch falls through to toad when the draw rounds to 1.
                player.BecomeToad();
                return new(AkalabethAttackOutcome.Toad);
        }
    }

    private AkalabethAttackResult ResolvePlayerAttack(int scale, bool ranged)
    {
        var type = ranged ? ScanForTarget() : MonsterMarker(Position.X + Facing.X, Position.Y + Facing.Y);
        var penalty = ApplesoftNumericInput.TruncateWorking(random.Rnd() * 25);
        var accuracy = ApplesoftNumericInput.TruncateWorking(player.Attributes.Dexterity - penalty);
        if (type < 1 || accuracy < type + Depth)
        {
            return new(AkalabethAttackOutcome.Missed, type > 0 ? type : null);
        }

        var weaponDamage = ApplesoftNumericInput.RoundForStorage(random.Rnd() * scale);
        var strengthDamage = ApplesoftNumericInput.TruncateWorking(player.Attributes.Strength / 5);
        var damage = ApplesoftNumericInput.RoundForStorage(weaponDamage + strengthDamage);
        var monster = monsters[type - 1];
        var hitPoints = StoreActiveMonsterHitPoints(Whole(monster.HitPoints - damage));
        var killed = hitPoints < 1;
        var award = killed ? type + Depth : 0;
        if (killed)
        {
            player.AddGold(award);
            var (x, y) = monster.Position;
            SetTile(x, y, checked((short)(this[x, y] - 10 * type)));
        }

        monsters[type - 1] = monster with { HitPoints = hitPoints, Active = monster.Active && !killed };
        if (killed || !options.KillOnlyExitHitPoints)
            PendingHitPoints += type * Depth / 2;
        return new(killed ? AkalabethAttackOutcome.Killed : AkalabethAttackOutcome.Hit, type, hitPoints, award);
    }

    private int ScanForTarget()
    {
        var (x, y) = Position;
        for (var distance = 1; distance <= 5; distance++)
        {
            x += Facing.X;
            y += Facing.Y;
            if (x is < 1 or > 9 || y is < 0 or > 9)
            {
                break;
            }

            var type = MonsterMarker(x, y);
            if (type > 0)
            {
                return type;
            }
        }
        return 0;
    }

    private int MonsterMarker(int x, int y) => Whole(this[x, y] / 10d);

    private void Generate((int X, int Y) entrance)
    {
        var seed = ApplesoftNumericInput.RoundForStorage(-Math.Abs(luckyNumber) - entrance.X * 10);
        seed = ApplesoftNumericInput.RoundForStorage(seed - entrance.Y * 1000);
        var depthOffset = ApplesoftNumericInput.TruncateWorking(Depth * DepthSeedFactor);
        random.Rnd(ApplesoftNumericInput.TruncateWorking(seed + depthOffset));

        Array.Clear(tiles);
        const int last = Size - 1;
        for (var i = 0; i < Size; i++)
        {
            SetTile(i, 0, Wall);
            SetTile(i, last, Wall);
            SetTile(0, i, Wall);
            SetTile(last, i, Wall);
        }

        for (var x = 2; x < last; x += 2)
        {
            for (var y = 1; y < last; y++)
            {
                SetTile(x, y, Wall);
            }
        }

        for (var x = 2; x < last; x += 2)
        {
            for (var y = 1; y < last; y += 2)
            {
                WritePair(x, y, Trap, TrapThreshold);
                WritePair(y, x, 3, PassageThreshold);
                WritePair(x, y, 4, PassageThreshold);
                WritePair(y, x, Hole, HoleThreshold);
                WritePair(x, y, Chest, ChestThreshold);
            }
        }

        SetTile(2, 1, 0);
        var even = Depth % 2 == 0;
        SetTile(3, 7, even ? UpLadder : DownLadder);
        SetTile(7, 3, even ? DownLadder : UpLadder);
        if (Depth == 1)
        {
            SetTile(1, 1, UpLadder);
            SetTile(7, 3, 0);
        }

        PlaceMonsters();
    }

    private void WritePair(int x, int y, short tile, double threshold)
    {
        if (random.Rnd() > threshold)
        {
            SetTile(x, y, tile);
        }
        if (random.Rnd() > threshold)
        {
            SetTile(y, x, tile);
        }
    }

    private void PlaceMonsters()
    {
        for (var type = 1; type <= MonsterTypes; type++)
        {
            var position = monsters[type - 1].Position;
            var hitPoints = (int)checked((short)(type + 3 + Depth));
            var draw = random.Rnd();
            var active = type - 2 <= Depth && draw <= MonsterThreshold;
            if (active)
            {
                do
                {
                    position = (DrawInteger(9, 1), DrawInteger(9, 1));
                }
                while (this[position.X, position.Y] != 0 || position == Position);

                SetTile(position.X, position.Y, (short)(10 * type));
                var startingHitPoints = options.PlaybookDifficultyScaling
                    ? checked((2 * type + 2 * Depth) * difficulty)
                    : 2 * type + 2 * Depth * difficulty;
                hitPoints = StoreActiveMonsterHitPoints(startingHitPoints);
            }
            monsters[type - 1] = new(type, position, hitPoints, active);
        }
    }

    // Optional scaling can exceed the retail integer range at depths the retail game still supports.
    private int StoreActiveMonsterHitPoints(int hitPoints) =>
        options.PlaybookDifficultyScaling ? hitPoints : checked((short)hitPoints);

    internal AkalabethMonsterEvent? ActMonster(int index)
    {
        var monster = monsters[index];
        if (!monster.Active)
        {
            return null;
        }

        var (x, y) = monster.Position;
        var (dx, dy) = (Position.X - x, Position.Y - y);
        var distanceSquared = dx * dx + dy * dy;
        var inRange = distanceSquared <= 1;
        var withdrawing = monster.HitPoints < Depth * difficulty;
        if (!withdrawing)
        {
            if (inRange)
            {
                return Attack(monster.Type);
            }
            if (monster.Type == 8 && distanceSquared < 9)
            {
                return null;
            }
        }

        var direction = withdrawing ? -1 : 1;
        var stepX = Math.Sign(dx) * direction;
        var stepY = Math.Sign(dy) * direction;
        if (stepY != 0 && !BlocksMonster(x, y + stepY))
        {
            stepX = 0;
        }
        else
        {
            stepY = 0;
            if (stepX != 0 && BlocksMonster(x + stepX, y))
            {
                return Stay(index, monster, withdrawing, inRange);
            }
        }

        var marker = 10 * monster.Type;
        SetTile(x, y, (short)(this[x, y] - marker));
        var destination = (X: x + stepX, Y: y + stepY);
        if (destination == Position)
        {
            return null;
        }

        SetTile(destination.X, destination.Y, (short)(this[destination.X, destination.Y] + marker));
        monsters[index] = monster with { Position = destination };
        return destination == monster.Position ? Stay(index, monster, withdrawing, inRange) : null;
    }

    private AkalabethMonsterEvent? Stay(int index, AkalabethDungeonMonster monster, bool withdrawing, bool inRange)
    {
        if (withdrawing)
        {
            if (inRange)
            {
                return Attack(monster.Type);
            }
            monsters[index] = monster with { HitPoints = StoreActiveMonsterHitPoints(monster.HitPoints + monster.Type + Depth) };
        }
        return null;
    }

    private AkalabethMonsterEvent Attack(int type)
    {
        if (type is 2 or 7 && random.Rnd() >= 0.5)
        {
            if (type == 7)
            {
                player.HalveFood();
                return new(type, AkalabethMonsterAction.StoleFood, Slot: 0);
            }
            return StealItem(type);
        }

        var accuracy = ApplesoftNumericInput.RoundForStorage(random.Rnd() * 20);
        accuracy = ApplesoftNumericInput.RoundForStorage(accuracy - Math.Sign(player.GetSlot(3)));
        accuracy = ApplesoftNumericInput.RoundForStorage(accuracy - player.Attributes.Stamina);
        accuracy = ApplesoftNumericInput.RoundForStorage(accuracy + type);
        accuracy += Depth;
        if (accuracy < 0)
        {
            return new(type, AkalabethMonsterAction.Missed);
        }

        var damage = DrawInteger(type, Depth);
        player.ChangeHitPoints(-damage);
        return new(type, AkalabethMonsterAction.Hit, damage);
    }

    private AkalabethMonsterEvent StealItem(int type)
    {
        var hasItem = false;
        for (var slot = 0; slot < AkalabethPlayer.RetailSlotCount; slot++)
        {
            hasItem |= player.GetSlot(slot) >= 1;
        }
        if (!hasItem)
        {
            // The retail retry loop cannot complete when all inventory slots hold less than one unit.
            return new(type, AkalabethMonsterAction.TheftStalled);
        }

        int target;
        do
        {
            target = DrawInteger(AkalabethPlayer.RetailSlotCount);
        }
        while (player.GetSlot(target) < 1);

        player.AddToSlot(target, -1);
        return new(type, AkalabethMonsterAction.StoleItem, 1, target);
    }

    private bool BlocksMonster(int x, int y) => this[x, y] is Wall or Trap or >= 10;

    private int DrawInteger(int scale, int offset = 0)
    {
        var draw = ApplesoftNumericInput.TruncateWorking(random.Rnd() * scale);
        return Whole(offset == 0 ? draw : ApplesoftNumericInput.RoundForStorage(draw) + offset);
    }

    private static int Whole(double value) => (int)Math.Floor(ApplesoftNumericInput.TruncateWorking(value));

    private void SetTile(int x, int y, short tile) => tiles[TileIndex(x, y)] = tile;

    private static int TileIndex(int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Size);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Size);
        return y * Size + x;
    }
}
