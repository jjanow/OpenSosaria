namespace OpenSosaria.Importer.Tests;

public sealed class Ultima5TownsPackTests
{
    /// <summary>The player's own disc: its program, and music that starts and ends where the control file says.</summary>
    [Fact]
    public void ReadsThePlayersDisc()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_TOWNS_DISC") is not { } image)
            return;
        Ultima5TownsPack.Check(image);
        using var disc = CompactDisc.Open(image);
        Assert.True(disc.Contains("u5_e/worriors.exp"));
        if (disc.Tracks.Count == 1)
            return;
        Assert.Equal([new(1, false, 0, 13_350), new(2, true, 13_500, 13_500), new(3, true, 27_000, 27_675)], disc.Tracks);
        Assert.Equal(27_675 * CompactDisc.RawSector, disc.ReadAudio(3).Length);
    }

    [Fact]
    public void ReadsPicturesByTheirHeaders()
    {
        var file = new byte[512 + 4];
        // Two entries that matter are enough beside the size: bits and no packing.
        "II*\0"u8.CopyTo(file);
        file[4] = 8;
        file[8] = 4;
        foreach (var (place, tag, value) in new[] { (0, 256, 4), (1, 257, 2), (2, 258, 4), (3, 259, 1) })
        {
            var entry = file.AsSpan(10 + place * 12);
            (entry[0], entry[1], entry[2], entry[4], entry[8]) = ((byte)tag, (byte)(tag >> 8), 3, 1, (byte)value);
        }
        file[512] = 0x21;
        var picture = Ultima5TownsGraphics.ReadPicture(file, "TEST");
        Assert.Equal((4, 2, false, 1, 2), (picture.Width, picture.Height, picture.IsDirect, picture.Colour(0, 0), picture.Colour(1, 0)));
        Assert.Throws<InvalidDataException>(() => Ultima5TownsGraphics.ReadPicture(file.AsSpan(0, 514), "TEST"));
        Assert.Throws<InvalidDataException>(() => Ultima5TownsGraphics.ReadPicture(new byte[600], "TEST"));
    }

    [Fact]
    public void ReadsPartsWithTheirMasks()
    {
        byte[] part = [2, 0, 1, 0, 0x12];
        byte[] mask = [2, 0, 1, 0, 0xF0];
        var read = Ultima5TownsGraphics.ReadSheet([.. part, .. mask, 0, 0, 0, 0, 0, 0, 0, 0], hasMasks: true);
        Assert.Equal(2, read.Length);
        Assert.Equal([1, 2], read[0]!.Pixels);
        Assert.Equal([1, 0], read[0]!.Mask!);
        Assert.Null(read[1]);
        Assert.Null(Ultima5TownsGraphics.ReadSheet(part, hasMasks: false)[0]!.Mask);
    }

    [Fact]
    public void RefusesAnotherDisc()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, new byte[100 * CompactDisc.DataSector]);
            Assert.Throws<InvalidDataException>(() => Ultima5TownsPack.Check(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
