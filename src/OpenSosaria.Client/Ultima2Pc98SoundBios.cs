using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>A register write and the chip clock at which it reaches the YM2203.</summary>
internal readonly record struct OpnWrite(long Clock, byte Register, byte Value);

/// <summary>
/// What the PC-9801 programs' music routines and the sound board's BIOS do with a song: which registers they write,
/// in which order and when (pc98-audio.md). Time is in YM2203 clocks. The processor's own time is modelled with
/// measured delays, because it decides which timer ticks the BIOS loses.
/// </summary>
internal sealed class Ultima2Pc98SoundBios
{
    private const int TrackCount = 6;
    private const int FmTracks = 3;
    private const int OperatorCount = 4;

    // Fields of an instrument: 51 parameter bytes after a ten-byte name.
    private const int ParameterStart = 10;
    private const int ParameterBytes = 51;
    private const int AlgorithmFeedback = 0;
    private const int AttackRate = 1;
    private const int KeyedOperators = 5;
    private const int DecayRate = 6;
    private const int LfoWave = 10;
    private const int SustainRate = 11;
    private const int LfoDelay = 15;
    private const int ReleaseRate = 16;
    private const int LfoSpeed = 20;
    private const int SustainLevel = 22;
    private const int PitchDepth = 26;
    private const int TotalLevel = 27;
    private const int LevelDepth = 31;
    private const int KeyScale = 32;
    private const int PitchSensitivity = 36;
    private const int Multiple = 37;
    private const int Detune = 42;
    private const int LevelSensitivity = 47;

    private const long Never = long.MaxValue;
    private const byte MaximumLevel = 127;
    private const int DefaultGate = 6;
    private const int GateSteps = 8;
    private const int LargestGate = GateSteps - 1;
    private const int ResetTempo = 120;
    private const int TempoConstant = 8685;
    private const int TimerARange = 1024;
    private const byte LfoTimerReload = 0xe3;
    private const byte SsgVolume = 8;
    private const byte SsgOff = 0xbf;
    private const int LfoFullScale = 0x7fff;

    // Registers of operators 1 to 4 in the BIOS's own order, which is the order of the instrument fields.
    private static ReadOnlySpan<byte> OperatorOffsets => [0, 8, 4, 12];
    // Field order in which a carrier level is applied, for one to four carriers.
    private static ReadOnlySpan<byte> CarrierOrder => [3, 1, 2, 0];
    // The BIOS's pitch values for C to B: an FM frequency number, which the octave turns into a block, and the
    // period of the lowest SSG octave, halved and rounded down for each octave above. A above middle C is 439.3 Hz.
    private static ReadOnlySpan<ushort> FrequencyNumbers =>
        [617, 654, 692, 734, 777, 824, 873, 924, 979, 1038, 1099, 1165];
    private static ReadOnlySpan<ushort> LowestPeriods =>
        [3821, 3607, 3404, 3213, 3033, 2863, 2702, 2550, 2407, 2272, 2144, 2024];

    // Processor time on the PC-9801RS in microseconds (pc98-audio.md, processor time). A register write waits for
    // the chip to finish the previous one, so it hides a little of the work done since.
    private const double WriteSpacing = 73.1;
    private const double WriteTime = 49;
    private const double CallTime = 78;
    private const double VoiceTime = 104;
    private const double SettleTime = 329_760;
    private const double ClearTime = 155;
    private const double StartTime = 685;
    private const double ConversionTime = 980;
    private const double ConversionByteTime = 2.35;
    // How long the title program took to notice the end of its song, and the mean for the game, which looks once in a round of
    // its waiting loop and took 18 to 180 ms.
    private const int TitleSong = 1;
    private const double TitleRepeatTime = 37_950, GameRepeatTime = 106_800;
    private const double EntryTime = -9;
    private const double ExitTime = 40;
    private const double TickTime = -9;
    private const double TrackTime = 10;
    private const double EventTime = 25;
    private const double VolumeTime = 26;
    private const double GateTime = 55;
    private const double MixerTime = 36;
    private const double ModulationTrackTime = 10;
    private const double ModulationTime = 37;
    private const double LevelTime = 24;

    private enum KeyState { Idle, Held, Released }
    private enum LfoState { Restart, Waiting, Running }

    private sealed class Track
    {
        internal Ultima2Pc98MusicEvent[] Events = [];
        internal int Start;
        internal int Position;
        internal bool Playing;
        internal KeyState Key;
        internal int Elapsed, Duration, GateTime;
        internal int Gate = DefaultGate;
        internal int Pitch;
        internal bool LfoEnabled;
        internal LfoState Lfo;
        internal ushort LfoCounter;
        internal short LfoValue;
        internal short LfoSign = 1;
        internal int PitchModulation;
        internal readonly byte[] Voice = new byte[ParameterBytes];
    }

    private readonly Ultima2Pc98Music music;
    private readonly Action<OpnWrite> output;
    private readonly OpnTimers timers = new();
    private readonly Track[] tracks = [.. Enumerable.Range(0, TrackCount).Select(_ => new Track())];
    private long clock;
    private long lastWrite;
    private long repeatAt = Never;
    private bool interrupting;
    private bool paused;
    private int currentTrack;
    private byte timerControl;
    private byte ssgMixer = SsgOff;
    private ushort lfoClock;
    private int tempoDivider;
    private int tempoCounter;

    internal Ultima2Pc98SoundBios(Ultima2Pc98Music music, Action<OpnWrite> output)
    {
        ArgumentNullException.ThrowIfNull(music);
        ArgumentNullException.ThrowIfNull(output);
        (this.music, this.output) = (music, output);
        // Each program installs the BIOS's interrupt routine first, which resets the chip.
        interrupting = true;
        Initialize();
        interrupting = false;
    }

    /// <summary>The song that is playing, or 0.</summary>
    internal int CurrentSong { get; private set; }

    /// <summary>
    /// The programs' play-song routine, called at the given clock. Asking for the current song does nothing.
    /// Song 0 stops the music.
    /// </summary>
    internal void Select(int song, long now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(song);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(song, music.Songs.Length);
        if (song == CurrentSong)
            return;
        CurrentSong = song;
        clock = Math.Max(clock, now);
        paused = true;
        repeatAt = Never;
        Silence();
        if (song == 0)
            return;
        Idle(SettleTime);
        StopBios();
        var events = music.Songs[song - 1].Tracks;
        Spend(ConversionTime + ConversionByteTime * events.Sum(track => track.Sum(ConvertedLength)));
        for (var index = 0; index < TrackCount; index++)
        {
            var track = tracks[index];
            // The instrument set as a track's first event is loaded before the song starts, silenced.
            track.Events = events[index];
            var first = track.Events.Length > 0 && track.Events[0].Kind == Ultima2Pc98MusicEventKind.Voice;
            track.Start = first ? 1 : 0;
            if (index < FmTracks)
            {
                LoadVoice(index, first ? track.Events[0].Value : 0);
                SetVolume(index, 0);
            }
        }
        Spend(StartTime);
        paused = false;
        Play();
    }

    /// <summary>
    /// The BIOS play call. The programs make it again whenever they find that a song has ended, so a repeat keeps
    /// the instruments, levels and gates the song ended with.
    /// </summary>
    private void Play()
    {
        repeatAt = Never;
        foreach (var track in tracks)
        {
            track.Position = track.Start;
            track.Playing = track.Events.Length > track.Start;
        }
        EnableTimers();
    }

    /// <summary>Bytes of BIOS score the programs make from one event.</summary>
    private static int ConvertedLength(Ultima2Pc98MusicEvent item) => item.Kind switch
    {
        Ultima2Pc98MusicEventKind.Voice => 6,
        Ultima2Pc98MusicEventKind.ControlE2 => 4,
        _ => 2
    };

    /// <summary>Services every timer interrupt raised up to and including the given clock.</summary>
    internal void RunUntil(long until)
    {
        while (true)
        {
            timers.Advance(Math.Max(clock, 0));
            var raised = timers.Flags != 0 ? clock : timers.NextFlag;
            if (Math.Min(raised, repeatAt) > until)
                break;
            clock = Math.Max(clock, Math.Min(raised, repeatAt));
            if (raised <= repeatAt)
                Interrupt();
            else
                Play();
        }
        clock = Math.Max(clock, until);
    }

    // Main program side.

    /// <summary>Mutes the FM voices left over from the previous song (the programs' own routine).</summary>
    private void Silence()
    {
        for (var index = 0; index < FmTracks; index++)
        {
            SetVolume(index, 0);
            SetParameter(index, KeyedOperators, 0);
            for (var item = 0; item < OperatorCount; item++)
                SetParameter(index, TotalLevel + item, 0);
            SetParameter(index, KeyedOperators, 0);
        }
        for (var register = 0x80; register < 0x8f; register++)
            Write(register, 0xff);
        for (var index = 0; index < FmTracks; index++)
            Write(0x28, (byte)index);
    }

    /// <summary>The BIOS stop call, which goes on to its initialization.</summary>
    private void StopBios()
    {
        WriteControl(timerControl & 0xf3);
        WriteControl(timerControl & 0xcf | 0x30);
        for (var index = 0; index < TrackCount; index++)
        {
            Mute(index);
            KeyOff(index);
        }
        Initialize();
    }

    /// <summary>Puts the chip and the BIOS work area back to their defaults.</summary>
    private void Initialize()
    {
        Spend(ClearTime);
        for (var index = 0; index < TrackCount; index++)
        {
            // The BIOS leaves the last pitch in place: vibrato on a track that starts with a rest writes it again.
            tracks[index] = new() { Pitch = tracks[index].Pitch };
            KeyOff(index);
            Mute(index + 1);
        }
        for (var register = 0; register < 0xb2; register++)
            if (register is < 0x2d or > 0x2f)
                Write(register, 0);
        (timerControl, ssgMixer) = (0, SsgOff);
        Write(7, ssgMixer);
        for (var register = 8; register < 11; register++)
            Write(register, SsgVolume);
        Write(11, 0xff);
        Write(12, 0);
        Write(13, 1);
        for (var register = 0x90; register < 0x93; register++)
            Write(register, 0);
        WriteControl(0x33);
        SetTempo(ResetTempo);
        Write(0x26, LfoTimerReload);
    }

    // Interrupt side.

    private void Interrupt()
    {
        interrupting = true;
        Spend(EntryTime);
        WriteControl(timerControl & 0xf3);
        timers.Advance(clock);
        var flags = timers.Flags;
        WriteControl(timerControl & 0xcf | flags << 4);
        EnableTimers();
        var finished = false;
        // Timer A is served first, and a timer B flag raised with it is dropped.
        if ((flags & OpnTimers.FlagA) != 0)
        {
            if (tempoCounter == 0 || --tempoCounter == 0)
            {
                tempoCounter = tempoDivider;
                finished = Tick();
            }
        }
        else if ((flags & OpnTimers.FlagB) != 0)
        {
            ModulateTracks();
            currentTrack = FmTracks;
        }
        if (paused || finished)
        {
            WriteControl(timerControl & 0xf3);
            WriteControl(timerControl & 0xcf | 0x30);
            for (var index = 0; index < TrackCount; index++)
                KeyOff(index);
            repeatAt = paused ? Never : clock + Clocks(CurrentSong == TitleSong ? TitleRepeatTime : GameRepeatTime);
        }
        Spend(ExitTime);
        interrupting = false;
    }

    /// <summary>One score unit on every track. Returns true once all of them have ended.</summary>
    private bool Tick()
    {
        var active = false;
        Spend(TickTime);
        for (var index = 0; index < TrackCount; index++)
        {
            Spend(TrackTime);
            currentTrack = index;
            var track = tracks[index];
            while (track.Playing)
            {
                if (track.Key == KeyState.Idle)
                {
                    if (track.Position == track.Events.Length)
                    {
                        track.Playing = false;
                        break;
                    }
                    Spend(EventTime);
                    Perform(index, track.Events[track.Position++]);
                    continue;
                }
                if (track.Elapsed >= track.GateTime && track.Key != KeyState.Released)
                {
                    track.Key = KeyState.Released;
                    KeyOff(index);
                }
                if (track.Elapsed < track.Duration)
                {
                    track.Elapsed++;
                    break;
                }
                track.Key = KeyState.Idle;
                KeyOff(index);
                track.Lfo = LfoState.Restart;
                track.Elapsed = 0;
                track.Playing = track.Position < track.Events.Length;
            }
            active |= track.Playing;
        }
        return !active;
    }

    private void Perform(int index, Ultima2Pc98MusicEvent item)
    {
        var track = tracks[index];
        switch (item.Kind)
        {
            case Ultima2Pc98MusicEventKind.Note:
                StartNote(index, item.Value, item.Duration);
                break;
            case Ultima2Pc98MusicEventKind.Rest:
                KeyOff(index);
                (track.Key, track.Elapsed, track.Duration) = (KeyState.Released, 0, item.Duration);
                break;
            case Ultima2Pc98MusicEventKind.Voice:
                LoadVoice(index, item.Value);
                break;
            case Ultima2Pc98MusicEventKind.ControlE2:
                SetVolume(index, unchecked((byte)(item.Value / 10 * 10 - 5)));
                Spend(GateTime);
                if (item.Value % 10 is var gate and <= LargestGate)
                    track.Gate = gate;
                break;
            case Ultima2Pc98MusicEventKind.ControlFA:
                SetTempo(item.Value);
                break;
        }
    }

    private void StartNote(int index, int note, int duration)
    {
        var track = tracks[index];
        KeyOff(index);
        if (index < FmTracks)
        {
            track.Pitch = note / 12 << 11 | FrequencyNumbers[note % 12];
            WritePitch(index, track.Pitch);
        }
        else
        {
            track.Pitch = LowestPeriods[note % 12] >> note / 12;
            Write((index - FmTracks) * 2, (byte)track.Pitch);
            Write((index - FmTracks) * 2 + 1, (byte)(track.Pitch >> 8));
        }
        (track.Duration, track.GateTime, track.Elapsed) = (duration, duration * (track.Gate + 1) / GateSteps, 0);
        KeyOn(index);
        (track.Key, track.Lfo) = (KeyState.Held, LfoState.Restart);
    }

    private void SetTempo(int tempo)
    {
        WriteControl(timerControl & 0xfe);
        int divider = 1, units;
        while ((units = GateSteps * (TempoConstant / (tempo * divider))) >= TimerARange)
            divider++;
        var reload = TimerARange - units;
        tempoDivider = divider;
        Write(0x24, (byte)(reload >> 2));
        Write(0x25, (byte)(reload & 3));
        WriteControl(timerControl | 1);
        tempoCounter = 0;
    }

    /// <summary>The software vibrato and tremolo, run by timer B for every FM track that holds a note.</summary>
    private void ModulateTracks()
    {
        for (var index = 0; index < TrackCount; index++)
        {
            Spend(ModulationTrackTime);
            var track = tracks[index];
            if (track.LfoEnabled && !Modulate(index, track))
                continue;
            track.LfoCounter++;
        }
        lfoClock++;
    }

    /// <summary>Returns false while the vibrato delay counts down, when the track's counter is left alone.</summary>
    private bool Modulate(int index, Track track)
    {
        var speed = (short)(track.Voice[LfoSpeed] | track.Voice[LfoSpeed + 1] << 8);
        if (track.Key == KeyState.Idle || speed == 0)
        {
            track.Lfo = LfoState.Restart;
            return true;
        }
        if (track.Lfo == LfoState.Restart)
        {
            var delay = track.Voice[LfoDelay];
            if (delay > 1)
            {
                track.LfoCounter = (ushort)((delay - 1) * 4);
                track.Lfo = LfoState.Waiting;
                return true;
            }
            if (delay == 1)
                StartLfo(track);
            else
                (track.LfoCounter, track.LfoValue, track.Lfo) = (lfoClock, (short)lfoClock, LfoState.Running);
        }
        else if (track.Lfo == LfoState.Waiting)
        {
            // Only the low byte counts down.
            track.LfoCounter = (ushort)(track.LfoCounter & 0xff00 | (byte)(track.LfoCounter - 1));
            if ((byte)track.LfoCounter != 0)
                return false;
            StartLfo(track);
        }
        var value = StepLfo(track, speed);
        Spend(ModulationTime);
        if (track.PitchModulation != 0)
        {
            var offset = value * track.PitchModulation / LfoFullScale * track.Pitch / LfoFullScale;
            WritePitch(index, track.Pitch + offset);
        }
        for (var item = 0; item < OperatorCount; item++)
        {
            Spend(LevelTime);
            int depth = (sbyte)track.Voice[LevelDepth];
            var amount = (byte)((track.Voice[LevelSensitivity + item] & 15) * depth / 15) * value / LfoFullScale;
            var level = MaximumLevel - track.Voice[TotalLevel + item];
            Write(0x40 + OperatorOffsets[item] + index, (byte)((sbyte)amount * level / MaximumLevel + level));
        }
        return true;
    }

    private static void StartLfo(Track track) =>
        (track.LfoCounter, track.LfoValue, track.LfoSign, track.Lfo) = (0, 0, 1, LfoState.Running);

    /// <summary>
    /// Advances the waveform: 0 is a ramp, 2 a triangle. The BIOS has four more, which no instrument of the game selects.
    /// </summary>
    private static short StepLfo(Track track, short speed)
    {
        var ramp = track.Voice[LfoWave] == 0;
        if (!ramp && track.Voice[LfoWave] != 2)
            return 0;
        var step = unchecked((short)(speed * track.LfoSign));
        var next = unchecked((short)(track.LfoValue + step));
        if ((next ^ track.LfoValue) >= 0)
            return track.LfoValue = next;
        // A change of sign, at zero as well as at full scale, turns the waveform round and holds it for one step.
        var held = track.LfoValue;
        if (ramp)
            track.LfoValue = unchecked((short)-held);
        else
            track.LfoSign = (short)-track.LfoSign;
        return held;
    }

    // Shared register routines.

    private void KeyOn(int index)
    {
        if (index >= FmTracks)
        {
            var channel = index - FmTracks;
            ssgMixer &= (byte)~(1 << channel);
            Spend(MixerTime);
            Write(7, ssgMixer);
            Write(8 + channel, SsgVolume);
            Spend(MixerTime);
            // Writing the shape back restarts the envelope generator, which the fixed volume ignores.
            Write(13, 1);
            return;
        }
        Write(0x28, (byte)(tracks[index].Voice[KeyedOperators] << 4 | index));
        for (var item = OperatorCount - 1; item >= 0; item--)
            WriteOperator(0x40, index, item, MaximumLevel - tracks[index].Voice[TotalLevel + item]);
    }

    private void KeyOff(int index)
    {
        if (index < FmTracks)
        {
            Write(0x28, (byte)index);
            return;
        }
        Write(8 + index - FmTracks, 0);
        Spend(MixerTime);
        ssgMixer |= (byte)(1 << (index - FmTracks));
        Write(7, ssgMixer);
    }

    private void Mute(int index)
    {
        for (var item = OperatorCount - 1; item >= 0 && index < FmTracks; item--)
            WriteOperator(0x40, index, item, MaximumLevel);
    }

    private void LoadVoice(int index, int instrument)
    {
        Spend(interrupting ? 0 : CallTime);
        KeyOff(index);
        if (index >= FmTracks)
            return;
        Spend(VoiceTime);
        music.Instruments[instrument].AsSpan(ParameterStart, ParameterBytes).CopyTo(tracks[index].Voice);
        WriteVoice(index);
        (tracks[index].LfoEnabled, tracks[index].Lfo) = (true, LfoState.Restart);
    }

    /// <summary>
    /// Sets the level of the algorithm's carriers. Each one rewrites the whole voice. The BIOS takes the algorithm from
    /// the track it handled last. That is the same track except when a program silences the voices of an old song.
    /// </summary>
    private void SetVolume(int index, byte level)
    {
        if (index >= FmTracks)
            return;
        var carriers = (tracks[currentTrack].Voice[AlgorithmFeedback] & 7) switch { < 4 => 1, 4 => 2, 7 => 4, _ => 3 };
        for (var item = 0; item < carriers; item++)
            SetParameter(index, TotalLevel + CarrierOrder[item], level);
    }

    private void SetParameter(int index, int parameter, byte value)
    {
        Spend(interrupting ? VolumeTime : CallTime);
        tracks[index].Voice[parameter] = value;
        WriteVoice(index);
    }

    private void WriteVoice(int index)
    {
        currentTrack = index;
        var voice = tracks[index].Voice;
        Write(0xb0 + index, voice[AlgorithmFeedback]);
        for (var item = OperatorCount - 1; item >= 0; item--)
            WriteOperator(0x50, index, item, voice[KeyScale + item] << 6 | (byte)(31 - voice[AttackRate + item]));
        for (var item = OperatorCount - 1; item >= 0; item--)
            WriteOperator(0x60, index, item, 31 - voice[DecayRate + item]);
        for (var item = OperatorCount - 1; item >= 0; item--)
            WriteOperator(0x70, index, item, 31 - voice[SustainRate + item]);
        for (var item = OperatorCount - 1; item >= 0; item--)
            WriteOperator(0x80, index, item,
                15 - voice[SustainLevel + item] << 4 | (byte)(15 - voice[ReleaseRate + item]));
        for (var item = OperatorCount - 1; item >= 0; item--)
            WriteOperator(0x40, index, item, MaximumLevel - voice[TotalLevel + item]);
        for (var item = OperatorCount - 1; item >= 0; item--)
            WriteOperator(0x30, index, item, voice[Detune + item] << 4 | voice[Multiple + item]);
        tracks[index].PitchModulation = (sbyte)voice[PitchSensitivity] * (sbyte)voice[PitchDepth];
    }

    private void WriteOperator(int register, int index, int item, int value) =>
        Write(register + OperatorOffsets[item] + index, unchecked((byte)value));

    private void WritePitch(int index, int pitch)
    {
        Write(0xa4 + index, (byte)(pitch >> 8));
        Write(0xa0 + index, (byte)pitch);
    }

    private void EnableTimers() => WriteControl(timerControl & 0xc3 | 0x0c);

    private void WriteControl(int value)
    {
        timerControl = (byte)value;
        Write(0x27, timerControl);
    }

    private void Write(int register, byte value)
    {
        Spend(WriteTime);
        clock = Math.Max(clock, lastWrite + Clocks(WriteSpacing));
        lastWrite = clock;
        timers.Write(clock, register, value);
        output(new(clock, (byte)register, value));
    }

    private void Spend(double microseconds)
    {
        // The interrupt routine runs in between the main program's own work.
        if (!interrupting)
            RunUntil(clock);
        clock += Clocks(microseconds);
    }

    private void Idle(double microseconds) => RunUntil(clock + Clocks(microseconds));

    private static long Clocks(double microseconds) => (long)Math.Round(microseconds * Ym2203.ClockRate / 1e6);
}
