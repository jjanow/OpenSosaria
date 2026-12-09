using System.Text.Json;
using SkiaSharp;
using OpenSosaria.Core;
using OpenSosaria.Data;
using static OpenSosaria.Core.Ultima1DungeonFloor;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima1DosDungeonViewTests
{
    // Made-up tables with the same shape as the imported ones.
    private static Ultima1DosDungeonArt Art(params Ultima1DosDungeonStroke[][] extra)
    {
        var pictures = Enumerable.Range(0, Ultima1DosDungeonArt.PictureCount)
            .Select(i => i < extra.Length ? extra[i] : Array.Empty<Ultima1DosDungeonStroke>()).ToArray();
        return new Ultima1DosDungeonArt([0, 60, 100, 120, 130, 140], [0, 30, 50, 60, 66, 70], [130, 110, 100, 90, 80],
            pictures).Validate();
    }

    private static Ultima1DungeonCell[,] Floor()
    {
        var cells = new Ultima1DungeonCell[Side, Side];
        for (var x = 0; x < Side; x++)
        for (var y = 0; y < Side; y++)
            cells[x, y] = new(x is 0 or Side - 1 || y is 0 or Side - 1 ? Wall : Open, NoCreature, NoFixture, 0);
        return cells;
    }

    private static Ultima1DosDungeonView Compose(Ultima1DosDungeonArt art, Ultima1DungeonCell[,] cells,
        (int X, int Y) position, OverworldAction facing)
    {
        var view = new Ultima1DosDungeonView(art);
        view.Compose(p => (uint)p.X < Side && (uint)p.Y < Side ? cells[p.X, p.Y] : new(Wall, NoCreature, NoFixture, 0),
            position, facing);
        return view;
    }

    private static byte At(Ultima1DosDungeonView view, int x, int y) =>
        view.Pixels[(y - 8) * Ultima1DosDungeonView.Width + x - 8];

    [Fact]
    public void FrontWallAtDistanceOneSpansTheSecondEdge()
    {
        var cells = Floor();
        cells[5, 2] = new(Wall, NoCreature, NoFixture, 0);
        var view = Compose(Art(), cells, (5, 1), OverworldAction.South);
        // Depth 1: left 16 + 60, right 303 - 60, top 8 + 30, bottom 151 - 30.
        Assert.Equal(Ultima1DosDungeonView.LineColour, At(view, 76, 38));
        Assert.Equal(Ultima1DosDungeonView.LineColour, At(view, 243, 121));
        Assert.Equal(0, At(view, 160, 80));
    }

    [Fact]
    public void PictureMovesPlotDotsAndFarRowsShiftByFive()
    {
        Ultima1DosDungeonStroke[] dots = [new(true, -64, -64), new(true, 64, -64)];
        var cells = Floor();
        cells[5, 3] = new(Open, 0, NoFixture, 20);
        var near = Compose(Art(dots), cells, (5, 2), OverworldAction.South);
        Assert.Equal(Ultima1DosDungeonView.LineColour, At(near, 96, 66));
        Assert.Equal(Ultima1DosDungeonView.LineColour, At(near, 224, 66));
        Assert.Equal(new[] { 0 }, near.Names);

        // A creature at distance 4 uses row 3: shift 3 and baseline 90.
        cells[5, 3] = new(Open, NoCreature, NoFixture, 0);
        cells[5, 6] = new(Open, 0, NoFixture, 20);
        var far = Compose(Art(dots), cells, (5, 2), OverworldAction.South);
        Assert.Equal(Ultima1DosDungeonView.LineColour, At(far, 152, 82));
    }

    [Fact]
    public void ForceFieldUsesItsOwnColourAndDoesNotStopSight()
    {
        var cells = Floor();
        cells[5, 2] = new(ForceField, NoCreature, NoFixture, 0);
        cells[5, 4] = new(Wall, NoCreature, NoFixture, 0);
        var view = Compose(Art(), cells, (5, 1), OverworldAction.South);
        Assert.Contains(Ultima1DosDungeonView.FieldColour, view.Pixels.ToArray());
        // The wall three cells ahead is still drawn at depth 3.
        Assert.Equal(Ultima1DosDungeonView.LineColour, At(view, 160, 68));
    }

    /// <summary>
    /// Compares the composer with replays of the original routine. Generate the replay file with
    /// tools/scripts/ultima1_dungeon_view_replay.py and import a module from the same OUT.EXE.
    /// </summary>
    [Fact]
    public void MatchesRetailReplaysWhenProvided()
    {
        var replayPath = Environment.GetEnvironmentVariable("OPENSOSARIA_U1_DUNGEON_REPLAY");
        var modulePath = Environment.GetEnvironmentVariable("OPENSOSARIA_U1_MODULE");
        if (string.IsNullOrEmpty(replayPath) || string.IsNullOrEmpty(modulePath))
            return;

        var art = Ultima1DosArt.Load(modulePath).Dungeon ?? throw new InvalidDataException("No dungeon view tables.");
        using var document = JsonDocument.Parse(File.ReadAllBytes(replayPath));
        var failures = new List<string>();
        var count = 0;
        foreach (var replay in document.RootElement.EnumerateArray())
        {
            count++;
            var cells = new Ultima1DungeonCell[Side, Side];
            var grid = replay.GetProperty("grid");
            for (var x = 0; x < Side; x++)
            for (var y = 0; y < Side; y++)
            {
                var words = grid[x][y].EnumerateArray().Select(word => word.GetInt32()).ToArray();
                cells[x, y] = new((ushort)words[0], (short)words[1], (ushort)words[2], (ushort)words[3]);
            }
            var facing = Enum.Parse<OverworldAction>(replay.GetProperty("facing").GetString()!);
            var view = Compose(art, cells, (replay.GetProperty("x").GetInt32(), replay.GetProperty("y").GetInt32()), facing);
            var expected = Convert.FromHexString(replay.GetProperty("pixels").GetString()!);
            var names = replay.GetProperty("names").EnumerateArray().Select(name => name.GetInt32());
            var differing = Enumerable.Range(0, expected.Length).Count(i => expected[i] != view.Pixels[i]);
            if (differing != 0 || !names.SequenceEqual(view.Names))
                failures.Add($"{replay.GetProperty("name").GetString()}: {differing} pixels, names " +
                    $"[{string.Join(',', names)}] vs [{string.Join(',', view.Names)}]");
        }
        Assert.True(failures.Count == 0, $"{failures.Count} of {count} replays differ:\n" + string.Join('\n', failures.Take(40)));
    }

    /// <summary>
    /// Matches DOSBox-X EGA screenshots (640 by 400) of the original. The floor contents depend on the DOS clock,
    /// so each capture is compared with every one of the 4,096 content seeds and every cell of the floor; a
    /// capture passes when some floor gives the identical view. OPENSOSARIA_U1_DUNGEON_CAPTURES names a JSON
    /// file: {"module", "rosterSeed", "outsideX", "outsideY", "captures": [{"png", "depth", "facing", "entry": [x, y]}]}.
    /// </summary>
    [Fact]
    public void MatchesDosBoxCapturesWhenProvided()
    {
        var listPath = Environment.GetEnvironmentVariable("OPENSOSARIA_U1_DUNGEON_CAPTURES");
        if (string.IsNullOrEmpty(listPath))
            return;
        using var list = JsonDocument.Parse(File.ReadAllBytes(listPath));
        var root = list.RootElement;
        var module = root.GetProperty("module").GetString()!;
        var art = Ultima1DosArt.Load(module).Dungeon ?? throw new InvalidDataException("No dungeon view tables.");
        using var rulesFile = File.OpenRead(Path.Combine(module, "data/rule-table/base/surface-rules.json"));
        using var rules = JsonDocument.Parse(rulesFile);
        var obstacles = rules.RootElement.GetProperty("dungeonObstacles").EnumerateArray()
            .Select(cell => (cell.GetProperty("x").GetInt32(), cell.GetProperty("y").GetInt32())).ToArray();
        var seed = (ushort)root.GetProperty("rosterSeed").GetInt32();
        var outside = (root.GetProperty("outsideX").GetInt32(), root.GetProperty("outsideY").GetInt32());
        var report = new List<string>();
        var failed = false;
        foreach (var capture in root.GetProperty("captures").EnumerateArray())
        {
            var png = capture.GetProperty("png").GetString()!;
            var expected = ReadCapture(Path.Combine(Path.GetDirectoryName(listPath)!, png));
            var depth = capture.GetProperty("depth").GetInt32();
            var facing = Enum.Parse<OverworldAction>(capture.GetProperty("facing").GetString()!);
            var entry = capture.GetProperty("entry").EnumerateArray().Select(value => value.GetInt32()).ToArray();
            var best = expected.Length;
            var matches = new HashSet<string>();
            foreach (var clock in Clocks())
            {
                var floor = Ultima1DungeonFloor.Build(seed, outside, depth, (entry[0], entry[1]), clock, obstacles);
                var cells = new Ultima1DungeonCell[Side, Side];
                for (var x = 0; x < Side; x++)
                for (var y = 0; y < Side; y++)
                    cells[x, y] = floor[x, y];
                for (var x = 1; x < Side - 1; x++)
                for (var y = 1; y < Side - 1; y++)
                {
                    if (cells[x, y].Geometry is Wall or ConcealedDoor)
                        continue;
                    var view = Compose(art, cells, (x, y), facing);
                    var differing = 0;
                    for (var i = 0; i < expected.Length && differing < best + 1; i++)
                        differing += expected[i] == view.Pixels[i] ? 0 : 1;
                    best = Math.Min(best, differing);
                    if (differing == 0)
                        matches.Add($"({x},{y})");
                }
            }
            // Creatures move after the floor is built, so a capture with a creature may match no built floor.
            // With "position" given, try the built containers and geometry with one creature of each type ahead.
            if (matches.Count == 0 && capture.TryGetProperty("position", out var at))
            {
                var position = (X: at[0].GetInt32(), Y: at[1].GetInt32());
                var (dx, dy) = facing switch
                {
                    OverworldAction.North => (0, -1), OverworldAction.South => (0, 1),
                    OverworldAction.West => (-1, 0), _ => (1, 0)
                };
                foreach (var clock in Clocks())
                {
                    var floor = Ultima1DungeonFloor.Build(seed, outside, depth, (entry[0], entry[1]), clock, obstacles);
                    var cells = new Ultima1DungeonCell[Side, Side];
                    for (var x = 0; x < Side; x++)
                    for (var y = 0; y < Side; y++)
                        cells[x, y] = floor[x, y] with { CreatureIndex = NoCreature };
                    for (var distance = 1; distance <= 5; distance++)
                    {
                        var (cx, cy) = (position.X + distance * dx, position.Y + distance * dy);
                        if ((uint)cx >= Side || (uint)cy >= Side || cells[cx, cy].Geometry is Wall or ConcealedDoor)
                            break;
                        var original = cells[cx, cy];
                        for (short kind = 0; kind < 25; kind++)
                        {
                            cells[cx, cy] = original with { CreatureIndex = kind };
                            var view = Compose(art, cells, position, facing);
                            if (expected.AsSpan().SequenceEqual(view.Pixels))
                                matches.Add($"({position.X},{position.Y}) with creature {kind} at {distance}");
                        }
                        cells[cx, cy] = original;
                    }
                }
            }
            failed |= matches.Count == 0;
            report.Add($"{png}: {(matches.Count > 0 ? "identical at " + string.Join(' ', matches) : $"closest differs in {best} pixels")}");
        }
        File.WriteAllLines(listPath + ".report.txt", report);
        Assert.False(failed, string.Join('\n', report));
    }

    private static IEnumerable<Ultima1DosClock> Clocks()
    {
        // The content seed keeps the low three hour bits, the low second bit and the low byte of 4 * minute + hundredths.
        for (var hour = 0; hour < 8; hour++)
        for (var second = 0; second < 2; second++)
        for (var low = 0; low < 256; low++)
        {
            var minute = Math.Min(low / 4, 59);
            yield return new((byte)hour, (byte)minute, (byte)second, (byte)(low - 4 * minute));
        }
    }

    private static byte[] ReadCapture(string path)
    {
        using var bitmap = SKBitmap.Decode(path) ?? throw new InvalidDataException(path);
        var pixels = new byte[Ultima1DosDungeonView.Width * Ultima1DosDungeonView.Height];
        var scale = bitmap.Width / 320;
        for (var y = 0; y < Ultima1DosDungeonView.Height; y++)
        for (var x = 0; x < Ultima1DosDungeonView.Width; x++)
        {
            var colour = bitmap.GetPixel((x + 8) * scale, (y + 8) * bitmap.Height / 200);
            pixels[y * Ultima1DosDungeonView.Width + x] = (colour.Red, colour.Green, colour.Blue) switch
            {
                (0, 0, 0) => 0,
                (255, 255, 255) => Ultima1DosDungeonView.LineColour,
                (255, 85, 85) => Ultima1DosDungeonView.FieldColour,
                _ => 255
            };
        }
        return pixels;
    }
}
