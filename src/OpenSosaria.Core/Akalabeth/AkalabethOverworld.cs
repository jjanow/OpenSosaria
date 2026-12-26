namespace OpenSosaria.Core;

public enum AkalabethOverworldTile : byte
{
    OpenGround = 0,
    Mountain = 1,
    Square = 2,
    Town = 3,
    Dungeon = 4,
    Castle = 5
}

/// <summary>The generated retail surface map, with x increasing east and y increasing south.</summary>
public sealed class AkalabethOverworld
{
    public const int Size = 21;

    // Lowest packed RND state for each successive result of INT(RND(1)^5 * 4.5).
    private static ReadOnlySpan<ulong> TerrainBoundaries =>
    [
        0x803d7eaff3, 0x8059ac258f, 0x806c0f439b, 0x807a0a3c53
    ];

    // Lowest packed RND state for coordinates 2 through 20 in INT(RND(1) * 19 + 1).
    private static ReadOnlySpan<ulong> CoordinateBoundaries =>
    [
        0x7c579435e5, 0x7d579435e5, 0x7e21af286c, 0x7e579435e5, 0x7f06bca1af, 0x7f21af286c,
        0x7f3ca1af28, 0x7f579435e5, 0x7f7286bca1, 0x8006bca1af, 0x801435e50e, 0x8021af286c,
        0x802f286bca, 0x803ca1af28, 0x804a1af287, 0x80579435e5, 0x80650d7943, 0x807286bca1,
        0x8100000000
    ];

    private readonly AkalabethOverworldTile[] tiles;

    private AkalabethOverworld(AkalabethOverworldTile[] tiles, (int X, int Y) startingTown)
    {
        this.tiles = tiles;
        StartingTown = startingTown;
    }

    public (int X, int Y) StartingTown { get; }

    /// <summary>The tiles in row-major order, from the northwest corner.</summary>
    public ReadOnlySpan<AkalabethOverworldTile> Tiles => tiles;

    public AkalabethOverworldTile this[int x, int y]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(x);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Size);
            ArgumentOutOfRangeException.ThrowIfNegative(y);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Size);
            return tiles[y * Size + x];
        }
    }

    internal static AkalabethOverworld Restore(byte[] cells, (int X, int Y) startingTown) =>
        cells.Length == Size * Size && cells.All(cell => cell <= (byte)AkalabethOverworldTile.Castle)
            ? new([.. cells.Select(cell => (AkalabethOverworldTile)cell)], startingTown)
            : throw new InvalidDataException("The saved map is damaged.");

    internal static AkalabethOverworld Generate(ApplesoftRandom random, double luckyNumber, AkalabethOptions options)
    {
        options.SeedStartup(random, luckyNumber);

        const int last = Size - 1;
        var tiles = new AkalabethOverworldTile[Size * Size];
        for (var i = 0; i < Size; i++)
        {
            tiles[i] = tiles[last * Size + i] = AkalabethOverworldTile.Mountain;
            tiles[i * Size] = tiles[i * Size + last] = AkalabethOverworldTile.Mountain;
        }

        for (var x = 1; x < last; x++)
        {
            for (var y = 1; y < last; y++)
            {
                var terrain = (AkalabethOverworldTile)DrawAtBoundaries(random, TerrainBoundaries);
                // Applesoft evaluates both operands of AND for every interior tile.
                var removeTown = random.Rnd() > 0.5;
                tiles[y * Size + x] = terrain == AkalabethOverworldTile.Town && removeTown
                    ? AkalabethOverworldTile.OpenGround
                    : terrain;
            }
        }

        var castle = DrawPosition(random);
        tiles[castle.Y * Size + castle.X] = AkalabethOverworldTile.Castle;
        var town = DrawPosition(random);
        tiles[town.Y * Size + town.X] = AkalabethOverworldTile.Town;
        return new AkalabethOverworld(tiles, town);
    }

    private static (int X, int Y) DrawPosition(ApplesoftRandom random) =>
        (1 + DrawAtBoundaries(random, CoordinateBoundaries), 1 + DrawAtBoundaries(random, CoordinateBoundaries));

    private static int DrawAtBoundaries(ApplesoftRandom random, ReadOnlySpan<ulong> boundaries)
    {
        random.Rnd();
        var value = 0;
        foreach (var boundary in boundaries)
        {
            if (random.State < boundary)
            {
                break;
            }
            value++;
        }
        return value;
    }
}
