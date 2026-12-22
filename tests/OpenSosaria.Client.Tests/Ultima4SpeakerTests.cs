using System.Text.Json;
using OpenSosaria.Client;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima4SpeakerTests
{
    /// <summary>Needs OPENSOSARIA_U4_SOUND_REPLAY, made by tools/scripts/ultima4_sound_replay.py.</summary>
    [Fact]
    public void Cues_ToggleTheSpeakerWhenTheOriginalDoes()
    {
        const int tolerance = 100; // Clocks: ten microseconds.
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U4_SOUND_REPLAY") is not { Length: > 0 } path)
            return;
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var item in document.RootElement.GetProperty("cues").EnumerateArray())
        {
            var random = new Queue<byte>(item.GetProperty("random").EnumerateArray().Select(value => value.GetByte()));
            var (cue, argument) = (item.GetProperty("cue").GetByte(), item.GetProperty("argument").GetUInt16());
            var expected = item.GetProperty("periods").EnumerateArray().Select(value => value.GetInt32()).ToList();
            var actual = Ultima4Speaker.Periods(cue, argument, item.GetProperty("speed").GetInt32(), random.Dequeue).ToList();
            // The last write only puts the port back.
            if (expected[^1] < tolerance)
                expected.RemoveAt(expected.Count - 1);
            while (actual[^1] == 0)
                actual.RemoveAt(actual.Count - 1);
            Assert.True(expected.Count == actual.Count, $"cue {cue}: original {expected.Count} periods, ours {actual.Count}");
            for (var i = 0; i < expected.Count; i++)
                Assert.True(Math.Abs(expected[i] - actual[i]) <= tolerance, $"cue {cue} ({argument}), {i}: original {expected[i]}, ours {actual[i]}");
        }
    }

    [Fact]
    public void Periods_KeepTheirLengthInPcClocks()
    {
        var periods = Ultima4Speaker.Periods(1, 0, 8, () => 0);
        var clocks = Ultima4Speaker.ToPcClocks(periods, 8).Sum();
        Assert.Equal(Ultima4Speaker.Length(periods, 8).TotalSeconds, clocks / 4_772_727.0, 3);
    }

    [Fact]
    public void Rattle_JoinsStepsWithoutAToggle() =>
        Assert.Equal(2, Ultima4Speaker.Rattle([true, false, false, true, false], 100).Length);
}
