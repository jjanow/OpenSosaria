using System.Text.Json;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// Compares the Amiga edition's sound with the player's own program. The cases come from
/// tools/scripts/ultima4_amiga_audio_replay.py.
/// </summary>
public sealed class Ultima4AmigaSoundReplayTests
{
    [Fact]
    public void SongsWriteWhatTheOriginalPlayerWrites()
    {
        if (Read() is not var (audio, cases))
            return;
        foreach (var song in cases.GetProperty("songs").EnumerateArray())
        {
            var writes = new List<Ultima4AmigaWrite>();
            var music = new Ultima4AmigaMusic(audio, writes.Add);
            var (set, number) = (song.GetProperty("set").GetString()![0], song.GetProperty("song").GetInt32());
            music.Load(set);
            music.Request(number, song.GetProperty("after").GetInt32());
            // The program's first step comes a frame or more after it is asked.
            var expected = song.GetProperty("frames").EnumerateArray().Select(frame => frame.EnumerateArray().Select(write =>
                new Ultima4AmigaWrite(Enum.Parse<Ultima4AmigaRegister>(write[0].GetString()!), write[1].GetInt32(), write[2].GetInt32()))
                .ToArray()).SkipWhile(frame => frame.Length == 0).ToArray();
            for (var frame = 0; frame < expected.Length; frame++)
            {
                writes.Clear();
                music.Tick();
                Assert.True(expected[frame].SequenceEqual(writes),
                    $"{set}{number}, frame {frame}: {string.Join(' ', expected[frame])} is not {string.Join(' ', writes)}");
            }
        }
    }

    [Fact]
    public void EffectsAreTheSamplesThatTheOriginalPlays()
    {
        if (Read() is not var (audio, cases))
            return;
        var expected = cases.GetProperty("effects").EnumerateArray().ToArray();
        Assert.Equal(expected.Length, audio.Effects.Length);
        foreach (var (effect, number) in audio.Effects.Select((effect, number) => (effect, number)))
        {
            Assert.Equal(expected[number].GetProperty("period").GetInt32(), effect.Period);
            Assert.Equal(expected[number].GetProperty("sample").GetString(), Convert.ToHexStringLower(audio.Samples[effect.Sample]));
        }
    }

    private static (Ultima4AmigaAudio Audio, JsonElement Cases)? Read()
    {
        var cases = Environment.GetEnvironmentVariable("OPENSOSARIA_U4_AMIGA_SOUND_REPLAY");
        var directory = Environment.GetEnvironmentVariable("OPENSOSARIA_U4_AMIGA_MODULE");
        if (cases is null || directory is null)
            return null;
        var audio = JsonSerializer.Deserialize<Ultima4AmigaAudio>(
            File.ReadAllBytes(Path.Combine(directory, "packs", "amiga-origin", "audio.json")), JsonSerializerOptions.Web)!;
        return (audio, JsonDocument.Parse(File.ReadAllBytes(cases)).RootElement);
    }
}
