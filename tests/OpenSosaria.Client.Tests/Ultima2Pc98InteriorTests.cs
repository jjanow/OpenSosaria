using System.IO.Compression;
using System.Text.Json;
using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima2Pc98InteriorTests
{
    /// <summary>
    /// Compares whole views with replays of the original's own redraw routine. Create the replays with
    /// tools/scripts/ultima2_pc98_interior_replay.py and import a module with the same Program disk's pack.
    /// </summary>
    [Fact]
    public void Pc98InteriorsMatchOriginalReplaysWhenProvided()
    {
        var replayPath = Environment.GetEnvironmentVariable("OPENSOSARIA_U2_PC98_INTERIOR_REPLAY");
        var modulePath = Environment.GetEnvironmentVariable("OPENSOSARIA_U2_PC98_MODULE");
        if (string.IsNullOrEmpty(replayPath) || string.IsNullOrEmpty(modulePath))
            return;

        var art = Ultima2Pc98Presentation.Load(modulePath) ?? throw new InvalidDataException("No PC-9801 pack.");
        using var stream = new GZipStream(File.OpenRead(replayPath), CompressionMode.Decompress);
        using var document = JsonDocument.Parse(stream);
        var maps = document.RootElement.GetProperty("maps").EnumerateArray()
            .Select(item => new Ultima2DosMap(16, 16, 16, Inflate(item))).ToArray();
        var failures = new List<string>();
        var count = 0;
        foreach (var replay in document.RootElement.GetProperty("cases").EnumerateArray())
        {
            count++;
            var state = new Ultima2InteriorState(Number("floor"),
                Enum.Parse<Ultima2InteriorDirection>(replay.GetProperty("facing").GetString()!), Number("light"));
            var actual = Ultima2Pc98InteriorPixels.Draw(art, maps[Number("map")], (Number("x"), Number("y")), state);
            var expected = Inflate(replay.GetProperty("pixels"));
            Assert.Equal(expected.Length, actual.Length);
            var differing = expected.Where((color, index) => color != actual[index]).Count();
            if (differing != 0)
                failures.Add($"{replay.GetProperty("label").GetString()}: {differing} pixels");

            int Number(string name) => replay.GetProperty(name).GetInt32();
        }
        var captions = document.RootElement.GetProperty("captions").EnumerateArray().ToArray();
        using var canvas = new Ultima2Pc98Canvas(art);
        using var bitmap = new SKBitmap(640, 400, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var target = new SKCanvas(bitmap);
        var start = new Ultima2DosStart(new Ultima2DosSave(new byte[256]), default, maps[0], []);
        foreach (var caption in captions)
        {
            count++;
            var state = new Ultima2InteriorState(caption.GetProperty("floor").GetInt32(),
                Enum.Parse<Ultima2InteriorDirection>(caption.GetProperty("facing").GetString()!), 0);
            canvas.Interior(target, start, state);
            target.Flush();
            var actual = Strip(bitmap, 240, 0, 192).Concat(Strip(bitmap, 256, 304, 144));
            var differing = Inflate(caption.GetProperty("pixels")).Zip(actual).Count(pair => pair.First != pair.Second);
            if (differing != 0)
                failures.Add($"caption {state.Floor} {state.Facing}: {differing} pixels");
        }
        Assert.True(failures.Count == 0, $"{failures.Count} of {count} replays differ:\n" +
            string.Join('\n', failures.Take(60)));
    }

    [Fact]
    public void Pc98InteriorCreaturesHideTheChestBeneathAndStopAtSolidWalls()
    {
        var features = Enum.GetValues<Ultima2InteriorFeature>();
        var geometry = new Ultima2Pc98InteriorGeometry(Enumerable.Range(0, Ultima2Pc98InteriorGeometry.DepthCount)
            .Select(_ => features.ToDictionary(feature => feature, _ => Array.Empty<Ultima2Pc98WireLine>())).ToArray());
        var pictures = Enumerable.Range(0, 26).Select(index =>
            Enumerable.Repeat((byte)(index % 7 + 1), 64 * 64).ToArray()).ToArray();
        var art = new Ultima2Pc98Art([], [], [], [], [], [], [], pictures, [], [], geometry, [], "", [], [], new("", ""));
        var cells = Enumerable.Repeat((byte)0x80, 256).ToArray();
        var map = new Ultima2DosMap(16, 16, 1, cells);
        var lit = new Ultima2InteriorState(0, Ultima2InteriorDirection.East, 5);
        cells[8 * 16 + 1] = 0;
        cells[8 * 16 + 2] = 0;
        cells[8 * 16 + 3] = 0x41; // a chest under monster 1 at the second step

        var pixels = Ultima2Pc98InteriorPixels.Draw(art, map, (1, 8), lit);
        Assert.Equal(192 * 192, pixels.Count(pixel => pixel != 0));
        Assert.Equal(1, pixels[144 * Ultima2Pc98InteriorPixels.Width + 304]); // picture 7

        cells[8 * 16 + 2] = 0xC0; // seen through a door
        Assert.Equal(pixels, Ultima2Pc98InteriorPixels.Draw(art, map, (1, 8), lit));
        cells[8 * 16 + 2] = 0xE0; // a hidden door looks like a wall
        Assert.All(Ultima2Pc98InteriorPixels.Draw(art, map, (1, 8), lit), pixel => Assert.Equal(0, pixel));
        cells[8 * 16 + 2] = 0;
        Assert.All(Ultima2Pc98InteriorPixels.Draw(art, map, (1, 8), lit with { LightTurns = 0 }),
            pixel => Assert.Equal(0, pixel));
    }

    [Fact]
    public void Pc98InversionComplementsEveryColour()
    {
        using var bitmap = new SKBitmap(640, 400, SKColorType.Rgba8888, SKAlphaType.Opaque);
        bitmap.SetPixel(0, 0, SKColors.Black);
        bitmap.SetPixel(1, 0, SKColors.Blue);
        bitmap.SetPixel(639, 399, SKColors.White);
        using var target = new SKCanvas(bitmap);
        Ultima2Pc98Canvas.InvertGraphics(target);
        target.Flush();
        Assert.Equal(SKColors.White, bitmap.GetPixel(0, 0));
        Assert.Equal(SKColors.Yellow, bitmap.GetPixel(1, 0));
        Assert.Equal(SKColors.Black, bitmap.GetPixel(639, 399));
    }

    private static IEnumerable<byte> Strip(SKBitmap bitmap, int left, int top, int width) =>
        from y in Enumerable.Range(top, 16)
        from x in Enumerable.Range(left, width)
        let color = bitmap.GetPixel(x, y)
        select (byte)((color.Blue & 1) | (color.Red & 2) | (color.Green & 4));

    private static byte[] Inflate(JsonElement item)
    {
        using var output = new MemoryStream();
        using (var input = new ZLibStream(new MemoryStream(item.GetBytesFromBase64()), CompressionMode.Decompress))
            input.CopyTo(output);
        return output.ToArray();
    }
}
