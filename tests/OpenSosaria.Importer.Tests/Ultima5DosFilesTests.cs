using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Importer.Tests;

/// <summary>The readers of the DOS edition's files, on invented data.</summary>
public sealed class Ultima5DosFilesTests
{
    [Fact]
    public void ResourcesHaveKeysOfTheirOwn()
    {
        Ultima5DosFile[] files = [.. Ultima5DosFiles.All, .. Ultima5DosFiles.Cga];
        Assert.Equal(files.Length, files.Select(file => file.ResourcePath).Distinct().Count());
        Assert.All(files, file => Assert.StartsWith(file.IsArt ? $"packs/{file.Pack}/" : "data/", file.ResourcePath, StringComparison.Ordinal));
    }

    [Fact]
    public void TextsAndTablesHaveNamesOfTheirOwn()
    {
        Assert.Equal(Ultima5DosData.Texts.Length, Ultima5DosData.Texts.Select(entry => entry.Name).Distinct().Count());
        Assert.Equal(Ultima5DosData.Tables.Length, Ultima5DosData.Tables.Select(entry => entry.Name).Distinct().Count());
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(5000, 1)]
    [InlineData(5000, 7)]
    [InlineData(40000, 200)]
    public void PackedFilesExpand(int length, int colours)
    {
        var random = new Random(length);
        var content = Enumerable.Range(0, length).Select(_ => (byte)random.Next(colours)).ToArray();
        Assert.Equal(content, Ultima5DosPictures.Unpack(Pack(content)));
    }

    [Fact]
    public void DamagedPackedFilesAreRefused()
    {
        var packed = Pack([1, 2, 3, 1, 2, 3, 1, 2, 3]);
        packed[0]++;
        Assert.Throws<InvalidDataException>(() => Ultima5DosPictures.Unpack(packed));
    }

    [Fact]
    public void PicturesHaveMasks()
    {
        // Two pictures of 8 by 1: one with a mask, one left out.
        byte[] file = [2, 0, 10, 0, 18, 0, 0, 0, 0, 0, 8, 0, 1, 0, 0x12, 0x34, 0x56, 0x78, 8, 0, 1, 0, 0b10000001];
        var pictures = Ultima5DosPictures.Read(file, isCga: false);
        Assert.Null(pictures[1]);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], pictures[0]!.Pixels);
        Assert.Equal([1, 0, 0, 0, 0, 0, 0, 1], pictures[0]!.Mask!);
    }

    /// <summary>Codes of 9 to 12 bits, the lowest bits first, as the program expects them. The table starts again when it is full.</summary>
    private static byte[] Pack(byte[] content)
    {
        const int restart = 0x100, end = 0x101, firstFree = 0x102, limit = 0x1000;
        var (output, bits, count) = (new List<byte>(), 0, 0);
        var (known, free, width) = (new Dictionary<string, int>(), firstFree, 9);
        void Write(int code)
        {
            bits |= code << count;
            for (count += width; count >= 8; count -= 8, bits >>= 8)
                output.Add((byte)bits);
        }
        void Restart()
        {
            Write(restart);
            (free, width) = (firstFree, 9);
            known.Clear();
        }
        int Code(string text) => text.Length == 1 ? text[0] : known[text];
        Restart();
        var text = "";
        foreach (var value in content)
        {
            if (text.Length == 0 || known.ContainsKey(text + (char)value))
            {
                text += (char)value;
                continue;
            }
            Write(Code(text));
            known.Add(text + (char)value, free++);
            // The reader is one entry behind.
            if (free - 1 == 1 << width && width < 12)
                width++;
            if (free == limit - 1)
                Restart();
            text = ((char)value).ToString();
        }
        if (text.Length > 0)
        {
            Write(Code(text));
            if (++free - 1 == 1 << width && width < 12)
                width++;
        }
        Write(end);
        output.Add((byte)bits);
        output.Add(0);
        var file = new byte[4 + output.Count];
        BinaryPrimitives.WriteInt32LittleEndian(file, content.Length);
        output.CopyTo(file, 4);
        return file;
    }
}
