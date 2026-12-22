using OpenSosaria.Data;

namespace OpenSosaria.Importer.Tests;

public sealed class Ultima3DosFilesTests
{
    public static TheoryData<string> Names => [.. Ultima3DosFiles.All.Select(file => file.Name)];

    [Theory, MemberData(nameof(Names))]
    public void EveryFileSurvivesDecodingAndEncoding(string name)
    {
        var file = Ultima3DosFiles.Find(name)!;
        var bytes = Synthetic(file);
        var fields = file.Decode(bytes);
        Assert.Equal(file.Fields.Count, fields.Count);
        Assert.Equal(bytes, file.Encode(fields));
    }

    [Fact]
    public void EvenRowsOfATileComeBeforeOddRows()
    {
        var shapes = Ultima3DosFiles.Find("shapes.ult")!;
        var bytes = new byte[shapes.Length];
        // The second picture: its row 2 is the second even row, and its row 1 the first odd one.
        bytes[64 + 4] = 0b11_00_00_00;
        bytes[64 + 32 + 3] = 0b00_00_00_10;
        var pixels = shapes.Decode(bytes)[Ultima3DosFiles.PixelsField];
        Assert.Equal(3, pixels[256 + 2 * 16]);
        Assert.Equal(2, pixels[256 + 16 + 15]);
        Assert.Equal(2, pixels.Count(pixel => pixel != 0));
    }

    [Fact]
    public void TextsAndTablesNameWhatIsMissing()
    {
        byte[] program = [(byte)'A', 0, (byte)'B'];
        Assert.Equal("A", Ultima3DosText.Read(program, [("first", 0x100)])["first"]);
        Assert.Contains("second", Assert.Throws<InvalidDataException>(
            () => Ultima3DosText.Read(program, [("second", 0x102)])).Message);
        Assert.Equal([0, (byte)'B'], Ultima3DosTables.Read(program, [("pair", 0x101, 2)])["pair"]);
        Assert.Throws<InvalidDataException>(() => Ultima3DosTables.Read(program, [("long", 0x101, 3)]));
    }

    private static byte[] Synthetic(Ultima3DosFile file)
    {
        var bytes = new byte[file.Length];
        new Random(file.Length).NextBytes(bytes);
        // The unused bytes after each half of a screen are zero on the disk.
        if (file.Kind == Ultima3DosFileKind.Picture)
            for (var bank = 0; bank < 2; bank++)
                bytes.AsSpan(bank * 8192 + 8000, 192).Clear();
        return bytes;
    }
}
