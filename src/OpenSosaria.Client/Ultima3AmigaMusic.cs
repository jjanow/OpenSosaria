using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>What the player writes to: a register of a channel, or the switch of all channels.</summary>
internal enum Ultima3AmigaRegister { Channels, Wave, Period, Volume }

/// <summary>
/// A write to the sound chip. A wave is given by its octave, and its length goes with it. The channels are a bit each.
/// </summary>
internal readonly record struct Ultima3AmigaWrite(Ultima3AmigaRegister Register, int Channel, int Value);

/// <summary>
/// The Amiga edition's music. Once a frame of the screen every voice's volume follows its envelope, and a voice whose
/// note is over reads on in its track. See docs/re/ultima3/amiga-audio.md.
/// </summary>
internal sealed class Ultima3AmigaMusic(Ultima3AmigaAudio audio, Action<Ultima3AmigaWrite> write)
{
    // Commands of a track. A zero leads to them, and settings may follow one another.
    private const byte Command = 0, Rest = 0x80, LengthFlag = 0x80;
    private const byte FirstSetting = 0x10, SettingsEnd = 0x3A, FirstWideSetting = 0x18;
    private const byte CallPattern = 0x80, ReturnFromPattern = 0x81, EndTrack = 0x82, Hang = 0x83, SkipTwo = 0x84, SkipOne = 0x85;
    /// <summary>A voice at this level is left alone, and the level's high byte times four is the volume.</summary>
    private const int LevelLimit = 0x1000, VolumeShift = 2;
    private const int NotesPerOctave = 12, VoiceSlots = 4;
    // Where the settings of the voices stand in the player's table, four words to each.
    private const int GateAt = 0, TransposeAt = 1, AttackAt = 8, DecayAt = 0x10, SustainAt = 0x18, ReleaseAt = 0x20, PeakAt = 0x28,
        LevelAt = 0x30, LengthAt = 0x40, StageAt = 0x41, OctaveAt = 0x48;

    private enum Stage : byte { Silent, Attack, Decay, Sustain, Release }

    private sealed class Voice
    {
        public int Track;
        public byte Countdown, Length;
        public bool Ended;
        public Stage Stage;
        public int Octave;
        public ushort Level;
        /// <summary>What a track can set, by the setting's number.</summary>
        public readonly byte[] Settings = new byte[SettingsEnd - FirstSetting];
        public ushort Setting(int at) => BinaryPrimitives.ReadUInt16LittleEndian(Settings.AsSpan(at));
    }

    /// <summary>Patterns remember in the score itself where their caller goes on.</summary>
    private readonly byte[] score = [.. audio.Score];
    private readonly Voice[] voices = [.. Enumerable.Range(0, VoiceSlots).Select(index => Start(audio.Voices, index))];
    private int[] patterns = [];
    private int channels, playing, wanted, after;

    /// <summary>The song that plays now. Song 0 is silence.</summary>
    internal int Playing => playing;
    /// <summary>The envelopes go on without being heard.</summary>
    internal bool Silent { get; set; }

    private static Voice Start(byte[] table, int index)
    {
        var voice = new Voice
        {
            Level = BinaryPrimitives.ReadUInt16LittleEndian(table.AsSpan(LevelAt + index * 2)),
            Length = table[LengthAt + index * 2],
            Stage = (Stage)table[StageAt + index * 2],
            Octave = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(OctaveAt + index * 2))
        };
        foreach (var setting in (ReadOnlySpan<int>)[GateAt, AttackAt, DecayAt, SustainAt, ReleaseAt, PeakAt])
            table.AsSpan(setting + index * 2, 2).CopyTo(voice.Settings.AsSpan(setting));
        return voice;
    }

    /// <summary>
    /// Asks for a song, and for the one that follows when it ends. Asking for the song that plays does not start it again.
    /// </summary>
    internal void Request(int song, int next) => (wanted, after) = (song, next);

    /// <summary>The work of one frame.</summary>
    internal void Tick()
    {
        var song = wanted < score[0] ? wanted : 0;
        if (song != playing || channels == 0)
            Begin(song);
        while (true)
        {
            for (var channel = channels - 1; channel >= 0; channel--)
                Shape(channel);
            if (PlayNotes())
                return;
            // The end of a song starts the next one within the same frame.
            Begin(wanted = after < score[0] ? after : 0);
        }
    }

    private void Begin(int song)
    {
        playing = song;
        var start = Word(1 + song * 2);
        channels = Math.Min((int)score[start], VoiceSlots);
        var at = start + 1;
        for (var channel = 0; channel < channels; channel++, at += 2)
        {
            var voice = voices[channel];
            voice.Track = start + Word(at);
            (voice.Settings[TransposeAt], voice.Ended, voice.Countdown) = (0, false, 1);
        }
        patterns = new int[score[at++]];
        for (var pattern = 0; pattern < patterns.Length; pattern++, at += 2)
            patterns[pattern] = start + Word(at);
        write(new(Ultima3AmigaRegister.Channels, 0, (1 << channels) - 1));
    }

    private int Word(int at) => BinaryPrimitives.ReadUInt16LittleEndian(score.AsSpan(at));

    /// <summary>One step of a voice's envelope.</summary>
    private void Shape(int channel)
    {
        var voice = voices[channel];
        if (voice.Level >= LevelLimit || voice.Stage == Stage.Silent)
            return;
        switch (voice.Stage)
        {
            case Stage.Attack:
                voice.Level += voice.Setting(AttackAt);
                if (voice.Level >= voice.Setting(PeakAt))
                    (voice.Level, voice.Stage) = (voice.Setting(PeakAt), Stage.Decay);
                break;
            case Stage.Decay:
                voice.Level -= voice.Setting(DecayAt);
                if (voice.Level <= voice.Setting(SustainAt))
                    (voice.Level, voice.Stage) = (voice.Setting(SustainAt), Stage.Sustain);
                break;
            case Stage.Release:
                if (voice.Level < voice.Setting(ReleaseAt))
                {
                    (voice.Level, voice.Stage) = (0, Stage.Silent);
                    return;
                }
                voice.Level -= voice.Setting(ReleaseAt);
                break;
        }
        if (voice.Countdown < voice.Settings[GateAt])
            voice.Stage = Stage.Release;
        write(new(Ultima3AmigaRegister.Volume, channel, Silent ? 0 : voice.Level >> 8 << VolumeShift));
    }

    /// <summary>Counts the notes down and reads the next ones. False when the song is over.</summary>
    private bool PlayNotes()
    {
        var going = false;
        for (var channel = channels - 1; channel >= 0; channel--)
        {
            var voice = voices[channel];
            if (voice.Ended)
                continue;
            going = true;
            if (--voice.Countdown == 0 && !ReadTrack(channel, voice))
                return false;
        }
        return going;
    }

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
                    Sound(channel, voice, value);
                voice.Countdown = voice.Length;
                return true;
            }
        }
    }

    private void Sound(int channel, Voice voice, byte value)
    {
        var (octave, note) = Math.DivRem((int)(byte)(value + voice.Settings[TransposeAt] - NotesPerOctave), NotesPerOctave);
        write(new(Ultima3AmigaRegister.Period, channel, audio.Periods[note]));
        if (octave != voice.Octave)
        {
            voice.Octave = octave;
            write(new(Ultima3AmigaRegister.Wave, channel, octave));
        }
        voice.Stage = Stage.Attack;
    }

    /// <summary>Commands until one that returns to the notes. False when it ends the song.</summary>
    private bool Obey(int channel, Voice voice)
    {
        while (true)
        {
            var command = score[voice.Track++];
            switch (command)
            {
                case 0:
                    return false;
                case >= FirstSetting and < SettingsEnd:
                    voice.Settings[command - FirstSetting] = score[voice.Track++];
                    if (command >= FirstWideSetting)
                        voice.Settings[command - FirstSetting + 1] = score[voice.Track++];
                    continue;
                case CallPattern:
                    if (score[voice.Track++] is var called && called < patterns.Length)
                    {
                        BinaryPrimitives.WriteUInt16LittleEndian(score.AsSpan(patterns[called] + channel * 2), (ushort)voice.Track);
                        voice.Track = patterns[called] + channels * 2;
                    }
                    return true;
                case ReturnFromPattern:
                    voice.Track = Word(patterns[score[voice.Track]] + channel * 2);
                    return true;
                case EndTrack:
                    (voice.Ended, voice.Stage) = (true, Stage.Release);
                    return true;
                case Hang:
                    throw new InvalidDataException("An Amiga song stops the program.");
                case SkipTwo:
                    voice.Track += 2;
                    return true;
                case SkipOne:
                    voice.Track++;
                    return true;
                default:
                    return true;
            }
        }
    }
}
