using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Importer;

/// <summary>Clock costs of the sound library's byte delay loops and write paths on one machine.</summary>
/// <remarks>A byte delay (<c>dec r8</c> / <c>jnz</c>) costs <see cref="ByteCount"/> clocks per count. Each overhead is
/// the rest of one write-to-write interval for that routine shape. Word delays run at the 8086 table's pace on
/// both machines. See docs/re/ultima1/dos-speaker.md#timing.</remarks>
internal sealed record Ultima1DosSpeakerTiming(double ByteCount, int SweepOverhead, int SweepRestore,
    int PulseShortOverhead, int PulseLongOverhead, int PulseStepOverhead, int PulseRestore, int PitchOverhead)
{
    /// <summary>The 4.77 MHz IBM PC/XT (8088), measured in 86Box from captures of cues 2, 3, 4 and 7.</summary>
    /// <remarks>[~] The restores keep the 8086 values, being too short to measure. [~] The falling pitch (cue 8) was
    /// not captured; its write path runs the same instructions as the pulse-pair long path, whose overhead it reuses.
    /// </remarks>
    internal static readonly Ultima1DosSpeakerTiming IbmXt = new(ByteCount: 25.5, SweepOverhead: 63,
        SweepRestore: 29, PulseShortOverhead: 21, PulseLongOverhead: 44, PulseStepOverhead: 88, PulseRestore: 43,
        PitchOverhead: 44);

    /// <summary>The Intel 8086 instruction table without wait states, used by importers 1.4.0 to 1.6.0.</summary>
    internal static readonly Ultima1DosSpeakerTiming Intel8086 = new(ByteCount: 19, SweepOverhead: 27,
        SweepRestore: 29, PulseShortOverhead: 4, PulseLongOverhead: 23, PulseStepOverhead: 39, PulseRestore: 43,
        PitchOverhead: 23);

    /// <summary>A byte delay of the given count plus an overhead, rounded half away from zero.</summary>
    internal int ByteDelay(int count, int overhead) =>
        (int)Math.Round(count * ByteCount + overhead, MidpointRounding.AwayFromZero);
}

/// <summary>Converts the counts of the DOS sound library into reference PC clock intervals.</summary>
/// <remarks>Each program links the same library. The intervals run from one port write to the next,
/// ending with the write that restores the port. See docs/re/ultima1/dos-speaker.md.</remarks>
internal static class Ultima1DosSpeaker
{
    // The library start, its first port read, in each program's load image.
    internal const int GeneratorLibrary = 0x3f7f;
    internal const int SurfaceLibrary = 0xae65;
    internal const int SpaceLibrary = 0x5d43;
    internal const int ChamberLibrary = 0x3d3d;
    internal const int LibraryLength = 0xf2;

    // Parameter offsets relative to the library start.
    private const int BumpOutputs = 0x06;
    private const int BumpDelay = 0x0d;
    private const int RefusalOutputs = 0x1e;
    private const int RefusalPasses = 0x25;
    private const int RefusalDelay = 0x28;
    private const int HitOutputs = 0x39;
    private const int AttackedOutputs = 0x40;
    private const int StepOutputs = 0x47;
    private const int SweepStart = 0x4e;
    private const int SweepStep = 0x51;
    private const int MagicLongDelay = 0x65;
    private const int MagicPairs = 0x67;
    private const int FizzleStart = 0x71;
    private const int SwingLongDelay = 0x86;
    private const int SwingPairs = 0x88;
    private const int PulseShortStart = 0x91;
    private const int PulseShortEnd = 0xb2;
    private const int GunfireStart = 0xbf;
    private const int FrameOutputs = 0xd5;
    private const int FrameStep = 0xdf;

    // Word delays (dec r16 / jnz) and their write paths: the 8086 table, which the XT capture of cue 6 matches.
    private const int WordDelayClocks = 18;
    private const int LastBranchSaving = 12;
    private const int PopClocks = 8;

    internal static Ultima1DosAudio Decode(ReadOnlySpan<byte> generator, ReadOnlySpan<byte> surface,
        ReadOnlySpan<byte> space, ReadOnlySpan<byte> chamber, Ultima1DosSpeakerTiming timing)
    {
        var audio = Library(surface[SurfaceLibrary..], timing);
        foreach (var copy in new[] { Library(generator[GeneratorLibrary..], timing),
                     Library(space[SpaceLibrary..], timing), Library(chamber[ChamberLibrary..], timing) })
        {
            if (!copy.SameTiming(audio))
                throw new InvalidDataException("The DOS programs carry different speaker routines.");
        }
        return audio;
    }

    internal static Ultima1DosAudio Library(ReadOnlySpan<byte> library, Ultima1DosSpeakerTiming timing)
    {
        if (library.Length < LibraryLength)
            throw new InvalidDataException("The DOS speaker library is truncated.");
        var shortStart = library[PulseShortStart];
        var shortEnd = library[PulseShortEnd];
        return new Ultima1DosAudio(
        [
            ConstantTone(Word(library, BumpOutputs), passes: null, Word(library, BumpDelay)),
            ConstantTone(Word(library, RefusalOutputs), Word(library, RefusalPasses), Word(library, RefusalDelay)),
            RisingSweep(library[HitOutputs], library[SweepStart], library[SweepStep], timing),
            RisingSweep(library[AttackedOutputs], library[SweepStart], library[SweepStep], timing),
            RisingSweep(library[StepOutputs], library[SweepStart], library[SweepStep], timing),
            PulsePairs(library[MagicLongDelay], library[MagicPairs], shortStart, shortEnd, timing),
            FallingDelay(library[FizzleStart]),
            PulsePairs(library[SwingLongDelay], library[SwingPairs], shortStart, shortEnd, timing),
            FallingPitch(library[GunfireStart], timing),
            RisingSweep(library[FrameOutputs], 0, library[FrameStep], timing)
        ]).Validate();
    }

    private static ushort Word(ReadOnlySpan<byte> image, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(image[offset..]);

    private static int Count(byte value) => value == 0 ? 256 : value;

    /// <summary>A fixed word delay between writes, optionally repeated for several outer passes.</summary>
    private static int[] ConstantTone(int outputs, int? passes, int delay)
    {
        if (delay == 0 || passes == 0 || outputs is < 2 or > 512)
            throw new InvalidDataException("Invalid DOS speaker delay count.");
        const int Overhead = 23;
        const int PassOverhead = 10;
        var body = passes is int outer
            ? outer * (delay * WordDelayClocks + PassOverhead)
            : delay * WordDelayClocks;
        var periods = Enumerable.Repeat(body + Overhead, outputs).ToArray();
        periods[^1] = body + LastInterval;
        return periods;
    }

    // The loop branch back is not taken after the last write; the saved value is popped instead.
    private const int LastInterval = 19;

    /// <summary>The sweep value grows by the step before each write's byte delay.</summary>
    private static int[] RisingSweep(byte outputs, byte start, byte step, Ultima1DosSpeakerTiming timing)
    {
        if (outputs < 2)
            throw new InvalidDataException("Invalid DOS speaker sweep count.");
        var periods = new int[outputs];
        var value = (byte)(start + step);
        for (var index = 0; index < outputs - 1; index++)
        {
            value = unchecked((byte)(value + step));
            periods[index] = timing.ByteDelay(Count(value), timing.SweepOverhead);
        }
        periods[^1] = timing.SweepRestore;
        return periods;
    }

    /// <summary>A word delay that shortens by one count after each write.</summary>
    private static int[] FallingDelay(byte start)
    {
        if (start < 2)
            throw new InvalidDataException("Invalid DOS speaker sweep count.");
        const int Overhead = 23;
        const int Restore = 29;
        var periods = new int[start];
        for (var index = 0; index < start - 1; index++)
            periods[index] = (start - 1 - index) * WordDelayClocks + Overhead;
        periods[^1] = Restore;
        return periods;
    }

    /// <summary>After each write the program counts from the value up to 256, then lowers the value.</summary>
    private static int[] FallingPitch(byte start, Ultima1DosSpeakerTiming timing)
    {
        if (start < 2)
            throw new InvalidDataException("Invalid DOS speaker sweep count.");
        var periods = new int[start];
        for (var value = start; value >= 1; value--)
            periods[start - value] = timing.ByteDelay(256 - value, timing.PitchOverhead);
        periods[^1] -= LastBranchSaving - PopClocks;
        return periods;
    }

    /// <summary>Pairs of a long and a short delay. The long one shrinks and the short one grows each step.</summary>
    private static int[] PulsePairs(byte longStart, byte pairs, byte shortStart, byte shortEnd,
        Ultima1DosSpeakerTiming timing)
    {
        var steps = unchecked((byte)(shortEnd - shortStart));
        if (pairs == 0 || steps == 0 || steps * pairs * 2 > 4096)
            throw new InvalidDataException("Invalid DOS speaker pulse count.");
        var periods = new List<int>(steps * pairs * 2);
        var longDelay = longStart;
        var shortDelay = shortStart;
        for (var step = 0; step < steps; step++)
        {
            for (var pair = 0; pair < pairs; pair++)
            {
                periods.Add(timing.ByteDelay(Count(shortDelay), timing.PulseShortOverhead));
                var last = pair == pairs - 1;
                if (last && step == steps - 1)
                    periods.Add(timing.PulseRestore);
                else if (last)
                    periods.Add(timing.ByteDelay(Count(unchecked((byte)(longDelay - 1))), timing.PulseStepOverhead));
                else
                    periods.Add(timing.ByteDelay(Count(longDelay), timing.PulseLongOverhead));
            }
            longDelay = unchecked((byte)(longDelay - 1));
            shortDelay = unchecked((byte)(shortDelay + 1));
        }
        return periods.ToArray();
    }
}
