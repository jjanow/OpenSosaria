using System.Text.Json;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima3TitleTests
{
    private const long WaitUnit = 1_179_732;

    /// <summary>
    /// Compares every change of the title with the player's own ULTIMA.COM, with and without keys. The cases come from
    /// tools/scripts/ultima3_title_replay.py.
    /// </summary>
    [Fact]
    public void TitleMatchesTheOriginalProgram()
    {
        var cases = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_TITLE_REPLAY");
        var directory = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_MODULE");
        if (cases is null || directory is null)
            return;
        var module = Ultima3DosModule.Load(directory);
        var art = Ultima3TitleArt.Load(module);
        using var document = JsonDocument.Parse(File.ReadAllBytes(cases));
        foreach (var item in document.RootElement.EnumerateArray())
        {
            int? keyAfter = item.GetProperty("keyAfter") is { ValueKind: JsonValueKind.Number } number ? number.GetInt32() : null;
            var expected = item.GetProperty("screens").EnumerateArray().Select(value => value.GetString()!).ToArray();
            var screen = new Ultima3Screen(module.Font(), new(module.Tiles()));
            var actual = new List<string>();
            var steps = new Ultima3TitleSequence(screen, art, () => keyAfter is { } after && actual.Count >= after, () => 0);

            foreach (var step in steps.Play())
                if (step.Clocks != 0 && (step.Clocks % WaitUnit != 0 || step.Sound is not null) && !IsNoise(step))
                    actual.Add(screen.CgaDigest());

            Assert.Equal(expected, actual);
        }
    }

    /// <summary>Only the noise has this many periods at the least random delay.</summary>
    private static bool IsNoise(Ultima3TitleStep step) => step.Sound?.Length == 0x400;
}
