using System.Security.Cryptography;
using System.Text.Json;
using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima2Pc98SurfaceReplayTests
{
    /// <summary>
    /// Compares the Client's view with the original's drawing routines for every map, cell by cell. Generate the
    /// replay file with tools/scripts/ultima2_pc98_surface_replay.py from the module's own files. The two editions'
    /// maps differ in some cells; the replay lists those and they are left out.
    /// </summary>
    [Fact]
    public void MatchesOriginalDrawingWhenProvided()
    {
        var replayPath = Environment.GetEnvironmentVariable("OPENSOSARIA_U2_PC98_SURFACE_REPLAY");
        var modulePath = Environment.GetEnvironmentVariable("OPENSOSARIA_U2_PC98_MODULE");
        if (string.IsNullOrEmpty(replayPath) || string.IsNullOrEmpty(modulePath))
            return;

        var module = Ultima2DosModule.Load(modulePath);
        var art = Ultima2Pc98Presentation.Load(modulePath) ?? throw new InvalidDataException("No PC-9801 pack.");
        using var canvas = new Ultima2Pc98Canvas(art);
        using var bitmap = new SKBitmap(new SKImageInfo(640, 400, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var target = new SKCanvas(bitmap);
        using var document = JsonDocument.Parse(File.ReadAllBytes(replayPath));
        var skipped = document.RootElement.GetProperty("mapDifferences").EnumerateArray()
            .Select(cell => (cell[0].GetString()!, cell[1].GetInt32(), cell[2].GetInt32())).ToHashSet();
        var failures = new List<string>();
        var (views, compared, left) = (0, 0, 0);
        foreach (var replay in document.RootElement.GetProperty("views").EnumerateArray())
        {
            views++;
            int Number(string name) => replay.TryGetProperty(name, out var value) ? value.GetInt32() : 0;
            var name = replay.GetProperty("map").GetString()!;
            var selector = name[^2..];
            var id = new Ultima2DosMapId(name.StartsWith('g') ? Ultima2DosDisk.Galactic : Ultima2DosDisk.PlayerMaster,
                selector[0] - '0', selector[1] - '0');
            var center = (X: Number("x"), Y: Number("y"));
            var vehicle = Number("vehicle");
            var view = Ultima2SurfaceView.Build(module.Map(id).Cells, center, Number("area") == 0,
                (byte)(vehicle == 0 ? 0x78 : 0x20 + 2 * vehicle), 0, module.Actors(id).Select(actor =>
                    new Ultima2SurfaceActor(actor.X, actor.Y, actor.HitPoints, actor.TileOrMonster, actor.GroundOrFloor,
                        actor.Selector, 0, 0)).ToArray(), Number("planet"), Number("profession"),
                replay.TryGetProperty("asleep", out _));
            var roll = Number("roll") != 0;
            var animation = new Ultima2Pc98SurfaceAnimation(() => roll);
            animation.Redraw(view);
            for (var pass = 0; pass < Number("idle"); pass++)
                animation.Poll(view);
            canvas.DrawSurface(target, view, animation);
            var pixels = bitmap.Bytes;
            for (var index = 0; index < 171; index++)
            {
                var (column, row) = (index % 19, index / 19);
                var (x, y) = (center.X + column - 9, center.Y + row - 4);
                if (Number("area") == 0)
                    (x, y) = (x & 63, y & 63);
                if (skipped.Contains((name, x, y)))
                {
                    left++;
                    continue;
                }
                compared++;
                if (Checksum(pixels, column, row) != replay.GetProperty("cells")[index].GetUInt32())
                    failures.Add($"{name} ({x}, {y}) code {view[(row + 1) * 20 + column]:X2} " +
                        $"ground {view.GroundAt(column, row + 1):X2} idle {Number("idle")}");
            }
        }
        Assert.True(failures.Count == 0, $"{failures.Count} of {compared} cells in {views} views differ ({left} left out):\n" +
            string.Join('\n', failures.GroupBy(line => line[..line.IndexOf(" idle", StringComparison.Ordinal)])
                .Select(group => $"{group.Key} x{group.Count()}").Take(60)));
    }

    // The three colour planes of one 32 by 32 cell in blue, red, green order, most significant bit first.
    private static uint Checksum(byte[] pixels, int column, int row)
    {
        var planes = new byte[3 * 128];
        for (var y = 0; y < 32; y++)
        for (var x = 0; x < 32; x++)
        {
            var at = ((16 + row * 32 + y) * 640 + 16 + column * 32 + x) * 4;
            var bit = (byte)(0x80 >> x % 8);
            for (var plane = 0; plane < 3; plane++)
                if (pixels[at + (plane == 0 ? 2 : plane - 1)] != 0)
                    planes[plane * 128 + y * 4 + x / 8] |= bit;
        }
        return BitConverter.ToUInt32(MD5.HashData(planes));
    }
}
