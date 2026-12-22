using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima3HudReplayTests
{
    /// <summary>
    /// Compares the screen after each drawing operation with the player's own EXODUS.COM. The cases come from
    /// tools/scripts/ultima3_screen_replay.py.
    /// </summary>
    [Fact]
    public void DrawingMatchesTheOriginalProgram()
    {
        var cases = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_SCREEN_REPLAY");
        var directory = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_MODULE");
        if (cases is null || directory is null)
            return;
        var module = Ultima3DosModule.Load(directory);
        var screen = new Ultima3Screen(module.Font(), new(module.Tiles()));
        var hud = new Ultima3Hud(screen, module.GameText());
        using var document = JsonDocument.Parse(File.ReadAllBytes(cases));
        var number = 0;
        foreach (var item in document.RootElement.EnumerateArray())
        {
            var (name, data) = (item.GetProperty("name").GetString()!, item.GetProperty("data").GetBytesFromBase64());
            switch (name)
            {
                case "frame": hud.DrawFrame(); break;
                case "print": hud.Print(Encoding.Latin1.GetString(data)); break;
                case "status": hud.DrawStatus(new Ultima3Party(data)); break;
                case "box": hud.InvertBox(data[0]); break;
                case "mark": hud.InvertMark(data[0]); break;
                case "negative": hud.InvertView(); break;
                case "view": hud.DrawView(data); break;
                case "steps":
                    for (var step = 0; step < data[0]; step++)
                    {
                        screen.Tiles.Step();
                        hud.DrawView(data[1..]);
                    }
                    break;
                case "plan":
                    hud.DrawPlan(new Ultima3Map(module.OriginalFile(Encoding.Latin1.GetString(data[3..]))));
                    for (var turn = 0; turn < data[2]; turn++)
                        hud.BlinkOnPlan(data[0], data[1], turn);
                    break;
                case "moons": hud.DrawMoons(data[0], data[1]); break;
                case "wind": hud.DrawWind(data[0]); break;
                default: Assert.Fail(name); break;
            }
            Assert.True(item.GetProperty("screen").GetString() == screen.CgaDigest(), $"Operation {number}, {name}");
            number++;
        }
        Assert.True(number > 0);
    }
}

internal static class Ultima3CgaMemory
{
    /// <summary>The screen as the CGA card holds it: two banks of alternate rows, four pixels a byte.</summary>
    internal static string CgaDigest(this Ultima3Screen screen)
    {
        var memory = new byte[0x4000];
        for (var row = 0; row < Ultima3Screen.Height; row++)
        for (var x = 0; x < Ultima3Screen.Width; x++)
            memory[row % 2 * 0x2000 + row / 2 * 80 + x / 4] |=
                (byte)(screen.Pixels[row * Ultima3Screen.Width + x] << 6 - x % 4 * 2);
        return Convert.ToHexStringLower(SHA256.HashData(memory))[..16];
    }
}
