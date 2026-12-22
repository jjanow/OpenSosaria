using System.Text.Json;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima3SpeakerTests
{
    // Clocks from the first to the last write to the speaker port in the player's EXODUS.COM on the cycle-exact
    // model, without the few hundred clocks of the call itself. See docs/re/ultima3/dos-speaker.md.
    [Theory]
    [InlineData(0xFF, 0, 16, 385_140)]
    [InlineData(0xFE, 0, 48, 412_380)]
    [InlineData(0xFD, 0x10F0, 1696, 5_713_900)]
    [InlineData(0xFD, 0x20C0, 3392, 9_182_700)]
    [InlineData(0xFB, 0, 251, 915_950)]
    [InlineData(0xFA, 0, 160, 312_800)]
    [InlineData(0xF9, 0, 424, 1_332_000)]
    [InlineData(0xF4, 0, 3840, 13_750_400)]
    public void LastsAsLongAsTheOriginal(int cue, int argument, int count, int clocks)
    {
        var periods = Ultima3Speaker.Periods((byte)cue, (ushort)argument, () => throw new InvalidOperationException());

        Assert.Equal(count, periods.Length);
        Assert.InRange(periods.Sum(), clocks * 0.998, clocks * 1.002);
    }

    /// <summary>
    /// Compares every change of the speaker with runs of the player's EXODUS.COM on the cycle-exact model, which
    /// tools/scripts/martypc/anaultima3.py writes down.
    /// </summary>
    [Fact]
    public void EveryChangeComesWhenTheOriginalsDoes()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U3_SPEAKER_GAPS") is not { Length: > 0 } path)
            return;
        // Half a sample at 44.1 kHz.
        const int tolerance = 54;
        var runs = JsonSerializer.Deserialize<Dictionary<string, int[][]>>(File.ReadAllBytes(path))!;
        foreach (var (name, cue, argument) in new[] { ("0", 0xFF, 0), ("1", 0xFE, 0), ("2", 0xFD, 0x10F0), ("4", 0xFB, 0),
                     ("5", 0xFA, 0), ("6", 0xF9, 0), ("11", 0xF4, 0), ("12", 0xFD, 0x20C0) })
        {
            var periods = Ultima3Speaker.Periods((byte)cue, (ushort)argument, () => 0);
            foreach (var run in runs[name])
            {
                Assert.Equal(run.Length, periods.Length);
                for (var index = 0; index < run.Length; index++)
                    Assert.True(Math.Abs(run[index] - periods[index]) <= tolerance,
                        $"{cue:X2} {argument:X4}, change {index}: original {run[index]}, ours {periods[index]}");
            }
        }
    }

    [Theory]
    [InlineData(0xFC, 0x10, 128)]
    [InlineData(0xF8, 0, 160)]
    [InlineData(0xF7, 0, 255)]
    [InlineData(0xF6, 0, 8)]
    [InlineData(0xF5, 0, 8)]
    [InlineData(0xF5, 3, 14)]
    public void NoiseTakesAsManyRandomBytesAsTheOriginal(int cue, int argument, int expected)
    {
        var draws = 0;

        var periods = Ultima3Speaker.Periods((byte)cue, (ushort)argument, () => (byte)(++draws * 37));

        Assert.Equal(expected, draws);
        Assert.All(periods, period => Assert.InRange(period, 40, 10_000));
    }

    [Fact]
    public void ANumberThatIsNoCueIsSilent() => Assert.Empty(Ultima3Speaker.Periods(0xF3, 0, () => 0));
}
