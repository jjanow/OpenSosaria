namespace OpenSosaria.Core;

/// <summary>A DOS clock reading as INT 21h function 2Ch reports it.</summary>
public readonly record struct Ultima1DosClock(byte Hour, byte Minute, byte Second, byte Hundredths);

/// <summary>A freshly built dungeon floor and the encounter random state its construction leaves behind.</summary>
public sealed class Ultima1DungeonFloorResult
{
    private readonly Ultima1DungeonCell[] cells;

    internal Ultima1DungeonFloorResult(Ultima1DungeonCell[] cells, ushort randomState)
    {
        this.cells = cells;
        RandomState = randomState;
    }

    /// <summary>The 121 cells in row-major order from the northwest: index <c>11 * y + x</c>.</summary>
    public ReadOnlySpan<Ultima1DungeonCell> Cells => cells;

    /// <summary>The encounter random state after the last placement draw.</summary>
    public ushort RandomState { get; }

    /// <summary>The cell at column <paramref name="x"/> and row <paramref name="y"/>.</summary>
    public Ultima1DungeonCell this[int x, int y]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(x);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Ultima1DungeonFloor.Side);
            ArgumentOutOfRangeException.ThrowIfNegative(y);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Ultima1DungeonFloor.Side);
            return cells[Ultima1DungeonFloor.Side * y + x];
        }
    }
}

/// <summary>Overrides the floor generator for a prepared encounter.</summary>
internal delegate Ultima1DungeonFloorResult Ultima1DungeonFloorBuilder(
    ushort rosterSeed, (int X, int Y) outside, int depth, (int X, int Y) position, Ultima1DosClock clock);

/// <summary>Builds Ultima I dungeon floors by the 1987 DOS retail rules.</summary>
public static class Ultima1DungeonFloor
{
    /// <summary>The floor is a square of this many cells per side, boundary walls included.</summary>
    public const int Side = 11;

    /// <summary>The shallowest depth.</summary>
    public const int MinimumDepth = 1;

    /// <summary>The deepest depth.</summary>
    public const int MaximumDepth = 10;

    /// <summary>Geometry: open floor.</summary>
    public const ushort Open = 0;

    /// <summary>Geometry: solid wall.</summary>
    public const ushort Wall = 1;

    /// <summary>Geometry: a door that looks like wall until it is found.</summary>
    public const ushort ConcealedDoor = 2;

    /// <summary>Geometry: a visible doorway.</summary>
    public const ushort Doorway = 3;

    /// <summary>Geometry: a ladder to the next depth.</summary>
    public const ushort DownLadder = 6;

    /// <summary>Geometry: a ladder to the previous depth, or to the surface from depth 1.</summary>
    public const ushort UpLadder = 7;

    /// <summary>Geometry: a force field.</summary>
    public const ushort ForceField = 8;

    /// <summary>Fixture: nothing.</summary>
    public const ushort NoFixture = 0;

    /// <summary>Fixture: a chest.</summary>
    public const ushort Chest = 4;

    /// <summary>Fixture: a coffin.</summary>
    public const ushort Coffin = 5;

    /// <summary>Creature index of a cell without a creature.</summary>
    public const short NoCreature = -1;

    /// <summary>Each pair of depths draws from its own band of this many creature types.</summary>
    public const int CreatureTypesPerBand = 5;

    internal const int ObstacleCount = 16;
    private const int MonsterPlacements = 3;
    private const int MonsterPlacementTries = 500;
    private const int FieldThreshold = 160;
    private const ushort ClockSeedMask = 0x0fff;
    private const ushort ClockSeedScramble = 0x91eb;
    private const ushort ClockSeedOffset = 0x06f1;

    private static readonly (int X, int Y) Entrance = (1, 1);
    private static readonly (int X, int Y) EntranceApproach = (1, 2);
    private static readonly (int X, int Y) NortheastLadder = (7, 3);
    private static readonly (int X, int Y) SouthwestLadder = (3, 7);

    /// <summary>Builds the floor at <paramref name="depth"/> of the dungeon entered at <paramref name="outside"/>.</summary>
    /// <param name="rosterSeed">The seed word saved with the character.</param>
    /// <param name="outside">The suspended outdoor coordinates of the dungeon entrance.</param>
    /// <param name="depth">The depth, 1 to 10.</param>
    /// <param name="position">The player's cell on the floor. No creature is placed on it.</param>
    /// <param name="clock">The DOS clock at construction. It decides containers and creatures, not geometry.</param>
    /// <param name="obstacleCells">Candidate obstacle coordinates in roll order. Even floors transpose each pair.</param>
    public static Ultima1DungeonFloorResult Build(
        ushort rosterSeed, (int X, int Y) outside, int depth, (int X, int Y) position, Ultima1DosClock clock,
        IReadOnlyList<(int X, int Y)> obstacleCells)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(depth, MinimumDepth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(depth, MaximumDepth);
        ArgumentNullException.ThrowIfNull(obstacleCells);
        if (obstacleCells.Count != ObstacleCount || obstacleCells.Any(cell => !IsObstacleCell(cell)))
            throw new ArgumentException("Expected 16 candidate cells inside the dungeon boundary.", nameof(obstacleCells));

        var geometry = new ushort[Side, Side];
        var fixture = new ushort[Side, Side];

        var random = new Ultima1Random(unchecked((ushort)(outside.X * 5 + outside.Y * 3 + depth * 17 + rosterSeed)));
        BuildGeometry(geometry, depth, random, obstacleCells);

        random.SetEncounterState(ClockSeed(clock));
        PlaceContainers(geometry, fixture, depth, random);
        PlaceLadders(geometry, depth);

        var cells = new Ultima1DungeonCell[Side * Side];
        for (var y = 0; y < Side; y++)
        {
            for (var x = 0; x < Side; x++)
                cells[Side * y + x] = new(geometry[x, y], NoCreature, fixture[x, y], 0);
        }

        var usedTypes = 0;
        for (var placement = 0; placement < MonsterPlacements; placement++)
            PlaceMonster(cells, depth, position, ref usedTypes, random);
        return new(cells, random.EncounterState);
    }

    private static void BuildGeometry(ushort[,] geometry, int depth, Ultima1Random random,
        IReadOnlyList<(int X, int Y)> obstacleCells)
    {
        for (var i = 0; i < Side; i++)
        {
            geometry[i, 0] = Wall;
            geometry[0, i] = Wall;
            geometry[Side - 1, i] = Wall;
            geometry[i, Side - 1] = Wall;
        }

        // DOS first sets pillars on the even rows of the even columns. The column pass below redraws every one.
        for (var x = 2; x <= 8; x += 2)
        {
            for (var y = 2; y <= 8; y += 2)
                geometry[x, y] = Wall;
        }

        // The roll returns 1 only for a raw draw of zero, so an even column is almost never open floor.
        for (var x = 2; x <= 8; x += 2)
        {
            for (var y = 1; y <= 9; y++)
                geometry[x, y] = (ushort)(random.Roll(1, 4) - 1);
        }

        for (var obstacle = 0; obstacle <= depth * 2; obstacle++)
        {
            var code = random.Roll(1, 255) > FieldThreshold ? ForceField : Wall;
            var (first, second) = obstacleCells[random.Roll(1, ObstacleCount) - 1];
            if ((depth & 1) != 0)
                geometry[first, second] = code;
            else
                geometry[second, first] = code;
        }
    }

    internal static bool IsObstacleCell((int X, int Y) cell) =>
        cell.X > 0 && cell.X < Side - 1 && cell.Y > 0 && cell.Y < Side - 1;

    private static ushort ClockSeed(Ultima1DosClock clock)
    {
        // Each field is shifted inside its own 8-bit register, so seconds from 32 up lose their top bit.
        var high = (byte)(clock.Hour << 1) + (byte)(clock.Second << 3);
        var low = (byte)(clock.Minute << 2) + clock.Hundredths;
        var mixed = unchecked((ushort)((high << 8) + low));
        return unchecked((ushort)(((mixed ^ ClockSeedScramble) & ClockSeedMask) + ClockSeedOffset));
    }

    private static void PlaceContainers(ushort[,] geometry, ushort[,] fixture, int depth, Ultima1Random random)
    {
        for (var container = 0; container <= depth; container++)
        {
            var kind = (ushort)(Chest + (random.Roll(1, 100) & 1));
            var x = random.Roll(10, 99) / 10;
            var y = random.Roll(10, 99) / 10;
            if (!BlocksContents(geometry[x, y]))
                fixture[x, y] = kind;
        }
    }

    // Ladders replace the geometry only. A container already on the cell stays.
    private static void PlaceLadders(ushort[,] geometry, int depth)
    {
        geometry[EntranceApproach.X, EntranceApproach.Y] = Open;
        var odd = (depth & 1) != 0;
        geometry[NortheastLadder.X, NortheastLadder.Y] = odd ? UpLadder : DownLadder;
        geometry[SouthwestLadder.X, SouthwestLadder.Y] = odd ? DownLadder : UpLadder;
        if (depth == MaximumDepth)
            geometry[NortheastLadder.X, NortheastLadder.Y] = Open;

        if (depth == MinimumDepth)
        {
            geometry[Entrance.X, Entrance.Y] = UpLadder;
            geometry[NortheastLadder.X, NortheastLadder.Y] = Open;
        }
    }

    internal static void PlaceMonster(Span<Ultima1DungeonCell> cells, int depth,
        (int X, int Y) position, ref int usedTypes, Ultima1Random random)
    {
        var tries = 0;
        int x;
        int y;
        while (true)
        {
            x = random.Roll(0, 242) % 9 + 1;
            y = random.Roll(0, 242) % 9 + 1;

            // A chest keeps creatures off its cell. A coffin does not.
            var cell = cells[Side * y + x];
            if (cell.CreatureIndex == NoCreature && !BlocksContents(cell.Geometry) && cell.Fixture != Chest)
                break;

            tries++;
            if (tries > MonsterPlacementTries)
                return;
        }

        // A cell found on the last permitted try is discarded as well.
        if (tries >= MonsterPlacementTries || (x, y) == position)
            return;

        int choice;
        do
        {
            choice = random.Roll(0, 49) / 10;
        }
        while ((usedTypes & (1 << choice)) != 0);

        ref var destination = ref cells[Side * y + x];
        destination = AddCreature(destination, depth, choice, ref usedTypes, random);
    }

    internal static Ultima1DungeonCell AddCreature(Ultima1DungeonCell cell, int depth, int choice,
        ref int usedTypes, Ultima1Random random)
    {
        usedTypes |= 1 << choice;
        var type = (depth - 1) / 2 * CreatureTypesPerBand + choice;
        return cell with
        {
            CreatureIndex = (short)type,
            HitPoints = (ushort)(random.Roll(1, depth * depth + 1) + 10 + type)
        };
    }

    internal static bool BlocksContents(ushort geometry) => geometry is Wall or ConcealedDoor or ForceField;
}
