using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The Amiga edition's music, on up to three channels, and its effects on the fourth. Without an audio device
/// everything is silent and the game keeps its pace.
/// </summary>
internal sealed class Ultima3AmigaSound(Ultima3AmigaAudio audio) : IDisposable
{
    internal const int UnlockedEffect = 0x15;
    private const int NoEffect = -1, ConflictEffect = 0x0E, VictoryEffect = 0x12;
    /// <summary>A sinking ship makes no sound, but the program still counts as if it did. Measured: 103 frames.</summary>
    private const byte SinkingCue = 0xF4;
    private const double SinkingSeconds = 103.2 / 59.94;
    private const int EffectChannel = 3, NoiseChannel = 0, EffectVolume = 63, NoiseVolume = 64;
    /// <summary>Seconds of one unit of a fanfare. Both fanfares were measured: 200.4 and 210.5 frames for 202 and 212 units.</summary>
    private const double FanfareUnit = 0.9925 / 59.94;
    private readonly Ultima3AmigaPaula paula = new();
    private readonly sbyte[][] waves = [.. audio.Waves.Select(Signed)];
    private readonly Dictionary<string, sbyte[]> samples = audio.Samples.ToDictionary(pair => pair.Key, pair => Signed(pair.Value));
    private readonly Queue<(int Period, int Volume, int Samples)> fanfare = new();
    private readonly Queue<Ultima3AmigaNoise> noises = new();
    private Ultima3AmigaMusic? music;
    private AmigaAudioStream? stream;
    private double noiseAt;
    private int demoSong;
    private bool demo, musicStarted;

    private static sbyte[] Signed(byte[] bytes) => [.. bytes.Select(value => (sbyte)value)];

    /// <summary>The host's switch for everything.</summary>
    internal bool Muted { get; set; }
    /// <summary>The host's switch for the songs.</summary>
    internal bool MusicOff { get; set; }

    /// <summary>
    /// The effect for a sound of the game, or -1 for none. The DOS edition's cues are fewer than the Amiga's effects, so
    /// what the sound is for goes first.
    /// </summary>
    internal static int EffectFor(Ultima3SoundEvent sound) => sound.Occasion switch
    {
        Ultima3Occasion.Continued or Ultima3Occasion.TradeRefused => NoEffect,
        Ultima3Occasion.TrapEvaded => 1,
        Ultima3Occasion.SpellHit => 2,
        Ultima3Occasion.SpellFailed => 3,
        Ultima3Occasion.Trap => 4,
        Ultima3Occasion.Alarm => 6,
        Ultima3Occasion.Raised => 7,
        Ultima3Occasion.Treated => 0x0F,
        Ultima3Occasion.Blessed => 0x0D,
        Ultima3Occasion.Swing or Ultima3Occasion.Snake => 8,
        Ultima3Occasion.Horse => 9,
        Ultima3Occasion.MoonGate => 0x0D,
        Ultima3Occasion.Conflict => ConflictEffect,
        Ultima3Occasion.FoeSpell => 0x0F,
        Ultima3Occasion.DragonFire => 0x10,
        Ultima3Occasion.Gremlins or Ultima3Occasion.OfferRefused => 0x11,
        Ultima3Occasion.Victory => VictoryEffect,
        Ultima3Occasion.Spell => 0x13,
        _ => sound.Cue switch
        {
            0xFE => 0,
            0xFF => 1,
            0xF7 => 4,
            0xFB => 5,
            0xF6 => 0x0A,
            0xFC => 0x0B,
            0xF8 => 0x0C,
            _ => NoEffect
        }
    };

    /// <summary>Whether it is one of the two fanfares, which the game waits for.</summary>
    internal static bool IsFanfare(Ultima3SoundEvent sound) => EffectFor(sound) is ConflictEffect or VictoryEffect;

    /// <summary>Sounds what the game reports and returns the seconds it keeps the program from going on.</summary>
    internal double Play(Ultima3SoundEvent sound) => EffectFor(sound) switch
    {
        NoEffect => sound.Cue == SinkingCue ? SinkingSeconds : 0,
        ConflictEffect => PlayFanfare(audio.Conflict),
        VictoryEffect => PlayFanfare(audio.Victory),
        var effect => PlayEffect(effect)
    };

    internal double PlayEffect(int number)
    {
        if (audio.Effects[number] is { } effect)
            paula.PlayOnce(EffectChannel, samples[effect.Sample], effect.Period, EffectVolume);
        return 0;
    }

    private double PlayFanfare(Ultima3AmigaNote[] notes)
    {
        fanfare.Clear();
        paula.TurnOff(EffectChannel);
        paula.SetVolume(EffectChannel, 0);
        paula.SetWave(EffectChannel, waves[Ultima3AmigaAudio.FanfareWave]);
        paula.TurnOn(EffectChannel);
        foreach (var note in notes)
        {
            fanfare.Enqueue((note.Period, EffectVolume, Samples(note.Sounds)));
            fanfare.Enqueue((note.Period, 0, Samples(note.Rests)));
        }
        return notes.Sum(note => note.Sounds + note.Rests) * FanfareUnit;

        static int Samples(int units) => (int)Math.Round(units * FanfareUnit * Ultima3AmigaPaula.SampleRate);
    }

    internal void Play(Ultima3AmigaNoise noise) => noises.Enqueue(noise);

    /// <summary>Asks for a song and the one that follows it. A song that plays already goes on.</summary>
    internal void PlaySong(int song, int next)
    {
        demo = false;
        Request(song, next);
    }

    /// <summary>The songs of the view, one after another, from the first.</summary>
    internal void PlayDemo()
    {
        (demo, demoSong) = (true, 0);
        Request(audio.DemoSongs[0], audio.DemoSongs[1 % audio.DemoSongs.Length]);
    }

    private void Request(int song, int next)
    {
        StartMusic();
        music!.Request(song, next);
    }

    private void StartMusic()
    {
        if (musicStarted)
            return;
        musicStarted = true;
        music = new(audio, Write);
        for (var channel = 0; channel < EffectChannel; channel++)
            paula.SetWave(channel, waves[0]);
    }

    internal void StopMusic() => PlaySong(0, 0);

    internal void Stop()
    {
        musicStarted = demo = false;
        music = null;
        noises.Clear();
        fanfare.Clear();
        for (var channel = 0; channel <= EffectChannel; channel++)
        {
            paula.TurnOff(channel);
            paula.SetVolume(channel, 0);
        }
        stream?.Stop();
    }

    private void Write(Ultima3AmigaWrite write)
    {
        switch (write.Register)
        {
            case Ultima3AmigaRegister.Channels:
                for (var channel = 0; channel < EffectChannel; channel++)
                {
                    paula.TurnOff(channel);
                    if ((write.Value >> channel & 1) != 0)
                        paula.TurnOn(channel);
                }
                break;
            case Ultima3AmigaRegister.Wave: paula.SetWave(write.Channel, waves[Math.Min(write.Value, waves.Length - 1)]); break;
            case Ultima3AmigaRegister.Period: paula.SetPeriod(write.Channel, write.Value); break;
            case Ultima3AmigaRegister.Volume: paula.SetVolume(write.Channel, write.Value); break;
        }
    }

    /// <summary>Keeps the audio device supplied. Call it once a frame.</summary>
    internal void Update()
    {
        stream ??= new(RenderFrame);
        stream.Muted = Muted;
        stream.Update();
    }

    /// <summary>A sixtieth of a second: the player's work of one frame, and what is heard until the next.</summary>
    internal void RenderFrame(Span<short> output)
    {
        if (music is not null)
        {
            // The program silences the songs while a fanfare sounds, but they go on.
            music.Silent = MusicOff || fanfare.Count > 0;
            var before = music.Playing;
            music.Tick();
            if (demo && music.Playing != before)
            {
                demoSong++;
                music.Request(music.Playing, audio.DemoSongs[(demoSong + 1) % audio.DemoSongs.Length]);
            }
        }
        while (!output.IsEmpty)
        {
            var count = output.Length / 2;
            if (fanfare.TryPeek(out var note))
            {
                paula.SetPeriod(EffectChannel, note.Period);
                paula.SetVolume(EffectChannel, note.Volume);
                count = Math.Min(count, Math.Max(note.Samples, 1));
            }
            if (noises.Count > 0)
                count = Math.Min(count, PrepareNoise());
            paula.Render(output[..(count * 2)]);
            output = output[(count * 2)..];
            Pass(count);
        }
    }

    /// <summary>Puts the wave of this moment in its channel and returns for how many samples it stays.</summary>
    private int PrepareNoise()
    {
        var noise = noises.Peek();
        if (noise.Waves.Length == 0)
            return 1;
        var length = noise.Seconds * Ultima3AmigaPaula.SampleRate / noise.Waves.Length;
        var index = Math.Min((int)(noiseAt / length), noise.Waves.Length - 1);
        var (first, second) = noise.Waves[index];
        paula.SetPeriod(NoiseChannel, noise.Period);
        paula.SetVolume(NoiseChannel, NoiseVolume);
        paula.SetWave(NoiseChannel, [(sbyte)first, (sbyte)second]);
        paula.TurnOn(NoiseChannel);
        return Math.Max(1, (int)Math.Ceiling((index + 1) * length - noiseAt));
    }

    private void Pass(int count)
    {
        if (fanfare.TryDequeue(out var note))
        {
            if (note.Samples > count)
            {
                // Put the rest of the note back in front.
                var later = fanfare.ToArray();
                fanfare.Clear();
                fanfare.Enqueue(note with { Samples = note.Samples - count });
                foreach (var next in later)
                    fanfare.Enqueue(next);
            }
            else if (fanfare.Count == 0)
                paula.TurnOff(EffectChannel);
        }
        if (noises.TryPeek(out var noise) && (noiseAt += count) >= noise.Seconds * Ultima3AmigaPaula.SampleRate)
        {
            noises.Dequeue();
            noiseAt = 0;
            if (noises.Count == 0)
                paula.TurnOff(NoiseChannel);
        }
    }

    public void Dispose() => stream?.Dispose();
}
