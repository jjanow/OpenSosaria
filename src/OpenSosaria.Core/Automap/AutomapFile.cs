using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace OpenSosaria.Core;

/// <summary>
/// The file with the maps of a folder's saved games: a line of text with the version, a checksum, and the packed records. See docs/automap.md.
/// </summary>
internal static class AutomapFile
{
    private const int LargestSide = 1024, LargestCount = 4096;
    private static ReadOnlySpan<byte> Heading => "OpenSosaria automap 1\n"u8;

    internal static byte[] Write(string game, Dictionary<string, AutomapRecord> records)
    {
        using var packed = new MemoryStream();
        using (var writer = new BinaryWriter(new DeflateStream(packed, CompressionLevel.Fastest)))
        {
            writer.Write(game);
            writer.Write(records.Count);
            foreach (var (slot, record) in records)
            {
                writer.Write(slot);
                writer.Write(record.Turns);
                writer.Write(record.Owners.Length);
                foreach (var owner in record.Owners)
                    writer.Write(owner);
                writer.Write(record.Sheets.Count);
                foreach (var (id, sheet) in record.Sheets)
                {
                    writer.Write(id);
                    writer.Write(sheet.Width);
                    writer.Write(sheet.Height);
                    foreach (var cell in sheet.Cells)
                        writer.Write(cell);
                }
            }
        }
        var body = packed.ToArray();
        return [.. Heading, .. SHA256.HashData(body), .. body];
    }

    /// <summary>The records by slot. A file that is missing, damaged or of another game or version has none.</summary>
    internal static Dictionary<string, AutomapRecord> Read(string game, byte[]? file)
    {
        var body = Heading.Length + SHA256.HashSizeInBytes;
        if (file is null || file.Length < body || !file.AsSpan().StartsWith(Heading) ||
            !SHA256.HashData(file.AsSpan(body)).AsSpan().SequenceEqual(file.AsSpan(Heading.Length, SHA256.HashSizeInBytes)))
            return [];
        try
        {
            using var reader = new BinaryReader(new DeflateStream(new MemoryStream(file, body, file.Length - body), CompressionMode.Decompress), Encoding.UTF8);
            if (reader.ReadString() != game)
                return [];
            var records = new Dictionary<string, AutomapRecord>(StringComparer.Ordinal);
            for (var left = Count(); left > 0; left--)
            {
                var (slot, turns, owners) = (reader.ReadString(), reader.ReadInt64(), new string[Count()]);
                for (var i = 0; i < owners.Length; i++)
                    owners[i] = reader.ReadString();
                var sheets = new Dictionary<string, AutomapSheet>(StringComparer.Ordinal);
                for (var places = Count(); places > 0; places--)
                {
                    var (id, width, height) = (reader.ReadString(), Side(), Side());
                    var cells = new ushort[width * height];
                    for (var i = 0; i < cells.Length; i++)
                        cells[i] = reader.ReadUInt16();
                    sheets.Add(id, new(width, height, cells));
                }
                records.Add(slot, new(owners, turns, sheets));
            }
            return records;

            int Count() => reader.ReadInt32() is >= 0 and <= LargestCount and var count ? count : throw new InvalidDataException();
            int Side() => reader.ReadInt32() is > 0 and <= LargestSide and var side ? side : throw new InvalidDataException();
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or ArgumentException or FormatException)
        {
            return [];
        }
    }
}
