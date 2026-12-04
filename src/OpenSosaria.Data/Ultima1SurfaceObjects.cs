using System.Buffers.Binary;

namespace OpenSosaria.Data;

/// <summary>Retains the complete slot bytes when the surface changes an object or compacts the table.</summary>
internal sealed class Ultima1SurfaceObjects
{
    internal const int Capacity = 40;
    private const int SlotLength = 16;
    private readonly byte[] entries;

    internal Ultima1SurfaceObjects(ReadOnlySpan<byte> entries, int count)
    {
        if (count < 1 || count > Capacity)
            throw new InvalidDataException("The surface object list extends beyond the DOS roster record.");

        this.entries = entries.ToArray();
        Count = count;
    }

    internal int Count { get; private set; }

    internal Ultima1DosSurfaceObject this[int index]
    {
        get
        {
            var slot = Slot(index);
            return new(ReadWord(slot), ReadWord(slot[2..]), ReadWord(slot[4..]),
                ReadWord(slot[6..]), ReadWord(slot[8..]));
        }
        set
        {
            var slot = Slot(index);
            BinaryPrimitives.WriteUInt16LittleEndian(slot, value.Frame);
            BinaryPrimitives.WriteUInt16LittleEndian(slot[2..], value.GroundFrame);
            BinaryPrimitives.WriteUInt16LittleEndian(slot[4..], value.X);
            BinaryPrimitives.WriteUInt16LittleEndian(slot[6..], value.Y);
            BinaryPrimitives.WriteUInt16LittleEndian(slot[8..], value.HitPoints);
        }
    }

    internal int Find((int X, int Y) position, int start)
    {
        for (var i = start; i < Count; i++)
        {
            var entry = this[i];
            if ((entry.X, entry.Y) == position)
                return i;
        }
        return -1;
    }

    internal void Append(Ultima1DosSurfaceObject entry)
    {
        if (Count < Capacity)
            this[Count++] = entry;
    }

    internal void RemoveAt(int index)
    {
        var bytesToShift = (--Count - index) * SlotLength;
        entries.AsSpan((index + 1) * SlotLength, bytesToShift).CopyTo(entries.AsSpan(index * SlotLength));
    }

    internal void WriteTo(Span<byte> destination) => entries.CopyTo(destination);

    private Span<byte> Slot(int index) => entries.AsSpan(index * SlotLength, SlotLength);
    private static ushort ReadWord(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt16LittleEndian(bytes);
}
