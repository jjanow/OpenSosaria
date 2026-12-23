using System.Text;
using OpenSosaria.Data;

namespace OpenSosaria.Importer.Tests;

/// <summary>The readers of the DOS edition's files, on invented data.</summary>
public sealed class Ultima4DosFilesTests
{
    public static TheoryData<string> Names => [.. Ultima4DosFiles.All.Where(file => !file.IsArt).Select(file => file.Name)];

    [Theory]
    [MemberData(nameof(Names))]
    public void FilesSplitIntoFieldsAndBack(string name)
    {
        var file = Ultima4DosFiles.Find(name)!;
        var bytes = Enumerable.Range(0, file.Length!.Value).Select(i => (byte)(i * 7)).ToArray();
        Assert.Equal(bytes, file.Join(file.Split(bytes)));
        Assert.Throws<InvalidDataException>(() => file.Split(bytes.AsSpan(1)));
    }

    [Fact]
    public void ResourcesHaveKeysOfTheirOwn() =>
        Assert.Equal(Ultima4DosFiles.All.Length + Ultima4DosFiles.Cga.Length,
            Ultima4DosFiles.All.Concat(Ultima4DosFiles.Cga).Select(file => file.ResourcePath).Distinct().Count());

    [Fact]
    public void DamagedFilesAreRefused()
    {
        var place = Ultima4DosFiles.Find("PAWS.ULT")!;
        var bytes = new byte[place.Length!.Value];
        Ultima4DosImporter.Validate(place, place.Split(bytes));
        bytes[1024 + 32] = 32;
        Assert.Throws<InvalidDataException>(() => Ultima4DosImporter.Validate(place, place.Split(bytes)));
        var talk = Ultima4DosFiles.Find("PAWS.TLK")!;
        var people = Enumerable.Repeat((byte)'A', talk.Length!.Value).ToArray();
        Assert.Throws<InvalidDataException>(() => Ultima4DosImporter.Validate(talk, talk.Split(people)));
    }

    [Fact]
    public void ArchiveHoldsNamedFiles()
    {
        var files = Ultima4DosArchive.Read("ONE.X 3\nabcTWO.Y 0\nTHREE.Z 2\n\n\n"u8);
        Assert.Equal(["ONE.X", "TWO.Y", "THREE.Z"], files.Keys);
        Assert.Equal("abc"u8.ToArray(), files["one.x"]);
        Assert.Equal("\n\n"u8.ToArray(), files["THREE.Z"]);
        Assert.Throws<InvalidDataException>(() => Ultima4DosArchive.Read("ONE.X 9\nabc"u8));
        Assert.Throws<InvalidDataException>(() => Ultima4DosArchive.Read("no line here at all, only text"u8));
        Assert.Throws<InvalidDataException>(() => Ultima4DosArchive.Read("A 1\nxA 1\nx"u8));
    }

    [Fact]
    public void ArtBecomesPaletteIndices()
    {
        Assert.Equal([1, 2, 15, 0], Ultima4DosPictures.Nibbles([0x12, 0xF0]));
        Assert.Equal([5, 7, 7, 7, 6], Ultima4DosPictures.ExpandRuns([5, 2, 3, 7, 6]));
        Assert.Throws<InvalidDataException>(() => Ultima4DosPictures.ExpandRuns([2, 3]));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("the cat and the hat and the cat and the hat")]
    public void PackedTextExpands(string text) => Assert.Equal(text, Encoding.ASCII.GetString(Ultima4DosPictures.Unpack(Pack(Encoding.ASCII.GetBytes(text)))));

    [Fact]
    public void PackedTextStartsAgainWhenItsTableIsFull()
    {
        var random = new Random(4);
        var text = Enumerable.Range(0, 20000).Select(_ => (byte)random.Next(64)).ToArray();
        Assert.Equal(text, Ultima4DosPictures.Unpack(Pack(text)));
        Assert.Throws<InvalidDataException>(() => Ultima4DosPictures.Unpack([0x40, 0x10, 0x41]));
    }

    [Fact]
    public void ProgramExpandsFromItsEnd()
    {
        // Three bytes as they are, "xy" copied and "z" five times.
        byte[] packed = [1, 2, 3, (byte)'x', (byte)'y', 2, 0, 0xB3, (byte)'z', 5, 0, 0xB0, 0xFF, 0xFF, 0xFF, 0xFF];
        var file = new byte[32 + 16 + 32];
        (file[0], file[1], file[8]) = ((byte)'M', (byte)'Z', 2);
        packed.CopyTo(file, 32);
        file[48 + 12] = 1;
        file[48 + 14] = 1;
        "RB"u8.CopyTo(file.AsSpan(48 + 16));
        byte[] code = [0x8C, 0xC0, 0x05];
        code.CopyTo(file, 48 + 18);
        var image = Ultima4DosProgram.Expand(file);
        Assert.Equal(16, image.Length);
        Assert.Equal("xyzzzzz"u8.ToArray(), image[9..]);
        Assert.Equal([1, 2, 3], image[..3]);
        file[32 + 11] = 0x55;
        Assert.Throws<InvalidDataException>(() => Ultima4DosProgram.Expand(file));
        Assert.Throws<InvalidDataException>(() => Ultima4DosProgram.Expand(new byte[64]));
    }

    /// <summary>The other side of <see cref="Ultima4DosPictures.Unpack"/>, with the same table.</summary>
    private static byte[] Pack(byte[] text)
    {
        var codes = new List<int>();
        for (var i = 0; i < text.Length;)
        {
            var pairs = new Dictionary<(int, byte), int>();
            var used = new Dictionary<int, (int, byte)>();
            var added = 0;
            int current = text[i++];
            for (; i < text.Length; i++)
            {
                if (pairs.TryGetValue((current, text[i]), out var longer))
                {
                    current = longer;
                    continue;
                }
                if (added > 0xCCC)
                    break;
                codes.Add(current);
                var place = Place(current, text[i]);
                pairs[(current, text[i])] = place;
                used[place] = (current, text[i]);
                current = text[i];
                added++;
            }
            // The table is cleared after the code that follows the last pair it has room for.
            codes.Add(current);

            int Place(int code, byte value)
            {
                var place = (value << 4 ^ code) & 0xFFF;
                if (place >= 256 && !used.ContainsKey(place))
                    return place;
                var square = (long)((value * 2 + code) | 0x800);
                place = (int)(square * square >> 6) & 0xFFF;
                while (place < 256 || used.ContainsKey(place))
                    place = place + 0x1FD & 0xFFF;
                return place;
            }
        }
        var result = new List<byte>();
        for (var i = 0; i < codes.Count; i += 2)
        {
            result.Add((byte)(codes[i] >> 4));
            if (i + 1 < codes.Count)
                result.AddRange([(byte)(codes[i] << 4 | codes[i + 1] >> 8), (byte)codes[i + 1]]);
            else
                result.Add((byte)(codes[i] << 4));
        }
        return [.. result];
    }
}
