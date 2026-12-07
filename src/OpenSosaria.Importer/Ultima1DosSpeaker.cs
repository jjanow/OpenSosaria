using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Importer;

internal static class Ultima1DosSpeaker
{
    private const int AllocationIntervals = 0x3f85;
    private const int AllocationDelay = 0x3f8c;
    private const int RejectionIntervals = 0xae6b;
    private const int RejectionDelay = 0xae72;
    private const int TrapIntervals = 0xae83;
    private const int TrapDelay = 0xae8d;
    private static readonly SweepLayout Donation = new(0xae9e, 0xaeb3, 0xaeb6);
    private static readonly SweepLayout Kill = new(0x3d76, 0x3d8b, 0x3d8e);

    internal static Ultima1DosAudio Decode(ReadOnlySpan<byte> generator, ReadOnlySpan<byte> surface,
        ReadOnlySpan<byte> chamber) => new Ultima1DosAudio(
            Constant(Word(generator, AllocationIntervals), Word(generator, AllocationDelay), intervalOverhead: 23),
            Constant(Word(surface, RejectionIntervals), Word(surface, RejectionDelay), intervalOverhead: 23),
            Constant(Word(surface, TrapIntervals), Word(surface, TrapDelay), intervalOverhead: 33),
            Donation.Read(surface), Kill.Read(chamber)).Validate();

    private static ushort Word(ReadOnlySpan<byte> image, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(image[offset..]);

    private static int[] Constant(int intervals, int delay, int intervalOverhead)
    {
        if (delay == 0 || intervals is < 2 or > 512)
            throw new InvalidDataException("Invalid DOS speaker delay count.");
        const int ClocksPerWordDelay = 18;
        return Enumerable.Repeat(delay * ClocksPerWordDelay + intervalOverhead, intervals).ToArray();
    }

    private sealed record SweepLayout(int OutputCount, int InitialDelay, int Increment)
    {
        internal int[] Read(ReadOnlySpan<byte> image)
        {
            const int ClocksPerByteDelay = 19;
            const int IntervalOverhead = 27;
            if (image[OutputCount] < 3)
                throw new InvalidDataException("Invalid DOS speaker sweep count.");
            var delay = image[InitialDelay];
            var step = image[Increment];
            var periods = new int[image[OutputCount] - 1];
            for (var index = 0; index < periods.Length; index++)
            {
                delay = unchecked((byte)(delay + step));
                var count = delay == 0 ? 256 : delay;
                periods[index] = count * ClocksPerByteDelay + IntervalOverhead;
            }
            return periods;
        }
    }
}
