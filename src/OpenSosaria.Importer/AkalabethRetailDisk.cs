using System.Buffers.Binary;
using System.Security.Cryptography;

namespace OpenSosaria.Importer;

internal sealed class AkalabethRetailDisk
{
    private const int Tracks = 35;
    private const int SectorsPerTrack = 13;
    private const int SectorSize = 256;
    internal const int ImageLength = Tracks * SectorsPerTrack * SectorSize;
    private const string Fingerprint = "830e726a9180e75cea7ef65722308036505166876411f883c8fbd8d6a577e11c";

    private static readonly Dictionary<Sector, string> FileIds = new()
    {
        [new(19, 12)] = "bootstrap",
        [new(8, 12)] = "title-base",
        [new(21, 12)] = "welcome",
        [new(22, 12)] = "title-first",
        [new(23, 12)] = "launch",
        [new(24, 12)] = "title-second",
        [new(16, 12)] = "game",
        [new(19, 1)] = "title-blitter",
        [new(23, 9)] = "catalog-stub-1",
        [new(23, 7)] = "catalog-stub-2",
        [new(23, 5)] = "catalog-stub-3"
    };

    public byte[] Image { get; }
    public List<CatalogEntry> Catalog { get; } = [];
    public Dictionary<string, Payload> Files { get; } = new(StringComparer.Ordinal);

    private AkalabethRetailDisk(byte[] image)
    {
        Image = image;
        var catalogSector = Pointer(ReadSector(new(6, 0)), 1);
        var visited = new HashSet<Sector>();
        while (catalogSector.Track != 0)
        {
            if (!visited.Add(catalogSector))
                throw new InvalidDataException("The DOS catalog links form a cycle.");

            var sector = ReadSector(catalogSector);
            for (var slot = 0; slot < 7; slot++)
            {
                var entry = sector.Slice(11 + slot * 35, 35);
                var list = Pointer(entry, 0);
                if (list.Track is 0 or 255)
                    continue;
                if (!FileIds.TryGetValue(list, out var id))
                    throw new InvalidDataException($"Unexpected DOS file list {list.Track}/{list.Number}.");

                var name = entry.Slice(3, 30);
                Catalog.Add(new(catalogSector, slot, list, entry[2], Word(entry, 33),
                    DisplayName(name), Convert.ToHexStringLower(name), id));
                if (!Files.ContainsKey(id))
                    Files.Add(id, ReadPayload(list, entry[2] & 0x7f));
            }
            catalogSector = Pointer(sector, 1);
        }

        if (Catalog.Count != 13 || Files.Count != FileIds.Count)
            throw new InvalidDataException("Unexpected retail Akalabeth DOS catalog inventory.");
    }

    public static AkalabethRetailDisk Read(string path)
    {
        using var source = File.OpenRead(path);
        if (source.Length != ImageLength)
            throw new InvalidDataException($"Unsupported Akalabeth image. Expected a {ImageLength}-byte retail Apple II D13.");

        var image = new byte[ImageLength];
        source.ReadExactly(image);
        if (Sha256(image) != Fingerprint)
            throw new InvalidDataException("Unsupported Akalabeth release. The D13 does not match the 1980 Apple II retail disk.");

        return new(image);
    }

    internal static string Sha256(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    internal static ushort Word(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(bytes[offset..]);

    private Payload ReadPayload(Sector list, int type)
    {
        var index = ReadSector(list);
        if (Pointer(index, 1).Track != 0 || Word(index, 5) != 0)
            throw new InvalidDataException($"Unexpected DOS track/sector list layout at {list.Track}/{list.Number}.");

        var data = new List<Sector>();
        var gap = false;
        for (var offset = 12; offset < SectorSize; offset += 2)
        {
            var sector = Pointer(index, offset);
            if (sector.Track == 0)
            {
                gap = true;
                continue;
            }
            if (gap || sector == list || data.Contains(sector))
                throw new InvalidDataException($"Invalid DOS data sector sequence at {list.Track}/{list.Number}.");
            data.Add(sector);
        }
        if (data.Count == 0)
            throw new InvalidDataException($"Empty DOS sector list at {list.Track}/{list.Number}.");

        var allocation = new byte[data.Count * SectorSize];
        for (var i = 0; i < data.Count; i++)
            ReadSector(data[i]).CopyTo(allocation.AsSpan(i * SectorSize));

        var (start, length, loadAddress) = type switch
        {
            0 => (0, Array.IndexOf(allocation, (byte)0), (int?)null),
            2 => (2, (int)Word(allocation, 0), (int?)null),
            4 => (4, (int)Word(allocation, 2), Word(allocation, 0)),
            _ => throw new InvalidDataException($"Unsupported DOS file type {type}.")
        };
        if (length < 0 || length > allocation.Length - start)
            throw new InvalidDataException($"Invalid DOS file length at {list.Track}/{list.Number}.");

        var spans = new List<PayloadSpan>();
        for (var offset = start; offset < start + length;)
        {
            var insideSector = offset % SectorSize;
            var count = Math.Min(SectorSize - insideSector, start + length - offset);
            spans.Add(new(data[offset / SectorSize].Offset + insideSector, offset - start, count));
            offset += count;
        }

        return new(allocation.AsSpan(start, length).ToArray(), start, loadAddress, spans);
    }

    private ReadOnlySpan<byte> ReadSector(Sector sector) => Image.AsSpan(sector.Offset, SectorSize);

    private static Sector Pointer(ReadOnlySpan<byte> bytes, int offset) => new(bytes[offset], bytes[offset + 1]);

    private static string DisplayName(ReadOnlySpan<byte> bytes)
    {
        Span<char> name = stackalloc char[bytes.Length];
        for (var i = 0; i < bytes.Length; i++)
        {
            var code = bytes[i] & 0x7f;
            name[i] = code switch
            {
                < 32 => (char)(0x2400 + code),
                127 => '\u2421',
                _ => (char)code
            };
        }
        return new string(name.TrimEnd(' '));
    }

    internal readonly record struct Sector(int Track, int Number)
    {
        internal int Offset => Track is >= 0 and < Tracks && Number is >= 0 and < SectorsPerTrack
            ? (Track * SectorsPerTrack + Number) * SectorSize
            : throw new InvalidDataException($"DOS sector {Track}/{Number} is outside the image.");
    }

    internal sealed record CatalogEntry(Sector CatalogSector, int Slot, Sector FirstList, byte TypeAndLock,
        int SectorCount, string Name, string NameBytesHex, string Payload);
    internal sealed record Payload(byte[] Bytes, int HeaderLength, int? LoadAddress, List<PayloadSpan> Spans);
    internal sealed record PayloadSpan(int DiskOffset, int PayloadOffset, int Length);
}
