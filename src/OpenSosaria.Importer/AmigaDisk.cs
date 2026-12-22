using System.Buffers.Binary;
using System.Text;

namespace OpenSosaria.Importer;

/// <summary>
/// The files of an AmigaDOS floppy, from a sector image (ADF) or a preserved flux image (IPF, as the Software
/// Preservation Society publishes them). Only the original file system is read. See
/// docs/re/ultima3/amiga-formats.md.
/// </summary>
internal sealed class AmigaDisk
{
    internal const int SectorBytes = 512, SectorsPerTrack = 11, TrackCount = 160;
    internal const int ImageBytes = SectorBytes * SectorsPerTrack * TrackCount;
    private const int RootSector = 880, HashTable = 24, HashEntries = 72;
    private const int NameOffset = 432, SizeOffset = 324, HashChain = 496, KindOffset = 508, FirstData = 16;
    private const int DataLength = 12, NextData = 16, DataHeader = 24;
    private const int FolderKind = 2, FileKind = -3, LongestName = 30;
    private readonly byte[] sectors;

    private AmigaDisk(byte[] sectors) => this.sectors = sectors;

    internal static AmigaDisk Open(byte[] image)
    {
        if (image.AsSpan().StartsWith("CAPS"u8))
            image = AmigaIpf.ReadSectors(image);
        if (image.Length != ImageBytes)
            throw new InvalidDataException("Expected an Amiga floppy image: an IPF file, or an ADF file of 901,120 bytes.");
        if (!image.AsSpan().StartsWith("DOS\0"u8))
            throw new InvalidDataException("The image is not an AmigaDOS disk with the original file system.");
        return new(image);
    }

    /// <summary>Finds a file by its name in the root or in a folder of it. AmigaDOS ignores case.</summary>
    internal byte[] ReadFile(string path)
    {
        var sector = RootSector;
        foreach (var name in path.Split('/'))
            sector = Find(sector, name) ?? throw new InvalidDataException($"The Amiga disk has no file '{path}'.");
        var header = Sector(sector);
        if (Long(header, KindOffset) != FileKind)
            throw new InvalidDataException($"'{path}' on the Amiga disk is not a file.");
        var length = Long(header, SizeOffset);
        if (length is < 0 or > ImageBytes)
            throw new InvalidDataException($"'{path}' on the Amiga disk has an invalid length.");
        var file = new byte[length];
        var at = 0;
        for (var next = Long(header, FirstData); at < length; )
        {
            var data = Sector(next);
            var count = Long(data, DataLength);
            if (count <= 0 || count > SectorBytes - DataHeader || count > length - at)
                throw new InvalidDataException($"'{path}' on the Amiga disk is damaged.");
            data.Slice(DataHeader, count).CopyTo(file.AsSpan(at));
            at += count;
            next = Long(data, NextData);
        }
        return file;
    }

    private int? Find(int folder, string name)
    {
        var header = Sector(folder);
        if (folder != RootSector && Long(header, KindOffset) != FolderKind)
            return null;
        for (var entry = 0; entry < HashEntries; entry++)
        {
            var visited = 0;
            for (var next = Long(header, HashTable + entry * 4); next != 0; next = Long(Sector(next), HashChain))
            {
                var found = Sector(next);
                var length = Math.Min(found[NameOffset], (byte)LongestName);
                if (Encoding.Latin1.GetString(found.Slice(NameOffset + 1, length)).Equals(name, StringComparison.OrdinalIgnoreCase))
                    return next;
                if (++visited > sectors.Length / SectorBytes)
                    throw new InvalidDataException("The Amiga disk's directory is damaged.");
            }
        }
        return null;
    }

    private ReadOnlySpan<byte> Sector(int number) => number > 0 && number < sectors.Length / SectorBytes
        ? sectors.AsSpan(number * SectorBytes, SectorBytes)
        : throw new InvalidDataException("The Amiga disk's directory points outside the disk.");

    private static int Long(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadInt32BigEndian(bytes[offset..]);
}

/// <summary>
/// Reads the standard AmigaDOS sectors of an IPF image. A track in another form, such as a copy protection's, is left
/// as zeros.
/// </summary>
internal static class AmigaIpf
{
    private const int RecordHeader = 12, DescriptorBytes = 32, DescriptorStream = 28;
    private const int SyncElement = 1, DataElement = 2, FuzzyElement = 5;
    /// <summary>The coded sector after its sync: info, label, both checksums and the data, odd bits before even.</summary>
    private const int CodedBytes = 540, InfoOffset = 0, DataSumOffset = 24, DataOffset = 28, HalfData = AmigaDisk.SectorBytes / 2;

    internal static byte[] ReadSectors(ReadOnlySpan<byte> image)
    {
        var tracks = new List<(int Track, int Blocks, int Key)>();
        var streams = new Dictionary<int, byte[]>();
        for (var at = 0; at < image.Length; )
        {
            var length = Long(image, at + 4);
            if (length < RecordHeader || length > image.Length - at)
                throw Damaged();
            var body = image.Slice(at + RecordHeader, length - RecordHeader);
            var kind = image.Slice(at, 4);
            at += length;
            if (kind.SequenceEqual("IMGE"u8))
                tracks.Add((Long(body, 0) * 2 + Long(body, 4), Long(body, 40), Long(body, 52)));
            else if (kind.SequenceEqual("DATA"u8))
            {
                var size = Long(body, 0);
                if (size < 0 || size > image.Length - at)
                    throw Damaged();
                streams[Long(body, 12)] = image.Slice(at, size).ToArray();
                at += size;
            }
        }
        var sectors = new byte[AmigaDisk.ImageBytes];
        foreach (var (track, blocks, key) in tracks)
            if (blocks == AmigaDisk.SectorsPerTrack && track is >= 0 and < AmigaDisk.TrackCount &&
                streams.TryGetValue(key, out var stream))
                for (var block = 0; block < blocks; block++)
                    ReadSector(stream, block, track, sectors);
        return sectors;
    }

    private static void ReadSector(ReadOnlySpan<byte> stream, int block, int track, Span<byte> sectors)
    {
        var coded = new List<byte>();
        for (var at = Long(stream, block * DescriptorBytes + DescriptorStream); ; )
        {
            // The low five bits tell the kind of element, the high three how many bytes its length has.
            var head = Byte(stream, at++);
            if (head == 0)
                break;
            var count = 0;
            for (var digits = head >> 5; digits > 0; digits--)
                count = count << 8 | Byte(stream, at++);
            var kind = head & 31;
            if (kind == FuzzyElement)
                continue;
            if (count < 0 || count > stream.Length - at)
                throw Damaged();
            if (kind == DataElement)
                coded.AddRange(stream.Slice(at, count));
            else if (kind < SyncElement)
                throw Damaged();
            at += count;
        }
        if (coded.Count < CodedBytes)
            throw Damaged();
        var sector = coded.ToArray().AsSpan(coded.Count - CodedBytes);
        Span<byte> info = stackalloc byte[4], sum = stackalloc byte[4];
        Merge(sector[InfoOffset..], info);
        Merge(sector[DataSumOffset..], sum);
        var data = new byte[AmigaDisk.SectorBytes];
        Merge(sector[DataOffset..], data);
        // The checksum covers the coded halves, which hold every second bit of the data.
        var check = 0;
        for (var at = 0; at < data.Length; at += 4)
            check ^= Long(data, at);
        const int evenBits = 0x55555555;
        if (info[0] != 0xFF || info[1] != track || info[2] >= AmigaDisk.SectorsPerTrack ||
            ((check ^ check >> 1) & evenBits) != (Long(sum, 0) & evenBits))
            throw new InvalidDataException($"A sector of track {track} of the IPF image cannot be read.");
        data.CopyTo(sectors[((track * AmigaDisk.SectorsPerTrack + info[2]) * AmigaDisk.SectorBytes)..]);
    }

    /// <summary>Puts the odd bits of the first half and the even bits of the second together.</summary>
    private static void Merge(ReadOnlySpan<byte> coded, Span<byte> data)
    {
        var half = data.Length / 2;
        for (var index = 0; index < half; index++)
        {
            var value = 0;
            for (var bit = 0; bit < 8; bit++)
                value |= (coded[index] >> bit & 1) << 2 * bit + 1 | (coded[half + index] >> bit & 1) << 2 * bit;
            BinaryPrimitives.WriteUInt16BigEndian(data[(index * 2)..], (ushort)value);
        }
    }

    private static int Byte(ReadOnlySpan<byte> bytes, int at) => (uint)at < bytes.Length ? bytes[at] : throw Damaged();
    private static int Long(ReadOnlySpan<byte> bytes, int at) => at >= 0 && at <= bytes.Length - 4
        ? BinaryPrimitives.ReadInt32BigEndian(bytes[at..]) : throw Damaged();
    private static InvalidDataException Damaged() => new("The IPF image is damaged.");
}

/// <summary>
/// The memory image of an Amiga program file, with its hunks one after another from <see cref="Base"/>, each at a
/// multiple of 256 bytes. The specifications give addresses in this form.
/// </summary>
internal sealed class AmigaProgram
{
    internal const int Base = 0x10000;
    private const int HeaderHunk = 0x3F3, CodeHunk = 0x3E9, DataHunk = 0x3EA, BlankHunk = 0x3EB, RelocationHunk = 0x3EC,
        SymbolHunk = 0x3F0, EndHunk = 0x3F2, SizeBits = 0x3FFFFFFF;
    private readonly byte[] memory;

    internal AmigaProgram(byte[] file)
    {
        var at = 0;
        if (Next() != HeaderHunk || Next() != 0)
            throw new InvalidDataException("The file is not an Amiga program.");
        Next();
        var first = Next();
        var starts = new int[Next() - first + 1];
        var end = 0;
        for (var index = 0; index < starts.Length; index++)
        {
            starts[index] = end;
            end += (Next() & SizeBits) * 4 + 0xFF & ~0xFF;
        }
        memory = new byte[end];
        for (var hunk = 0; at < file.Length; )
            switch (Next() & SizeBits)
            {
                case CodeHunk or DataHunk:
                    var size = Next() * 4;
                    file.AsSpan(at, size).CopyTo(memory.AsSpan(starts[hunk]));
                    at += size;
                    break;
                case BlankHunk:
                    Next();
                    break;
                case RelocationHunk:
                    for (var count = Next(); count != 0; count = Next())
                        for (var target = starts[Next()] + Base; count > 0; count--)
                        {
                            var place = memory.AsSpan(starts[hunk] + Next(), 4);
                            BinaryPrimitives.WriteInt32BigEndian(place, BinaryPrimitives.ReadInt32BigEndian(place) + target);
                        }
                    break;
                case SymbolHunk:
                    for (var count = Next(); count != 0; count = Next())
                        at += count * 4 + 4;
                    break;
                case EndHunk:
                    hunk++;
                    break;
                default:
                    throw new InvalidDataException("The Amiga program has an unknown part.");
            }

        int Next()
        {
            at += 4;
            return BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at - 4));
        }
    }

    internal ReadOnlySpan<byte> At(int address, int length) => memory.AsSpan(address - Base, length);
    internal int Word(int address) => BinaryPrimitives.ReadUInt16BigEndian(At(address, 2));
    internal int[] Words(int address, int count) => [.. Enumerable.Range(0, count).Select(index => Word(address + index * 2))];
    internal int Pointer(int address) => BinaryPrimitives.ReadInt32BigEndian(At(address, 4));

    /// <summary>A string ended by a zero.</summary>
    internal string Text(int address)
    {
        var rest = memory.AsSpan(address - Base);
        return Encoding.Latin1.GetString(rest[..rest.IndexOf((byte)0)]);
    }
}
