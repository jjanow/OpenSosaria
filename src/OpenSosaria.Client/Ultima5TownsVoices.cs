using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The FM half of the FM Towns' own sound driver: instruments, notes and volumes of six voices as writes to the chip. See
/// docs/re/ultima5/fmtowns-audio.md, voices.
/// </summary>
/// <param name="write">Takes the bank of three voices, the register and its value.</param>
internal sealed class Ultima5TownsVoices(Ultima5TownsAudio audio, Action<int, int, byte> write)
{
    private const int Operators = 4, NextOperator = 4;
    private const int FirstRegister = 0x30, LevelRegister = 0x40, ReleaseRegister = 0x80, LowPitchRegister = 0xA0, HighPitchRegister = 0xA4,
        ConnectionRegister = 0xB0, PanRegister = 0xB4, KeyRegister = 0x28;
    private const int AllOperators = 0xF0, FastestRelease = 0x0F, SilentLevel = 0x7F, LowestNote = 12, LowestPitch = 0x268;
    // Places in an instrument, whose registers from 30 on follow each other an operator at a time.
    private const int LevelsAt = Operators, ReleasesAt = 5 * Operators, ConnectionAt = 6 * Operators, PanAt = ConnectionAt + 1;
    /// <summary>The operators that are heard, by the order of their registers, for each of the eight ways to connect them.</summary>
    private static readonly int[] heard = [0b1000, 0b1000, 0b1000, 0b1000, 0b1100, 0b1110, 0b1110, 0b1111];

    private sealed class Voice
    {
        public byte[] Instrument = new byte[Ultima5TownsAudio.InstrumentSize];
        public int Volume = Ultima5TownsAudio.LastVolume, Velocity = Ultima5TownsAudio.LastVolume;
        public bool IsKeyed;
    }

    private readonly Voice[] voices = [.. Enumerable.Range(0, Ultima5TownsAudio.Voices).Select(_ => new Voice())];

    internal void SetInstrument(int number, int instrument)
    {
        var voice = voices[number];
        voice.Instrument = audio.Instruments[instrument];
        var audible = Heard(voice);
        for (var i = 0; i < ConnectionAt; i++)
            // What is heard stays silent until the next note or volume.
            Write(number, FirstRegister + i * NextOperator, i is >= LevelsAt and < 2 * LevelsAt && (audible >> i - LevelsAt & 1) != 0
                ? (byte)SilentLevel : voice.Instrument[i]);
        Write(number, ConnectionRegister, voice.Instrument[ConnectionAt]);
        Write(number, PanRegister, voice.Instrument[PanAt]);
    }

    internal void SetVolume(int number, int volume)
    {
        voices[number].Volume = volume;
        WriteLevels(number);
    }

    /// <summary>Begins a note, unless the voice still has one or cannot reach it.</summary>
    internal void KeyOn(int number, int note, int velocity)
    {
        // Even the softest note has three quarters of the loudness.
        const int softest = 0x60, velocityShift = 2, blockShift = 3;
        var voice = voices[number];
        if (voice.IsKeyed || note is < LowestNote or > Ultima5TownsAudio.HighestNote)
            return;
        voice.IsKeyed = true;
        var (block, step) = note == LowestNote ? (0, -1) : Math.DivRem(note - LowestNote - 1, Ultima5TownsAudio.NotesPerOctave);
        var pitch = step < 0 ? LowestPitch : audio.NotePitches[step];
        Write(number, HighPitchRegister, (byte)(block << blockShift | pitch >> 8));
        Write(number, LowPitchRegister, (byte)pitch);
        voice.Velocity = softest + (velocity >> velocityShift);
        WriteLevels(number);
        // The last note is cut off, so that the attack does not begin from it.
        HurryRelease(number);
        WriteKey(number, 0);
        for (var i = 0; i < Operators; i++)
            Write(number, ReleaseRegister + i * NextOperator, voice.Instrument[ReleasesAt + i]);
        WriteKey(number, AllOperators);
    }

    internal void KeyOff(int number)
    {
        voices[number].IsKeyed = false;
        WriteKey(number, 0);
    }

    /// <summary>Ends a note without letting it fade.</summary>
    internal void Cut(int number)
    {
        voices[number].IsKeyed = false;
        HurryRelease(number);
        WriteKey(number, 0);
    }

    private void HurryRelease(int number)
    {
        for (var i = 0; i < Operators; i++)
            Write(number, ReleaseRegister + i * NextOperator, (byte)(voices[number].Instrument[ReleasesAt + i] | FastestRelease));
    }

    /// <summary>The instrument's level, the velocity and the volume multiplied, for the operators that are heard.</summary>
    private void WriteLevels(int number)
    {
        const int shift = 7;
        var voice = voices[number];
        var audible = Heard(voice);
        for (var i = 0; i < Operators; i++)
            if ((audible >> i & 1) != 0)
            {
                var level = ((SilentLevel ^ voice.Instrument[LevelsAt + i]) * voice.Velocity >> shift) + 1;
                level = (level * voice.Volume >> shift) + 1;
                Write(number, LevelRegister + i * NextOperator, (byte)(level ^ SilentLevel));
            }
    }

    private static int Heard(Voice voice) => heard[voice.Instrument[ConnectionAt] & 7];

    private void Write(int number, int register, byte value) => write(number / OpnChannels.Count, register + number % OpnChannels.Count, value);

    /// <summary>The second three voices have the numbers from 4 in the register of the keys.</summary>
    private void WriteKey(int number, int operators) => write(0, KeyRegister, (byte)(operators | number + number / OpnChannels.Count));
}
