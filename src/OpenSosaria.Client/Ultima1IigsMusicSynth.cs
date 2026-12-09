using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// Plays a Vitesse song the way MIDI Synth drives the Apple IIGS sound chip (iigs-audio.md, synthesizer
/// behaviour): seven four-oscillator voices, two envelopes per voice updated by a 200.8 Hz timer, and the 60 Hz
/// sequencer. Output is signed 16-bit mono at the chip's own sample rate, streamed so notes ring across the loop.
/// </summary>
internal sealed class Ultima1IigsMusicSynth
{
    /// <summary>The chip's output rate with 32 oscillators scanned: 894,886 Hz / 34.</summary>
    internal const int SampleRate = 26320;
    private const double ChipRate = 894886.0 / 34;
    private const double SamplesPerHeartbeat = ChipRate / Ultima1IigsMusic.TicksPerSecond;
    // The timer oscillator: frequency 1000 through a 256-byte table at resolution 0 wraps every 131.072 samples.
    private const double SamplesPerTimerRun = 256.0 * 512 / 1000;
    private const double TimerRunsPerSecond = ChipRate / SamplesPerTimerRun;

    private const int VoiceCount = 7;
    private const int StartAge = 64;
    private const int LevelShift = 8;
    private const int StartLevel = 24 << LevelShift;
    private const int EndLevel = StartLevel;
    private const int MaximumLevel = 127 << LevelShift;
    private const int MaximumStep = 0x7fff;
    private const int ChannelVolume = 127;
    private const int SilentSample = 128;
    private const int MixShift = 2;

    private const int LowestPlayedNote = 36;
    private const int HighestPlayedNote = 96;
    private const int PitchUnitsPerSemitone = 64;
    private const int FrequencySteps = 384;
    private const int FrequencyBlocks = 10;
    private const double TopFrequencyBase = 20905.12;

    // Full-scale (0 to 127) sweep time of each envelope rate, from rate 31 down to 0, as the MIDI Synth ERS publishes.
    // [U] The tool's own per-run steps differ from these by up to about 4%.
    private static readonly double[] FullScaleSeconds =
    [
        0.00, 0.01, 0.02, 0.03, 0.04, 0.05, 0.06, 0.08, 0.09, 0.12, 0.16, 0.18, 0.23, 0.28, 0.32, 0.43,
        0.54, 0.64, 0.82, 1.02, 1.26, 1.56, 1.93, 2.39, 2.96, 3.66, 4.52, 5.59, 6.92, 8.55, 10.53, 13.08
    ];

    private static readonly int[] RateSteps = Enumerable.Range(0, 32).Select(rate =>
    {
        var seconds = FullScaleSeconds[31 - rate];
        return seconds == 0 ? MaximumStep
            : (int)Math.Min(MaximumStep, Math.Round(MaximumLevel / (seconds * TimerRunsPerSecond)));
    }).ToArray();

    private static readonly int[] FrequencyBase = Enumerable.Range(0, FrequencySteps)
        .Select(step => (int)Math.Round(TopFrequencyBase * Math.Pow(2, step / (double)FrequencySteps))).ToArray();

    private enum OscillatorMode { Loop, OneShot, Swap }

    // Oscillator A and B modes per configuration; B waits until A hands over in configurations 3-5.
    private static readonly (OscillatorMode A, OscillatorMode B, bool BWaits)[] Configurations =
    [
        (OscillatorMode.Loop, OscillatorMode.Loop, false),
        (OscillatorMode.OneShot, OscillatorMode.Loop, false),
        (OscillatorMode.OneShot, OscillatorMode.OneShot, false),
        (OscillatorMode.Swap, OscillatorMode.Loop, true),
        (OscillatorMode.Swap, OscillatorMode.OneShot, true),
        (OscillatorMode.Swap, OscillatorMode.Swap, true)
    ];

    private sealed class Oscillator
    {
        internal int Start;
        internal int Size;
        internal int Shift;
        internal long Accumulator;
        internal int Frequency;
        internal int Volume;
        internal OscillatorMode Mode;
        internal bool Running;
    }

    private sealed class Envelope
    {
        internal readonly (int Level, int Step, bool Decay)[] Segments = new (int, int, bool)[8];
        internal int Index;
        internal int Target;
        internal int Step;
        internal int Level;
        internal int DecayExtra;
    }

    private const int SustainSegment = 4;
    private const int Release1Segment = 5;

    private sealed class Voice
    {
        internal readonly Oscillator[] Oscillators = [new(), new(), new(), new()];
        internal readonly Envelope[] Envelopes = [new(), new()];
        internal readonly int[] OscillatorVolumes = new int[4];
        internal int Age;
        internal bool Released;
        internal int Channel;
        internal int Note;
    }

    private readonly Ultima1IigsMusic music;
    private readonly byte[] ram;
    private readonly Dictionary<int, Ultima1IigsInstrument> instruments;
    private readonly Voice[] voices = Enumerable.Range(0, VoiceCount).Select(_ => new Voice()).ToArray();
    private readonly Queue<Ultima1IigsMusicEvent> messages = new();
    private long heartbeat;
    private long songBase;
    private int nextEvent;
    private double nextHeartbeatSample;
    private double nextTimerSample;
    private long sample;

    internal Ultima1IigsMusicSynth(Ultima1IigsMusic music)
    {
        this.music = music;
        ram = music.Waves.ToArray();
        instruments = music.Instruments.GroupBy(instrument => instrument.Number)
            .ToDictionary(group => group.Key, group => group.Last());
    }

    /// <summary>Renders the next samples of the song, looping it for as long as it is called.</summary>
    internal void Render(Span<short> output)
    {
        for (var i = 0; i < output.Length; i++)
        {
            if (sample >= nextHeartbeatSample)
            {
                RunSequencer();
                nextHeartbeatSample += SamplesPerHeartbeat;
            }
            if (sample >= nextTimerSample)
            {
                RunTimer();
                nextTimerSample += SamplesPerTimerRun;
            }
            output[i] = Mix();
            sample++;
        }
    }

    /// <summary>Renders the given number of seconds from the start of the song as 16-bit mono PCM bytes.</summary>
    internal static byte[] RenderSeconds(Ultima1IigsMusic music, double seconds)
    {
        var samples = new short[(int)(seconds * SampleRate)];
        new Ultima1IigsMusicSynth(music).Render(samples);
        var pcm = new byte[samples.Length * sizeof(short)];
        Buffer.BlockCopy(samples, 0, pcm, 0, pcm.Length);
        return pcm;
    }

    // The 60 Hz heartbeat queues every event due this tick; a restart continues from the first event at once.
    private void RunSequencer()
    {
        if (music.Events.Count == 0)
            return;
        var guard = music.Events.Count + 1;
        while (guard-- > 0)
        {
            var e = music.Events[nextEvent];
            if (songBase + e.Tick > heartbeat)
                break;
            if (e.Kind == Ultima1IigsMusicEventKind.Restart)
            {
                songBase += e.Tick;
                nextEvent = 0;
                if (e.Tick == 0)
                    break;
                continue;
            }
            messages.Enqueue(e);
            nextEvent++;
        }
        heartbeat++;
    }

    // One synthesizer timer run: handle queued messages, then step every voice's envelopes.
    private void RunTimer()
    {
        while (messages.TryDequeue(out var e))
        {
            if (e.Kind == Ultima1IigsMusicEventKind.NoteOn && e.Value > 0)
                NoteOn(e.Channel, e.Note, e.Value);
            else if (e.Kind is Ultima1IigsMusicEventKind.NoteOn or Ultima1IigsMusicEventKind.NoteOff)
                NoteOff(e.Channel, e.Note);
            // Controllers: no song sends one (iigs-audio.md, sequence and timing).
        }

        foreach (var voice in voices)
        {
            if (voice.Age == 0)
                continue;
            var level = 0;
            for (var g = 0; g < 2; g++)
            {
                var envelope = voice.Envelopes[g];
                StepEnvelope(envelope);
                level = Math.Max(level, envelope.Level);
                var r = Product(2 * (envelope.Level >> LevelShift), 2 * ChannelVolume);
                voice.Oscillators[2 * g].Volume = Product(r, voice.OscillatorVolumes[2 * g]);
                voice.Oscillators[2 * g + 1].Volume = Product(r, voice.OscillatorVolumes[2 * g + 1]);
            }
            if (level < EndLevel)
                Silence(voice);
        }
    }

    private static int Product(int a, int b) => Math.Min(255, a * b / 255);

    private void NoteOn(int channel, int note, int velocity)
    {
        if (!instruments.TryGetValue(channel, out var instrument))
            return;
        var voice = Allocate();
        if (voice is null)
            return;

        voice.Channel = channel;
        voice.Note = note;
        voice.Age = StartAge;
        voice.Released = false;
        var keyIndex = instrument.KeyIndexFor(note);
        var velocityFactor = VelocityFactor(instrument.First.Envelope.VelocityGain, velocity);
        var playedPitch = FoldNote(note) * PitchUnitsPerSemitone;
        var generators = new[] { instrument.First, instrument.Second };
        for (var g = 0; g < 2; g++)
        {
            var key = generators[g].Keys[keyIndex];
            var (aMode, bMode, bWaits) = Configurations[key.Config];
            Start(voice.Oscillators[2 * g], key.A, aMode, true, playedPitch, key.Detune);
            Start(voice.Oscillators[2 * g + 1], key.B, bMode, !bWaits, playedPitch, -key.Detune);
            voice.OscillatorVolumes[2 * g] = Product(2 * key.A.Volume, velocityFactor);
            voice.OscillatorVolumes[2 * g + 1] = Product(2 * key.B.Volume, velocityFactor);
            InitialiseEnvelope(voice.Envelopes[g], generators[g].Envelope, note);
        }
    }

    private void Start(Oscillator oscillator, Ultima1IigsWave wave, OscillatorMode mode, bool running, int playedPitch,
        int detune)
    {
        oscillator.Size = wave.Size;
        oscillator.Start = wave.Address & ~(wave.Size - 1);
        oscillator.Shift = 9 + Resolution(wave.SizeCode) - wave.SizeCode;
        oscillator.Frequency = (Frequency((playedPitch + wave.PitchOffset) & 0x7fff) + detune) & 0xffff;
        oscillator.Mode = mode;
        oscillator.Running = running;
        oscillator.Accumulator = 0;
        oscillator.Volume = 0;
    }

    /// <summary>MIDI Synth pairs each wave size with a chip resolution: 0 below 2 KiB, else the size code.</summary>
    internal static int Resolution(int sizeCode) => sizeCode < 3 ? 0 : sizeCode;

    /// <summary>Notes below 36 and above 96 are played in the nearest octave of that range.</summary>
    internal static int FoldNote(int note)
    {
        while (note < LowestPlayedNote)
            note += 12;
        while (note > HighestPlayedNote)
            note -= 12;
        return note;
    }

    /// <summary>The chip frequency register for a pitch in 1/64 semitones (iigs-audio.md, pitch).</summary>
    internal static int Frequency(int pitch)
    {
        var step = pitch / 2;
        // [?] Pitches past the tool's ten-octave table read outside it; the top octave is used.
        var block = Math.Min(step / FrequencySteps, FrequencyBlocks - 1);
        return FrequencyBase[step % FrequencySteps] >> (FrequencyBlocks - block);
    }

    /// <summary>The velocity factor for an instrument's velocity gain (iigs-audio.md, volume).</summary>
    internal static int VelocityFactor(int gain, int v) => gain switch
    {
        0 => (v >> 1) + (v >> 2) + (v >> 3) + 16,
        1 => (v >> 1) + (v >> 2) + (v >> 4) + 24,
        2 => (v >> 1) + (v >> 2) + 32,
        3 => (v >> 1) + (v >> 3) + (v >> 4) + 40,
        4 => (v >> 1) + (v >> 3) + 48,
        5 => (v >> 1) + (v >> 4) + 56,
        6 => (v >> 1) + 64,
        7 => (v >> 2) + (v >> 3) + 80,
        8 => (v >> 2) + 96,
        9 => (v >> 3) + 112,
        _ => 127
    };

    /// <summary>The decay segments' extra step per unit of decay gain for a note (iigs-audio.md, envelope).</summary>
    internal static int DecayGainSteps(int note)
    {
        // [?] Below note 36 the tool reads outside its table; no extra step is added.
        var k = Math.Min(note, HighestPlayedNote) - LowestPlayedNote;
        return k switch
        {
            < 3 => 0,
            < 12 => k / 3,
            < 24 => (k - 12) / 2 + 4,
            < 37 => k - 14,
            _ => 2 * k - 50
        };
    }

    internal static int RateStep(int rate) => RateSteps[rate];

    private static void InitialiseEnvelope(Envelope envelope, Ultima1IigsEnvelope e, int note)
    {
        var s = envelope.Segments;
        s[0] = (e.AttackLevel, RateSteps[e.AttackRate], false);
        s[1] = (e.Decay1Level, RateSteps[e.Decay1Rate], true);
        s[2] = (e.Decay2Level, RateSteps[e.Decay2Rate], true);
        s[3] = (e.SustainLevel, RateSteps[e.Decay3Rate], true);
        s[SustainSegment] = (0, 0, false);
        s[Release1Segment] = (e.Release1Level, RateSteps[e.Release1Rate], false);
        s[6] = (e.Release2Level, RateSteps[e.Release2Rate], false);
        s[7] = (0, RateSteps[e.Release3Rate], false);
        envelope.DecayExtra = e.DecayGain * DecayGainSteps(note);
        envelope.Level = StartLevel;
        envelope.Index = 0;
        envelope.Target = s[0].Level << LevelShift;
        envelope.Step = s[0].Step;
    }

    private static void StepEnvelope(Envelope envelope)
    {
        if (envelope.Step == 0)
            return;
        var next = envelope.Level + envelope.Step;
        var reached = envelope.Step > 0 ? next > MaximumStep || next >= envelope.Target
            : next < 0 || next < envelope.Target;
        if (!reached)
        {
            envelope.Level = next;
            return;
        }

        envelope.Level = envelope.Target;
        if (envelope.Target == 0)
            return;
        envelope.Index++;
        if (envelope.Index >= envelope.Segments.Length)
        {
            envelope.Step = 0;
            return;
        }
        var (level, step, decay) = envelope.Segments[envelope.Index];
        if (decay)
            step = Math.Min(MaximumStep, step + envelope.DecayExtra);
        var target = level << LevelShift;
        envelope.Step = target >= envelope.Target ? step : -step;
        envelope.Target = target;
    }

    private void NoteOff(int channel, int note)
    {
        var voice = voices.FirstOrDefault(v => v.Age != 0 && !v.Released && v.Channel == channel && v.Note == note);
        if (voice is null)
            return;
        // Sustain is never pressed in the Vitesse songs, so the release starts at once.
        foreach (var envelope in voice.Envelopes)
        {
            envelope.Index = Release1Segment - 1;
            envelope.Target = envelope.Level;
            envelope.Step = 1;
        }
        voice.Age = voice.Age / 2 + 1;
        voice.Released = true;
    }

    // The first free voice, else the oldest released voice, else the oldest held voice; every active age drops by one.
    private Voice? Allocate()
    {
        Voice? released = null, held = null;
        foreach (var voice in voices)
        {
            if (voice.Age == 0)
                return voice;
            voice.Age = Math.Max(1, voice.Age - 1);
            if (voice.Released)
            {
                if (released is null || voice.Age < released.Age)
                    released = voice;
            }
            else if (held is null || voice.Age < held.Age)
                held = voice;
        }
        var stolen = released ?? held;
        if (stolen is not null)
            Silence(stolen);
        return stolen;
    }

    private static void Silence(Voice voice)
    {
        voice.Age = 0;
        foreach (var oscillator in voice.Oscillators)
        {
            oscillator.Running = false;
            oscillator.Volume = 0;
        }
    }

    private short Mix()
    {
        var mix = 0;
        foreach (var voice in voices)
        {
            if (voice.Age == 0)
                continue;
            var o = voice.Oscillators;
            for (var i = 0; i < o.Length; i++)
            {
                var oscillator = o[i];
                if (!oscillator.Running)
                    continue;
                var address = oscillator.Accumulator >> oscillator.Shift;
                if (address >= oscillator.Size)
                {
                    if (oscillator.Mode == OscillatorMode.Loop)
                    {
                        oscillator.Accumulator &= ((long)oscillator.Size << oscillator.Shift) - 1;
                        address = oscillator.Accumulator >> oscillator.Shift;
                    }
                    else
                    {
                        oscillator.Running = false;
                        oscillator.Accumulator = 0;
                        if (oscillator.Mode == OscillatorMode.Swap)
                        {
                            var partner = o[i ^ 1];
                            partner.Running = true;
                            partner.Accumulator = 0;
                        }
                        continue;
                    }
                }
                mix += (ram[oscillator.Start + (int)address] - SilentSample) * oscillator.Volume;
                oscillator.Accumulator += oscillator.Frequency;
            }
        }
        return (short)Math.Clamp(mix >> MixShift, short.MinValue, short.MaxValue);
    }
}
