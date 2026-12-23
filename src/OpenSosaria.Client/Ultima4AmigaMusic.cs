using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>What the player writes to: a register of a channel, or the switch of channels, a bit each.</summary>
internal enum Ultima4AmigaRegister { TurnOn, TurnOff, Period, Length, Volume, Wave }

/// <summary>A write to the sound chip. A wave is given by its octave, and a length in words.</summary>
internal readonly record struct Ultima4AmigaWrite(Ultima4AmigaRegister Register, int Channel, int Value);

/// <summary>
/// The Amiga edition's music. Every few frames of the screen each voice counts its note down, reads on in its track when
/// it is over, and moves along its envelope. See docs/re/ultima4/amiga-audio.md.
/// </summary>
internal sealed class Ultima4AmigaMusic(Ultima4AmigaAudio audio, Action<Ultima4AmigaWrite> write)
{
    // Commands of a track. A zero leads to them, and settings may follow one another.
    private const byte Command = 0, Rest = 0x80, LengthFlag = 0x80;
    private const byte EndSong = 0, Gate = 0x10, Transpose = 0x11, Unused = 0x12, Attack = 0x18, Decay = 0x20, Sustain = 0x28,
        Release = 0x30, Peak = 0x38, CallPattern = 0x80, ReturnFromPattern = 0x81, EndTrack = 0x82, SkipTwo = 0x83;
    /// <summary>The high byte of a level times four is the volume.</summary>
    private const int VolumeShift = 2;
    internal const int Voices = 3;

    private enum Stage : byte { Silent, Attack, Decay, Sustain, Release }

    private sealed class Voice
    {
        public int Track, Octave;
        public byte Countdown, Length, Gate, Transposition;
        public ushort Attack, Decay, Sustain, Release, Peak, Level;
        public bool Ended;
        public Stage Stage;
        public int Period, Words, Volume, Wave;
    }

    private readonly Voice[] voices = [.. Enumerable.Range(0, Voices).Select(_ => new Voice())];
    private readonly Dictionary<(Ultima4AmigaRegister, int), int> written = [];
    /// <summary>Patterns remember in the score itself where their caller goes on.</summary>
    private byte[] score = [0];
    private byte[] rests = [0];
    private int[] patterns = [];
    private int channels, tracks, wanted, after, rest, countdown, turnsOn;

    /// <summary>The song that plays now. Song 0 is silence.</summary>
    internal int Playing { get; private set; }
    /// <summary>The set of songs in use.</summary>
    internal char Set { get; private set; }
    /// <summary>The songs go on without being heard.</summary>
    internal bool Silent { get; set; }

    /// <summary>Puts another set of songs in place, after which there is silence.</summary>
    internal void Load(char set)
    {
        Silence();
        (Set, score, rests) = (set, [.. audio.Sets[set].Score], audio.Sets[set].Rests);
        foreach (var voice in voices)
            (voice.Stage, voice.Level) = (Stage.Silent, 0);
    }

    /// <summary>
    /// Asks for a song, which starts again when it ends. Asking for the song that plays does not start it again, and a
    /// number that the set does not have is ignored.
    /// </summary>
    internal void Request(int song) => Request(song, song);

    internal void Request(int song, int next)
    {
        if (song < score[0])
            (wanted, after) = (song, next);
    }

    /// <summary>Stops at once.</summary>
    internal void Silence()
    {
        Stop();
        wanted = 0;
    }

    /// <summary>The work of one frame.</summary>
    internal void Tick()
    {
        if (--countdown >= 0)
            return;
        countdown = rest;
        if (wanted == 0)
            Stop();
        else
        {
            if (wanted != Playing)
                Begin(wanted);
            // The end of a song starts the next one within the same frame.
            while (!PlayVoices())
            {
                if (after == 0)
                {
                    Stop();
                    break;
                }
                Begin(wanted = after < score[0] ? after : Playing);
            }
        }
        Flush();
    }

    private void Stop()
    {
        if (Playing != 0)
            write(new(Ultima4AmigaRegister.TurnOff, 0, (1 << Voices) - 1));
        Playing = 0;
    }

    private void Begin(int song)
    {
        Playing = song;
        countdown = rest = rests[song];
        var start = Word(1 + song * 2);
        tracks = score[start];
        channels = Math.Min(tracks, Voices);
        var at = start + 1;
        for (var channel = 0; channel < tracks; channel++, at += 2)
            if (channel < channels)
            {
                var voice = voices[channel];
                (voice.Track, voice.Transposition, voice.Ended, voice.Countdown) = (start + Word(at), 0, false, 1);
            }
        patterns = new int[score[at++]];
        for (var pattern = 0; pattern < patterns.Length; pattern++, at += 2)
            patterns[pattern] = start + Word(at);
        turnsOn = (1 << channels) - 1;
    }

    private int Word(int at) => BinaryPrimitives.ReadUInt16LittleEndian(score.AsSpan(at));

    /// <summary>One step of all voices. False when the song is over.</summary>
    private bool PlayVoices()
    {
        var going = false;
        for (var channel = channels - 1; channel >= 0; channel--)
        {
            var voice = voices[channel];
            if (!voice.Ended)
            {
                going = true;
                if (--voice.Countdown == 0 && !ReadTrack(channel, voice))
                    return false;
                if (voice.Ended)
                    continue;
            }
            Shape(voice);
        }
        return going;
    }

    /// <summary>One step of a voice's envelope.</summary>
    private static void Shape(Voice voice)
    {
        switch (voice.Stage)
        {
            case Stage.Silent:
                return;
            case Stage.Attack:
                var raised = voice.Level + voice.Attack;
                voice.Level = (ushort)raised;
                if (raised > ushort.MaxValue || raised >= voice.Peak)
                    (voice.Level, voice.Stage) = (voice.Peak, Stage.Decay);
                break;
            case Stage.Decay:
                var lowered = voice.Level - voice.Decay;
                voice.Level = (ushort)lowered;
                if (lowered < voice.Sustain)
                    (voice.Level, voice.Stage) = (voice.Sustain, Stage.Sustain);
                break;
            case Stage.Release:
                if (voice.Level < voice.Release)
                    (voice.Level, voice.Stage) = (0, Stage.Silent);
                else
                    voice.Level -= voice.Release;
                break;
        }
        if (voice.Stage is not (Stage.Silent or Stage.Release) && voice.Countdown < voice.Gate)
            voice.Stage = Stage.Release;
        voice.Volume = voice.Level >> 8 << VolumeShift;
    }

    /// <summary>Reads up to the next note or rest. False when the song ends.</summary>
    private bool ReadTrack(int channel, Voice voice)
    {
        while (true)
        {
            var value = score[voice.Track++];
            if (value == Command)
            {
                if (!Obey(channel, voice))
                    return false;
                if (voice.Ended)
                    return true;
            }
            else if (value > Rest)
                voice.Length = (byte)(value & ~LengthFlag);
            else
            {
                if (value == Rest)
                    voice.Stage = Stage.Release;
                else
                    Sound(voice, value);
                voice.Countdown = voice.Length;
                return true;
            }
        }
    }

    private void Sound(Voice voice, byte value)
    {
        var (octave, note) = Math.DivRem((int)(byte)(value + voice.Transposition), Ultima4AmigaAudio.NotesPerOctave);
        voice.Period = audio.Periods[note];
        if (octave != voice.Octave)
        {
            voice.Octave = octave;
            voice.Wave = Math.Min(octave, Ultima4AmigaAudio.WaveCount - 1);
            voice.Words = Ultima4AmigaAudio.LongestWave / 2 >> voice.Wave;
        }
        voice.Stage = Stage.Attack;
    }

    /// <summary>Commands until one that returns to the notes. False when it ends the song.</summary>
    private bool Obey(int channel, Voice voice)
    {
        while (true)
            switch (score[voice.Track++])
            {
                case EndSong: return false;
                case Gate: voice.Gate = score[voice.Track++]; break;
                case Transpose: voice.Transposition = score[voice.Track++]; break;
                case Unused: ReadWord(); break;
                case Attack: voice.Attack = ReadWord(); break;
                case Decay: voice.Decay = ReadWord(); break;
                case Sustain: voice.Sustain = ReadWord(); break;
                case Release: voice.Release = ReadWord(); break;
                case Peak: voice.Peak = ReadWord(); break;
                case CallPattern:
                    if (score[voice.Track++] is var called && called < patterns.Length)
                    {
                        BinaryPrimitives.WriteUInt16LittleEndian(score.AsSpan(patterns[called] + channel * 2), (ushort)voice.Track);
                        voice.Track = patterns[called] + tracks * 2;
                    }
                    return true;
                case ReturnFromPattern:
                    voice.Track = Word(patterns[score[voice.Track]] + channel * 2);
                    return true;
                case EndTrack:
                    (voice.Ended, voice.Stage) = (true, Stage.Release);
                    return true;
                case SkipTwo:
                    ReadWord();
                    return true;
                default:
                    return true;
            }

        ushort ReadWord()
        {
            voice.Track += 2;
            return (ushort)Word(voice.Track - 2);
        }
    }

    /// <summary>Tells the chip what has changed.</summary>
    private void Flush()
    {
        for (var channel = 0; channel < Voices; channel++)
        {
            var voice = voices[channel];
            Put(Ultima4AmigaRegister.Period, channel, voice.Period);
            Put(Ultima4AmigaRegister.Length, channel, voice.Words);
            Put(Ultima4AmigaRegister.Volume, channel, Silent ? 0 : voice.Volume);
            Put(Ultima4AmigaRegister.Wave, channel, voice.Wave);
        }
        if (turnsOn != 0)
            write(new(Ultima4AmigaRegister.TurnOn, 0, turnsOn));
        turnsOn = 0;
    }

    private void Put(Ultima4AmigaRegister register, int channel, int value)
    {
        if (written.GetValueOrDefault((register, channel)) == value)
            return;
        written[(register, channel)] = value;
        write(new(register, channel, value));
    }
}
