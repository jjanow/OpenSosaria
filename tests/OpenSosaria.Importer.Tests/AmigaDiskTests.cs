using System.Buffers.Binary;
using System.Text;
using OpenSosaria.Data;

namespace OpenSosaria.Importer.Tests;

public sealed class AmigaDiskTests
{
    private const int Root = 880, Folder = 881, Header = 882, FirstData = 883;

    [Fact]
    public void ReadsAFileInAFolderWhateverItsCase()
    {
        var file = Enumerable.Range(0, 700).Select(index => (byte)(index * 7)).ToArray();
        Assert.Equal(file, AmigaDisk.Open(Image(file)).ReadFile("maps/FIRE.BIN"));
    }

    [Theory]
    [InlineData("maps/WATER.BIN")]
    [InlineData("FIRE.BIN")]
    [InlineData("maps")]
    public void RefusesWhatIsNotAFile(string path) =>
        Assert.Throws<InvalidDataException>(() => AmigaDisk.Open(Image(new byte[10])).ReadFile(path));

    [Fact]
    public void RefusesOtherImages()
    {
        Assert.Throws<InvalidDataException>(() => AmigaDisk.Open(new byte[AmigaDisk.ImageBytes]));
        Assert.Throws<InvalidDataException>(() => AmigaDisk.Open([.. "DOS\0"u8, .. new byte[100]]));
        Assert.Throws<InvalidDataException>(() => AmigaDisk.Open([.. "CAPS"u8, .. new byte[100]]));
    }

    [Fact]
    public void RefusesAFileThatPointsOutsideTheDisk()
    {
        var image = Image(new byte[600]);
        Put(image, FirstData, 16, 99_999);
        Assert.Throws<InvalidDataException>(() => AmigaDisk.Open(image).ReadFile("Maps/fire.bin"));
    }

    [Fact]
    public void PutsPicturePlanesTogether()
    {
        var planes = new byte[4 * 8000];
        planes[0] = 0x80;
        planes[8000 + 7999] = 1;
        planes[3 * 8000] = 0xC0;
        var pixels = Ultima3AmigaPack.DecodePicture(planes);
        Assert.Equal((9, 8, 0, 2), (pixels[0], pixels[1], pixels[2], pixels[^1]));
    }

    [Fact]
    public void ReadsTheLengthOfASample()
    {
        Assert.Equal([1, 2], Ultima3AmigaPack.DecodeSample("FIRE", [0, 0, 0, 3, 9, 9, 1, 2, 3]));
        Assert.Throws<InvalidDataException>(() => Ultima3AmigaPack.DecodeSample("FIRE", [0, 0, 0, 8, 9, 9, 1, 2]));
    }

    /// <summary>Imports the player's own files with the disk, and finds a changed pack.</summary>
    [Fact]
    public void TheModuleKeepsThePackAndVerifiesIt()
    {
        var program = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_PROGRAM");
        var disk = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_AMIGA_DISK");
        if (program is null || disk is null)
            return;
        var module = Directory.CreateTempSubdirectory("opensosaria-u3-amiga-").FullName;
        try
        {
            Ultima3DosImporter.Import(program, module, disk);
            Assert.NotNull(Ultima3AmigaPresentation.Load(module));
            Assert.Contains(Ultima3DosImporter.Verify(program, module, disk), file => file.Name == "Amiga EXODUS");
            Assert.Throws<InvalidDataException>(() => Ultima3DosImporter.Verify(program, module));
            var art = Path.Combine(module, "packs", "amiga-origin", "art.json");
            File.WriteAllText(art, File.ReadAllText(art).Replace("\"Good\"", "\"Fine\"").Replace("Exit", "Quit"));
            Assert.Throws<InvalidDataException>(() => Ultima3DosImporter.Verify(program, module, disk));
        }
        finally
        {
            Directory.Delete(module, recursive: true);
        }
    }

    /// <summary>A disk with one folder and one file in it.</summary>
    private static byte[] Image(byte[] file)
    {
        var image = new byte[AmigaDisk.ImageBytes];
        "DOS\0"u8.CopyTo(image);
        Put(image, Root, 24 + 5 * 4, Folder);
        Name(Folder, "Maps");
        Put(image, Folder, 508, 2);
        Put(image, Folder, 24 + 9 * 4, Header);
        Name(Header, "Fire.bin");
        Put(image, Header, 508, -3);
        Put(image, Header, 324, file.Length);
        Put(image, Header, 16, FirstData);
        const int part = 488;
        for (var number = 0; number * part < file.Length; number++)
        {
            var bytes = file.AsSpan(number * part, Math.Min(part, file.Length - number * part));
            Put(image, FirstData + number, 12, bytes.Length);
            Put(image, FirstData + number, 16, (number + 1) * part < file.Length ? FirstData + number + 1 : 0);
            bytes.CopyTo(image.AsSpan((FirstData + number) * 512 + 24));
        }
        return image;

        void Name(int sector, string name)
        {
            image[sector * 512 + 432] = (byte)name.Length;
            Encoding.ASCII.GetBytes(name).CopyTo(image, sector * 512 + 433);
        }
    }

    private static void Put(byte[] image, int sector, int offset, int value) =>
        BinaryPrimitives.WriteInt32BigEndian(image.AsSpan(sector * 512 + offset), value);
}
