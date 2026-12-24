using System.Text.Json;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima5TownsSoundTests
{
    private const int Frame = 44_100 / 60 * 2;
    private const int FmRate = Ym2612.ClockRate / Ym2612.ClocksPerSample;

    private sealed record Write(int Time, int Bank, int Register, int Value);

    /// <summary>A pack made up for the tests. Song n has one long note of its own on voice 1, and instrument 0 is a plain tone without decay.</summary>
    private static Ultima5TownsAudio MakeAudio()
    {
        var instrument = new byte[Ultima5TownsAudio.InstrumentSize];
        for (var i = 0; i < 4; i++)
            (instrument[i], instrument[4 + i], instrument[8 + i], instrument[20 + i]) = (1, 127, 31, 0x0F);
        (instrument[7], instrument[24], instrument[25]) = (0, 7, 0xC0);
        return new([.. Enumerable.Range(0, Ultima5TownsAudio.SongCount).Select(song => new Ultima5TownsSong(90, 0x33,
            [0x90, 0, 0, 0, (byte)(48 + song), 100, 0x80, 0, 12, 0, 0, 0, 0xF2, 0x33, 0, 3, 0, 0, 0xFE, 0, 0, 0, 0, 0], [120, 100, 100, 100, 100, 100]))],
            [.. Enumerable.Repeat(instrument, Ultima5TownsAudio.InstrumentCount)],
            [.. Enumerable.Range(0, Ultima5TownsAudio.EffectCount).Select(number => new Ultima5TownsEffect(100, 2048, 60, 0,
                number is Ultima5TownsSound.Waterfall or Ultima5TownsSound.Fountain ? 400 : 0, [.. Enumerable.Range(0, 400).Select(at => (byte)(at / 10 % 2 == 0 ? 0xE0 : 0x60))]))],
            [652, 692, 732, 778, 824, 872, 924, 980, 1038, 1098, 1164, 1232], [.. Enumerable.Range(0, Ultima5TownsAudio.TempoCount).Select(tempo => 34722 / (tempo + 30) + 2)],
            [.. Enumerable.Range(60, 10)], [.. Enumerable.Range(60, 9)]);
    }

    private static short[] Render(Ultima5TownsSound sound, double seconds)
    {
        var frames = (int)(seconds * 60);
        var samples = new short[frames * Frame];
        for (var i = 0; i < frames; i++)
            sound.RenderFrame(samples.AsSpan(i * Frame, Frame));
        return samples;
    }

    private static double Loudness(short[] samples) => Math.Sqrt(samples.Average(sample => (double)sample * sample));

    private static double Pitch(short[] samples)
    {
        var left = samples.Where((_, at) => at % 2 == 0).ToArray();
        return left.Zip(left.Skip(1)).Count(pair => pair.First < 0 && pair.Second >= 0) / (left.Length / 44_100.0);
    }

    [Fact]
    public void ASongHasItsNotesAndTempoAndGoesRound()
    {
        List<Write> writes = [];
        var time = 0;
        var music = new Ultima5TownsMusic(MakeAudio(), (bank, register, value) => writes.Add(new(time, bank, register, value)));
        writes.Clear();
        music.Play(9);
        for (; time < 5 * FmRate; time++)
            music.Clock();
        Assert.Equal(9, music.Playing);
        // Note 57 is the A of 440 Hz: block 3 and 1038. It begins every four beats at 120 a minute, and lasts two thirds of 192 of them.
        Assert.Contains(writes, write => write is { Bank: 0, Register: 0xA4, Value: 3 << 3 | 1038 >> 8 });
        Assert.Contains(writes, write => write is { Bank: 0, Register: 0xA0, Value: 1038 & 0xFF });
        var begins = writes.Where(write => write is { Register: 0x28, Value: 0xF0 }).Select(write => write.Time / (double)FmRate).ToArray();
        Assert.Equal(3, begins.Length);
        Assert.InRange(begins[1] - begins[0], 1.99, 2.02);
        Assert.InRange(writes.First(write => write is { Register: 0x28, Value: 0 } && write.Time > begins[0] * FmRate + 1).Time / (double)FmRate - begins[0], 0.99, 1.01);
    }

    [Fact]
    public void AnotherSongWaitsUntilTheFirstHasFaded()
    {
        using var sound = new Ultima5TownsSound(MakeAudio(), null);
        sound.Hear(new Ultima5MusicEvent(Ultima5Music.Britannia));
        Assert.Equal(1, sound.Song);
        var full = Loudness(Render(sound, 0.4));
        sound.Hear(new Ultima5MusicEvent(Ultima5Music.Fight));
        Assert.Equal(1, sound.Song);
        Render(sound, 0.4);
        Assert.InRange(Loudness(Render(sound, 0.05)), 0, full / 2);
        Assert.Equal(1, sound.Song);
        Render(sound, 0.2);
        Assert.Equal(3, sound.Song);
        Assert.InRange(Loudness(Render(sound, 0.4)), full * 0.8, full * 1.2);
        sound.Hear(new Ultima5MusicEvent(Ultima5Music.Silence));
        Render(sound, 1);
        Assert.Equal(Ultima5TownsMusic.NoSong, sound.Song);
        Assert.InRange(Loudness(Render(sound, 0.1)), 0, 2);
    }

    [Fact]
    public void EffectsSoundTogetherAndWaterGoesOnUntilNothingIsNear()
    {
        using var sound = new Ultima5TownsSound(MakeAudio(), null);
        sound.Hear(new Ultima5CueEvent(Ultima5Cue.Blocked));
        Assert.InRange(Loudness(Render(sound, 1.0 / 60)), 500, 32767);
        Render(sound, 0.1);
        Assert.InRange(Loudness(Render(sound, 0.1)), 0, 40);
        sound.Hear(new Ultima5NoiseEvent(10000, 60, 20, 1, true));
        Render(sound, 1);
        // Twenty samples a wave at 20,833 a second.
        Assert.InRange(Pitch(Render(sound, 1)), 1030, 1052);
        sound.Hear(new Ultima5CueEvent(Ultima5Cue.Quiet));
        Render(sound, 0.1);
        Assert.InRange(Loudness(Render(sound, 0.1)), 0, 40);
    }

    [Fact]
    public void EffectsAreKnownByTheNumbersOfTheSpeaker()
    {
        Assert.Equal((Ultima5TownsSound.Steps, 60), Ultima5TownsSound.EffectFor(new Ultima5NoiseEvent(1500, 25, 1, 0, true)));
        Assert.Equal(Ultima5TownsSound.NoEffect, Ultima5TownsSound.EffectFor(new Ultima5NoiseEvent(1000, 25, 1, 0, true)).Effect);
        Assert.Equal((Ultima5TownsSound.Magic, 52), Ultima5TownsSound.EffectFor(new Ultima5NoiseEvent(700, 8 * 1600 + 8000, 800, 0, true)));
        Assert.Equal(Ultima5TownsSound.NoEffect, Ultima5TownsSound.EffectFor(new Ultima5NoiseEvent(500, 3000, 40, 0, false)).Effect);
        Assert.Equal((Ultima5TownsSound.Magic, 60), Ultima5TownsSound.EffectFor(new Ultima5SweepEvent(2, 2000, 30000, 1, 0x170C, true)));
        Assert.Equal(Ultima5TownsSound.NoEffect, Ultima5TownsSound.EffectFor(new Ultima5SweepEvent(1, 300, 65000, 1, 0x1180, true)).Effect);
    }

    [Fact]
    public void TheTrackPlaysInTheTitleAndGoesRound()
    {
        // A second of a steady level, which is no sound but can be told.
        var track = new byte[44_100 * 4];
        for (var at = 0; at < track.Length; at += 2)
            (track[at], track[at + 1]) = (0x10, 0x27);
        using var sound = new Ultima5TownsSound(MakeAudio(), new MemoryStream(track));
        sound.Hear(new Ultima5MusicEvent(Ultima5Music.Title));
        Assert.All(Render(sound, 2.5), sample => Assert.Equal((short)(10000 * Ultima5TownsSound.TrackGain), sample));
        sound.MusicOff = true;
        Assert.All(Render(sound, 0.1), sample => Assert.Equal(0, sample));
        sound.MusicOff = false;
        sound.Hear(new Ultima5MusicEvent(Ultima5Music.Silence));
        Assert.All(Render(sound, 0.1), sample => Assert.Equal(0, sample));
    }

    [Fact]
    public void TheTitleEndsTheSong()
    {
        using var sound = new Ultima5TownsSound(MakeAudio(), new MemoryStream(new byte[44_100 * 4]));
        sound.Hear(new Ultima5MusicEvent(Ultima5Music.Towne));
        Render(sound, 0.2);
        Assert.NotEqual(Ultima5TownsMusic.NoSong, sound.Song);
        sound.Hear(new Ultima5MusicEvent(Ultima5Music.Title));
        Render(sound, 2);
        Assert.Equal(Ultima5TownsMusic.NoSong, sound.Song);
    }

    /// <summary>The loudest that the player's songs get, with the loudest effect over them, stays within what a sample can hold.</summary>
    [Fact]
    public void NoSongIsClipped()
    {
        if (LoadAudio() is not { } audio)
            return;
        var peaks = new List<int>();
        foreach (var occasion in Enum.GetValues<Ultima5Music>())
        {
            using var sound = new Ultima5TownsSound(audio, null);
            sound.Hear(new Ultima5MusicEvent(occasion));
            Render(sound, 5);
            sound.Hear(new Ultima5CueEvent(Ultima5Cue.MirrorBreaks, 1));
            peaks.Add(Render(sound, 20).Max(sample => Math.Abs((int)sample)));
        }
        Assert.True(peaks.Max() < short.MaxValue, string.Join(' ', peaks));
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_TOWNS_RENDER") is { Length: > 0 } folder)
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(folder).FullName, "peaks.txt"), string.Join(' ', peaks));
    }

    [Fact]
    public void TheHarpsichordIsHeardWithoutMusic()
    {
        using var sound = new Ultima5TownsSound(MakeAudio(), null) { MusicOff = true };
        sound.Hear(new Ultima5MusicEvent(Ultima5Music.Towne));
        Render(sound, 0.2);
        Assert.InRange(Loudness(Render(sound, 0.1)), 0, 2);
        sound.Hear(new Ultima5CueEvent(Ultima5Cue.HarpsichordKey, 9));
        // The A above middle C, for as long as the key is held.
        Assert.InRange(Pitch(Render(sound, 0.05)), 410, 470);
    }

    /// <summary>
    /// Every write of every song as the player's own drivers make it. OPENSOSARIA_U5_TOWNS_REPLAY names the recording of tools/scripts/ultima5_towns_song_replay.py
    /// and OPENSOSARIA_U5_TOWNS_AUDIO the pack's audio.json.
    /// </summary>
    [Fact]
    public void Songs_are_those_of_the_program()
    {
        if (LoadAudio() is not { } audio || Environment.GetEnvironmentVariable("OPENSOSARIA_U5_TOWNS_REPLAY") is not { Length: > 0 } path)
            return;
        var songs = JsonSerializer.Deserialize<int[][][]>(File.ReadAllText(path))!;
        var failures = new List<string>();
        for (var number = 0; number < songs.Length; number++)
        {
            List<int[]> ours = [];
            var time = 0;
            var music = new Ultima5TownsMusic(audio, (bank, register, value) => ours.Add([time, bank, register, value]));
            ours.Clear();
            music.Play(number);
            var theirs = songs[number];
            for (var end = theirs[^1][0] + 2000; time < end; time++)
                music.Clock();
            // The recording's timer already runs when the song is asked for, so the first step comes at another time.
            var (ourStart, theirStart) = (ours.First(write => write[0] > 0)[0], theirs.First(write => write[0] > 0)[0]);
            var (left, right) = (Later(ours, ourStart), Later(theirs, theirStart));
            var different = Enumerable.Range(0, Math.Min(left.Length, right.Length)).FirstOrDefault(i => left[i] != right[i], -1);
            if (different >= 0 || left.Length < right.Length)
                failures.Add($"song {number}, write {different} of {right.Length}: ours {left.ElementAtOrDefault(different)}, the program's {right.ElementAtOrDefault(different)}, before {left.ElementAtOrDefault(different - 1)}");
        }
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));

        static string[] Later(IEnumerable<int[]> writes, int start) =>
            [.. writes.Where(write => write[0] >= start).Select(write => $"{write[0] - start}: {write[1]} {write[2]:X2} {write[3]:X2}")];
    }

    /// <summary>The title's track of a module that was imported with the player's disc, by its folder in OPENSOSARIA_U5_TOWNS_MODULE.</summary>
    [Fact]
    public void AnImportedModuleHasTheTrackOfTheTitle()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_TOWNS_MODULE") is not { Length: > 0 } directory)
            return;
        using var sound = Ultima5TownsSound.Load(directory);
        Assert.NotNull(sound);
        sound.Hear(new Ultima5MusicEvent(Ultima5Music.Title));
        Assert.True(sound.PlaysTrack);
        Render(sound, 5);
        Assert.InRange(Loudness(Render(sound, 5)), 100, 20000);
        sound.Hear(new Ultima5MusicEvent(Ultima5Music.Dwelling));
        Assert.Equal(8, sound.Song);
    }

    /// <summary>
    /// Writes what is heard for songs and effects into OPENSOSARIA_U5_TOWNS_RENDER as raw pairs of 16-bit samples at 44,100 a second, and the songs' writes to the
    /// chip, for comparisons with recordings.
    /// </summary>
    [Fact]
    public void Renders_for_comparison()
    {
        if (LoadAudio() is not { } audio || Environment.GetEnvironmentVariable("OPENSOSARIA_U5_TOWNS_RENDER") is not { Length: > 0 } folder)
            return;
        Directory.CreateDirectory(folder);
        foreach (var occasion in Enum.GetValues<Ultima5Music>().Where(occasion => Ultima5TownsSound.SongFor(occasion) != Ultima5TownsMusic.NoSong)
                     .DistinctBy(Ultima5TownsSound.SongFor))
            Save($"s{Ultima5TownsSound.SongFor(occasion)}", new Ultima5MusicEvent(occasion), 20);
        for (var number = 0; number < audio.Songs.Length; number++)
        {
            // What a song writes to the chip in its first 20 seconds: sample, bank, register and value.
            List<int[]> writes = [];
            var time = 0;
            var music = new Ultima5TownsMusic(audio, (bank, register, value) => writes.Add([time, bank, register, value]));
            for (music.Play(number); time < 20 * FmRate; time++)
                music.Clock();
            File.WriteAllText(Path.Combine(folder, $"s{number}-writes.json"), JsonSerializer.Serialize(writes));
        }
        foreach (var cue in Enum.GetValues<Ultima5Cue>())
            Save("cue-" + cue, new Ultima5CueEvent(cue, cue == Ultima5Cue.Clock ? 0 : 1), 5);
        Save("steps", new Ultima5NoiseEvent(1500, 25, 1, 0, true), 1);
        Save("foe-hit", new Ultima5NoiseEvent(2000, 3000, 10, 0, true), 1);
        Save("spell", new Ultima5NoiseEvent(700, 8000, 800, 0, true), 5);
        Save("spell-8", new Ultima5NoiseEvent(700, 20800, 800, 0, true), 7);
        Save("member-hit", new Ultima5NoiseEvent(500, 3000, 40, 0, true), 1);
        Save("harm", new Ultima5NoiseEvent(2000, 1600, 10, 0, true), 1);
        Save("waterfall", new Ultima5NoiseEvent(10000, 60, 20, 0, true), 9);
        Save("fountain", new Ultima5NoiseEvent(25000, 30, 10, 0, true), 9);
        Save("cue-Tock", new Ultima5CueEvent(Ultima5Cue.Clock, 1), 1);

        void Save(string name, Ultima5Event value, double seconds)
        {
            using var sound = new Ultima5TownsSound(audio, null);
            sound.Hear(value);
            File.WriteAllBytes(Path.Combine(folder, name + ".raw"), System.Runtime.InteropServices.MemoryMarshal.AsBytes(Render(sound, seconds).AsSpan()).ToArray());
        }
    }

    private static Ultima5TownsAudio? LoadAudio() => Environment.GetEnvironmentVariable("OPENSOSARIA_U5_TOWNS_AUDIO") is { Length: > 0 } path
        ? JsonSerializer.Deserialize<Ultima5TownsAudio>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) : null;
}
