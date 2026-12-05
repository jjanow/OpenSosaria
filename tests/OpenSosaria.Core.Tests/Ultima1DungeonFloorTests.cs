namespace OpenSosaria.Core.Tests;

public sealed class Ultima1DungeonFloorTests
{
    private const int Side = Ultima1DungeonFloor.Side;
    private static readonly Ultima1DosClock Noon = new(12, 0, 0, 0);

    public static TheoryData<int> Depths => [.. Enumerable.Range(1, 10)];

    // Digests are FNV-1a 64 over the 484 cell words in row-major order and then the random state, low byte first.
    // The expected values come from the 1987 DOS retail floor routine.
    [Theory]
    [InlineData(0x0000, 0, 0, 1, 1, 1, 0, 0, 0, 0, 0xe375, 0xd07b1d30ff0f0a17UL)]
    [InlineData(0xffff, 167, 155, 1, 1, 1, 23, 59, 59, 99, 0xe54a, 0xa8a96e860073680fUL)]
    [InlineData(0x04d2, 40, 40, 1, 9, 9, 0, 0, 0, 0, 0x355d, 0x2efb232dbe3109d6UL)]
    [InlineData(0x04d2, 40, 40, 1, 9, 9, 12, 0, 0, 0, 0xbff4, 0x236f2d30022de711UL)]
    [InlineData(0x1234, 40, 40, 2, 3, 7, 12, 34, 56, 78, 0x9a4d, 0x8d039f2aa7175e86UL)]
    [InlineData(0xabcd, 100, 20, 3, 7, 3, 6, 5, 4, 3, 0xa645, 0x969a2ffadca89f19UL)]
    [InlineData(0x8000, 20, 100, 4, 3, 7, 18, 30, 31, 50, 0x4b48, 0x1467f78656278e52UL)]
    [InlineData(0x0001, 130, 120, 5, 7, 3, 0, 59, 32, 0, 0x3da8, 0xd7bd1848b8617635UL)]
    [InlineData(0x7fff, 83, 77, 6, 3, 7, 9, 9, 9, 9, 0x64b9, 0x333298ea51242ba7UL)]
    [InlineData(0x04d2, 84, 78, 7, 7, 3, 21, 45, 0, 99, 0xc839, 0x3a248aae71eb1f81UL)]
    [InlineData(0xffff, 0, 155, 8, 3, 7, 1, 2, 3, 4, 0xe144, 0x8889f6b2516222d5UL)]
    [InlineData(0x0000, 167, 0, 9, 7, 3, 13, 13, 13, 13, 0x490b, 0x55fa91d1c48f10bcUL)]
    [InlineData(0xbeef, 61, 39, 10, 3, 7, 23, 0, 59, 0, 0x23cd, 0x47c7f4be65188be6UL)]
    [InlineData(0x0101, 12, 140, 10, 5, 5, 0, 0, 0, 99, 0x74c7, 0xd9fcbf1df01d1f0fUL)]
    public void MatchesTheOriginalFloorAndRandomState(
        ushort rosterSeed, int outsideX, int outsideY, int depth, int x, int y,
        byte hour, byte minute, byte second, byte hundredths, ushort randomState, ulong digest)
    {
        var floor = Ultima1DungeonFloor.Build(
            rosterSeed, (outsideX, outsideY), depth, (x, y), new(hour, minute, second, hundredths));

        Assert.Equal(randomState, floor.RandomState);
        Assert.Equal(digest, Digest(floor));
    }

    [Theory]
    [MemberData(nameof(Depths))]
    public void SurroundsEveryFloorWithWall(int depth)
    {
        foreach (var floor in Sample(depth))
        {
            Assert.Equal(Side * Side, floor.Cells.Length);
            for (var i = 0; i < Side; i++)
            {
                Assert.Equal(Ultima1DungeonFloor.Wall, floor[i, 0].Geometry);
                Assert.Equal(Ultima1DungeonFloor.Wall, floor[i, Side - 1].Geometry);
                Assert.Equal(Ultima1DungeonFloor.Wall, floor[0, i].Geometry);
                Assert.Equal(Ultima1DungeonFloor.Wall, floor[Side - 1, i].Geometry);
                Assert.Equal(new Ultima1DungeonCell(Ultima1DungeonFloor.Wall, -1, 0, 0), floor[i, 0]);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Depths))]
    public void PutsLaddersOnTheirFixedCells(int depth)
    {
        foreach (var floor in Sample(depth))
        {
            var odd = depth % 2 == 1;
            var up = depth == 1 ? (X: 1, Y: 1) : odd ? (X: 7, Y: 3) : (X: 3, Y: 7);
            var down = odd ? (X: 3, Y: 7) : (X: 7, Y: 3);
            Assert.Equal(Ultima1DungeonFloor.UpLadder, floor[up.X, up.Y].Geometry);
            Assert.Equal(1, Count(floor, Ultima1DungeonFloor.UpLadder));
            Assert.Equal(Ultima1DungeonFloor.Open, floor[1, 2].Geometry);
            if (depth == 10)
            {
                Assert.Equal(0, Count(floor, Ultima1DungeonFloor.DownLadder));
                Assert.Equal(Ultima1DungeonFloor.Open, floor[7, 3].Geometry);
            }
            else
            {
                Assert.Equal(Ultima1DungeonFloor.DownLadder, floor[down.X, down.Y].Geometry);
                Assert.Equal(1, Count(floor, Ultima1DungeonFloor.DownLadder));
            }

            if (depth == 1)
                Assert.Equal(Ultima1DungeonFloor.Open, floor[7, 3].Geometry);
        }
    }

    [Theory]
    [MemberData(nameof(Depths))]
    public void KeepsGeometryWhenOnlyTheClockOrPositionChanges(int depth)
    {
        var first = Ultima1DungeonFloor.Build(0x2468, (52, 61), depth, (1, 1), new(8, 15, 20, 40));
        var second = Ultima1DungeonFloor.Build(0x2468, (52, 61), depth, (5, 5), new(19, 2, 47, 93));
        var repeat = Ultima1DungeonFloor.Build(0x2468, (52, 61), depth, (1, 1), new(8, 15, 20, 40));

        Assert.Equal(Geometry(first), Geometry(second));
        Assert.NotEqual(Digest(first), Digest(second));
        Assert.Equal(first.Cells.ToArray(), repeat.Cells.ToArray());
        Assert.Equal(first.RandomState, repeat.RandomState);
    }

    [Fact]
    public void ChangesGeometryWithTheSeedTheOutsideCellAndTheDepth()
    {
        var floor = Geometry(Ultima1DungeonFloor.Build(100, (30, 40), 3, (1, 1), Noon));

        Assert.NotEqual(floor, Geometry(Ultima1DungeonFloor.Build(101, (30, 40), 3, (1, 1), Noon)));
        Assert.NotEqual(floor, Geometry(Ultima1DungeonFloor.Build(100, (31, 40), 3, (1, 1), Noon)));
        Assert.NotEqual(floor, Geometry(Ultima1DungeonFloor.Build(100, (30, 41), 3, (1, 1), Noon)));
        Assert.NotEqual(floor, Geometry(Ultima1DungeonFloor.Build(100, (30, 40), 5, (1, 1), Noon)));

        // The geometry seed is one sum, so inputs with the same total share a layout.
        Assert.Equal(floor, Geometry(Ultima1DungeonFloor.Build(105, (29, 40), 3, (1, 1), Noon)));
    }

    [Fact]
    public void DropsTheClockBitsTheOriginalSeedDrops()
    {
        var noon = Ultima1DungeonFloor.Build(0x04d2, (40, 40), 4, (1, 1), Noon);
        var seconds = Ultima1DungeonFloor.Build(0x04d2, (40, 40), 4, (1, 1), new(0, 0, 59, 0));
        var later = Ultima1DungeonFloor.Build(0x04d2, (40, 40), 4, (1, 1), new(12, 0, 0, 1));

        Assert.Equal(noon.Cells.ToArray(), seconds.Cells.ToArray());
        Assert.Equal(noon.RandomState, seconds.RandomState);
        Assert.NotEqual(noon.RandomState, later.RandomState);
    }

    [Theory]
    [MemberData(nameof(Depths))]
    public void PlacesContentsOnlyWhereTheOriginalAllows(int depth)
    {
        var band = (depth - 1) / 2 * Ultima1DungeonFloor.CreatureTypesPerBand;
        foreach (var position in new[] { (1, 1), (5, 5), (9, 3) })
        {
            foreach (var floor in Sample(depth, position))
            {
                var types = new List<int>();
                for (var y = 0; y < Side; y++)
                {
                    for (var x = 0; x < Side; x++)
                    {
                        var cell = floor[x, y];
                        var blocked = cell.Geometry is Ultima1DungeonFloor.Wall or Ultima1DungeonFloor.ConcealedDoor
                            or Ultima1DungeonFloor.ForceField;
                        Assert.Contains(cell.Fixture, new[]
                        {
                            Ultima1DungeonFloor.NoFixture, Ultima1DungeonFloor.Chest, Ultima1DungeonFloor.Coffin
                        });
                        if (cell.Fixture != Ultima1DungeonFloor.NoFixture)
                            Assert.False(blocked);

                        if (cell.CreatureIndex == Ultima1DungeonFloor.NoCreature)
                        {
                            Assert.Equal(0, cell.HitPoints);
                            continue;
                        }

                        Assert.False(blocked);
                        Assert.NotEqual(Ultima1DungeonFloor.Chest, cell.Fixture);
                        Assert.NotEqual(position, (x, y));
                        Assert.InRange(cell.CreatureIndex, band, band + Ultima1DungeonFloor.CreatureTypesPerBand - 1);
                        Assert.InRange(cell.HitPoints, cell.CreatureIndex + 11, cell.CreatureIndex + 11 + depth * depth);
                        types.Add(cell.CreatureIndex);
                    }
                }

                Assert.InRange(types.Count, 0, 3);
                Assert.Equal(types.Count, types.Distinct().Count());
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void RejectsDepthsOutsideTheDungeon(int depth) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Ultima1DungeonFloor.Build(0, (0, 0), depth, (1, 1), Noon));

    private static List<Ultima1DungeonFloorResult> Sample(int depth, (int X, int Y)? position = null)
    {
        var floors = new List<Ultima1DungeonFloorResult>();
        ushort[] seeds = [0, 0xffff, 0x1357, 0x9bdf];
        (int X, int Y)[] outside = [(10, 12), (150, 30), (20, 140), (160, 150)];
        for (var i = 0; i < seeds.Length; i++)
        {
            for (var tick = 0; tick < 25; tick++)
            {
                floors.Add(Ultima1DungeonFloor.Build(seeds[i], outside[i], depth, position ?? (1, 1),
                    new((byte)(tick % 24), (byte)(tick * 7 % 60), (byte)(tick * 13 % 60), (byte)(tick * 31 % 100))));
            }
        }

        return floors;
    }

    private static int Count(Ultima1DungeonFloorResult floor, ushort geometry)
    {
        var count = 0;
        foreach (var cell in floor.Cells)
        {
            if (cell.Geometry == geometry)
                count++;
        }

        return count;
    }

    private static ushort[] Geometry(Ultima1DungeonFloorResult floor)
    {
        var geometry = new ushort[floor.Cells.Length];
        for (var i = 0; i < geometry.Length; i++)
            geometry[i] = floor.Cells[i].Geometry;

        return geometry;
    }

    private static ulong Digest(Ultima1DungeonFloorResult floor)
    {
        var hash = 0xcbf29ce484222325UL;
        foreach (var cell in floor.Cells)
        {
            Add(cell.Geometry);
            Add(unchecked((ushort)cell.CreatureIndex));
            Add(cell.Fixture);
            Add(cell.HitPoints);
        }

        Add(floor.RandomState);
        return hash;

        void Add(ushort word)
        {
            hash = (hash ^ (byte)word) * 0x100000001b3UL;
            hash = (hash ^ (byte)(word >> 8)) * 0x100000001b3UL;
        }
    }
}
