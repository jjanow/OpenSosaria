using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Importer;

/// <summary>Converts the counts of the DOS sound library into nominal 8086 clock intervals.</summary>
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

    // Nominal 8086 clocks (Intel table) for the loop bodies around each delay.
    private const int WordDelayClocks = 18;
    private const int ByteDelayClocks = 19;
    private const int LastBranchSaving = 12;
    private const int PopClocks = 8;

    internal static Ultima1DosAudio Decode(ReadOnlySpan<byte> generator, ReadOnlySpan<byte> surface,
        ReadOnlySpan<byte> space, ReadOnlySpan<byte> chamber)
    {
        var audio = Library(surface[SurfaceLibrary..]);
        foreach (var copy in new[] { Library(generator[GeneratorLibrary..]), Library(space[SpaceLibrary..]),
                     Library(chamber[ChamberLibrary..]) })
        {
            if (!copy.SameTiming(audio))
                throw new InvalidDataException("The DOS programs carry different speaker routines.");
        }
        return audio;
    }

    internal static Ultima1DosAudio Library(ReadOnlySpan<byte> library)
    {
        if (library.Length < LibraryLength)
            throw new InvalidDataException("The DOS speaker library is truncated.");
        var shortStart = library[PulseShortStart];
        var shortEnd = library[PulseShortEnd];
        return new Ultima1DosAudio(
        [
            ConstantTone(Word(library, BumpOutputs), passes: null, Word(library, BumpDelay)),
            ConstantTone(Word(library, RefusalOutputs), Word(library, RefusalPasses), Word(library, RefusalDelay)),
            RisingSweep(library[HitOutputs], library[SweepStart], library[SweepStep]),
            RisingSweep(library[AttackedOutputs], library[SweepStart], library[SweepStep]),
            RisingSweep(library[StepOutputs], library[SweepStart], library[SweepStep]),
            PulsePairs(library[MagicLongDelay], library[MagicPairs], shortStart, shortEnd),
            FallingDelay(library[FizzleStart]),
            PulsePairs(library[SwingLongDelay], library[SwingPairs], shortStart, shortEnd),
            FallingPitch(library[GunfireStart]),
            RisingSweep(library[FrameOutputs], 0, library[FrameStep])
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
    private static int[] RisingSweep(byte outputs, byte start, byte step)
    {
        if (outputs < 2)
            throw new InvalidDataException("Invalid DOS speaker sweep count.");
        const int Overhead = 27;
        const int Restore = 29;
        var periods = new int[outputs];
        var value = (byte)(start + step);
        for (var index = 0; index < outputs - 1; index++)
        {
            value = unchecked((byte)(value + step));
            periods[index] = Count(value) * ByteDelayClocks + Overhead;
        }
        periods[^1] = Restore;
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
    private static int[] FallingPitch(byte start)
    {
        if (start < 2)
            throw new InvalidDataException("Invalid DOS speaker sweep count.");
        const int Overhead = 23;
        var periods = new int[start];
        for (var value = start; value >= 1; value--)
            periods[start - value] = (256 - value) * ByteDelayClocks + Overhead;
        periods[^1] -= LastBranchSaving - PopClocks;
        return periods;
    }

    /// <summary>Pairs of a long and a short delay. The long one shrinks and the short one grows each step.</summary>
    private static int[] PulsePairs(byte longStart, byte pairs, byte shortStart, byte shortEnd)
    {
        var steps = unchecked((byte)(shortEnd - shortStart));
        if (pairs == 0 || steps == 0 || steps * pairs * 2 > 4096)
            throw new InvalidDataException("Invalid DOS speaker pulse count.");
        const int ShortOverhead = 4;
        const int LongOverhead = 23;
        const int StepOverhead = 39;
        const int Restore = 43;
        var periods = new List<int>(steps * pairs * 2);
        var longDelay = longStart;
        var shortDelay = shortStart;
        for (var step = 0; step < steps; step++)
        {
            for (var pair = 0; pair < pairs; pair++)
            {
                periods.Add(Count(shortDelay) * ByteDelayClocks + ShortOverhead);
                var last = pair == pairs - 1;
                if (last && step == steps - 1)
                    periods.Add(Restore);
                else if (last)
                    periods.Add(Count(unchecked((byte)(longDelay - 1))) * ByteDelayClocks + StepOverhead);
                else
                    periods.Add(Count(longDelay) * ByteDelayClocks + LongOverhead);
            }
            longDelay = unchecked((byte)(longDelay - 1));
            shortDelay = unchecked((byte)(shortDelay + 1));
        }
        return periods.ToArray();
    }
}
