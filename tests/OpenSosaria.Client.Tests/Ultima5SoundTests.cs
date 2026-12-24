using System.Text.Json;
using OpenSosaria.Client;
using OpenSosaria.Core;
using OpenSosaria.Data;
using Xunit.Abstractions;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima5SoundTests(ITestOutputHelper output)
{
    /// <summary>Writes the list for tools/scripts/ultima5_sound_replay.py to the file named in OPENSOSARIA_U5_SOUND_LIST. It holds numbers of the player's program.</summary>
    [Fact]
    public void List_is_written_for_the_replay()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_SOUND_LIST") is not { Length: > 0 } path || Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE") is not { } module)
            return;
        var sounds = Ultima5SoundList.All(Ultima5DosModule.Load(module).Rules()).ToArray();
        File.WriteAllText(path, JsonSerializer.Serialize(sounds));
        output.WriteLine($"{sounds.Length} sounds");
    }

    /// <summary>
    /// Every sound turns the speaker on and off and changes the timer's count as often, to the same counts and as long as the program's own routines do.
    /// Needs OPENSOSARIA_U5_SOUND_REPLAY, made by tools/scripts/ultima5_sound_replay.py, whose times agree with recordings within a hundredth.
    /// </summary>
    [Fact]
    public void Sounds_are_those_of_the_program()
    {
        const double clocks = 10e6, share = 0.015, least = 30e-6;
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_SOUND_REPLAY") is not { Length: > 0 } path || Load() is not { } module)
        {
            output.WriteLine("skipped: no recording");
            return;
        }
        var stage = new Ultima5SoundStage(module);
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        var originals = document.RootElement.GetProperty("sounds").EnumerateArray().ToDictionary(item => item.GetProperty("name").GetString()!);
        List<string> failures = [];
        var (count, farthest) = (0, 0.0);
        foreach (var sound in Ultima5SoundList.All(module.Rules()))
        {
            var original = originals[sound.Name];
            var expected = Joined(Read(original.GetProperty("changes")));
            var actual = Joined(stage.Hear(session => Perform(session, sound, original.GetProperty("noise").GetUInt16())));
            count++;
            if (!expected.Select(part => part.Clocks).SequenceEqual(actual.Select(part => part.Clocks)))
            {
                var first = expected.Zip(actual).TakeWhile(pair => pair.First.Clocks == pair.Second.Clocks).Count();
                failures.Add($"{sound.Name}: original {expected.Count} parts, ours {actual.Count}, other from {first}");
                continue;
            }
            var (theirs, ours) = (0.0, 0.0);
            for (var i = 0; i < expected.Count; i++)
            {
                (theirs, ours) = (theirs + expected[i].Seconds, ours + actual[i].Seconds);
                if (Math.Abs(theirs - ours) <= theirs * share + least)
                    continue;
                failures.Add($"{sound.Name}: part {i} ends at {theirs:0.00000}, ours at {ours:0.00000}");
                break;
            }
            farthest = Math.Max(farthest, Math.Abs(ours / theirs - 1) * (theirs > 0.01 ? 1 : 0));
        }
        output.WriteLine($"{count - failures.Count} of {count} sounds match, lengths within {farthest:P2}");
        Assert.True(failures.Count == 0, string.Join('\n', failures));

        static IEnumerable<Ultima5Sound> Read(JsonElement changes)
        {
            var (state, loaded, isNew, since) = (Ultima5Sound.Off, 0, false, 0L);
            foreach (var change in changes.EnumerateArray())
            {
                var (kind, value, clock) = (change[0].GetString(), change[1].GetInt32(), change[2].GetInt64());
                yield return new(state, (clock - since) / clocks);
                since = clock;
                if (kind == "c")
                    (loaded, isNew, state) = (value, true, state == Ultima5Sound.Off ? state : value);
                else if (value == 3)
                    (state, isNew) = (isNew || loaded == Ultima5Sound.Carrier ? loaded : Ultima5Sound.Last, false);
                else
                    (state, isNew) = (Ultima5Sound.Off, false);
            }
        }

        // Parts with the same count in one, without the silence before and after.
        static List<Ultima5Sound> Joined(IEnumerable<Ultima5Sound> sounds)
        {
            List<Ultima5Sound> joined = [];
            foreach (var sound in sounds)
                if (joined.Count > 0 && joined[^1].Clocks == sound.Clocks)
                    joined[^1] = sound with { Seconds = joined[^1].Seconds + sound.Seconds };
                else if (joined.Count > 0 || sound.Clocks != Ultima5Sound.Off)
                    joined.Add(sound);
            if (joined.Count > 0 && joined[^1].Clocks == Ultima5Sound.Off)
                joined.RemoveAt(joined.Count - 1);
            return joined;
        }
    }

    /// <summary>A sound of several parts reaches the speaker in one piece, so no late frame can part it.</summary>
    [Fact]
    public void Parts_of_a_sound_come_together()
    {
        if (Load() is not { } module)
            return;
        var stage = new Ultima5SoundStage(module);
        foreach (var sound in Ultima5SoundList.All(module.Rules()).Where(sound => sound.Calls.Length > 1))
        {
            var pieces = 0;
            stage.Played = sounds => pieces += sounds.Any(part => part.Clocks != Ultima5Sound.Off) ? 1 : 0;
            stage.Hear(session => Perform(session, sound));
            Assert.True(pieces == 1, $"{sound.Name}: {pieces} pieces");
        }
    }

    /// <summary>With the sound switched off (^S) the speaker stays silent.</summary>
    [Fact]
    public void Nothing_is_heard_with_the_sound_off()
    {
        if (Load() is not { } module)
            return;
        var stage = new Ultima5SoundStage(module);
        stage.Host.Session.SoundOn = false;
        foreach (var sound in Ultima5SoundList.All(module.Rules()))
        {
            Assert.True(stage.Hear(session => Perform(session, sound)).Length == 0, sound.Name);
        }
    }

    /// <summary>Writes all sounds as WAV files into the folder named in OPENSOSARIA_U5_SOUND_DIR. See tools/scripts/ultima5_sounds.sh.</summary>
    [Fact]
    public void Sounds_are_written_for_listening()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_SOUND_DIR") is not { Length: > 0 } folder || Load() is not { } module)
            return;
        Directory.CreateDirectory(folder);
        var stage = new Ultima5SoundStage(module);
        foreach (var sound in Ultima5SoundList.All(module.Rules()))
            Write(sound.Name, stage.Hear(session => Perform(session, sound)));
        Write("quake", stage.Hear(session => session.ShakeView()));
        Write("cloud-spreads", stage.Hear(session => session.SpreadCloud(Ultima5Keys.Right, 0, 9)));
        // What is heard around the party while it waits, and the whole title.
        foreach (var (name, tile) in new (string, byte)[] { ("clock", 0xFA), ("waterfall", 0xD4), ("fountain", 0xD8) })
        {
            var around = new Ultima5SoundStage(module);
            var state = around.Host.Session.State;
            state.Cell(state.Y - 2, state.X) = tile;
            Write($"waiting-beside-a-{name}", around.Listen(8));
        }
        Write("title-until-the-menu", new Ultima5SoundStage(module, startsAtTitle: true).Listen(75));

        void Write(string name, Ultima5Sound[] sounds)
        {
            Ultima5SoundStage.Write(Path.Combine(folder, name + ".wav"), sounds);
            var samples = Ultima5SoundStage.Samples(sounds);
            output.WriteLine($"{name}: {sounds.Sum(sound => sound.Seconds):0.000} s, highest {samples.Max()}, mean {samples.Average(sample => (double)sample):0}");
        }
    }

    /// <summary>
    /// Plays the sounds through the Client's speaker on the audio device, a frame at a time as the game does, for a recording from a null sink.
    /// Only with OPENSOSARIA_U5_PLAY=1, and never on the user's speakers.
    /// </summary>
    [Fact]
    public void Sounds_play_on_the_audio_device()
    {
        const int gap = 24;
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_PLAY") != "1" || Load() is not { } module)
            return;
        using var speaker = new Ultima5Speaker();
        var (measure, stage, given) = (new Ultima5SoundStage(module), new Ultima5SoundStage(module), new List<Ultima5Sound>());
        stage.Played = sounds => { speaker.Play(sounds); given.AddRange(sounds); };
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var (before, start) = (0.0, clock.Elapsed);
        foreach (var sound in Ultima5SoundList.All(module.Rules()))
        {
            var length = measure.Hear(session => Perform(session, sound)).Sum(part => part.Seconds);
            Pass(gap);
            output.WriteLine($"{(clock.Elapsed - start).TotalSeconds:0.000} {length:0.000} {sound.Name}");
            stage.Host.Perform(session => Perform(session, sound));
            for (var end = clock.Elapsed.TotalSeconds + length; clock.Elapsed.TotalSeconds < end;)
                Pass(1);
        }
        Pass(gap);
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_SOUND_DIR") is { Length: > 0 } folder)
            Ultima5SoundStage.Write(Path.Combine(folder, "played.wav"), given);

        void Pass(int frames)
        {
            for (; frames > 0; frames--)
            {
                Thread.Sleep(16);
                Microsoft.Xna.Framework.FrameworkDispatcher.Update();
                var now = clock.Elapsed.TotalSeconds;
                stage.Host.Advance(now - before);
                before = now;
            }
        }
    }

    private static Ultima5DosModule? Load() => Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE") is { } directory ? Ultima5DosModule.Load(directory) : null;

    private static void Perform(Ultima5Session session, Ultima5NamedSound sound, ushort noise = 0x3039)
    {
        session.NoiseState = noise;
        foreach (var call in sound.Calls)
            session.RunSound(call.Routine, call.Numbers);
    }
}
