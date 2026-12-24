using System.Buffers.Binary;
using System.Text;

namespace OpenSosaria.Importer.Tests;

public sealed class CompactDiscTests : IDisposable
{
    private const int Root = 20, Folder = 21, Content = 22, DataSectors = 30, Pause = 5, FirstSong = 7, SecondSong = 4;
    private static readonly byte[] file = [.. Enumerable.Range(0, 5000).Select(index => (byte)(index * 7))];
    private readonly string directory = Directory.CreateTempSubdirectory("sosaria-disc-").FullName;

    public void Dispose() => Directory.Delete(directory, recursive: true);

    [Fact]
    public void ReadsFilesOfPlainSectors()
    {
        using var disc = CompactDisc.Open(Write("game.iso", [.. Data().SelectMany(sector => sector)]));
        Assert.Equal(file, disc.ReadFile("data/tiles.16"));
        Assert.Equal(["DATA/TILES.16"], disc.FileNames);
        Assert.Equal([new CompactDiscTrack(1, false, 0, DataSectors)], disc.Tracks);
        Assert.Throws<InvalidDataException>(() => disc.ReadFile("TILES.16"));
        Assert.Throws<InvalidDataException>(() => disc.ReadAudio(1));
    }

    [Fact]
    public void ReadsTracksByAControlFileEvenWhenTheCueSheetIsNamed()
    {
        Write("game.img", Raw());
        Write("game.ccd", $"[CloneCD]\r\nVersion=3\r\n[TRACK 1]\r\nMODE=1\r\nINDEX 1=0\r\n[TRACK 2]\r\nMODE=0\r\nINDEX 0={DataSectors}\r\n" +
            $"INDEX 1={DataSectors + Pause}\r\n[TRACK 3]\r\nMODE=0\r\nINDEX 1={DataSectors + Pause + FirstSong}\r\n");
        // As such a sheet can be: the pause is in the image, but the sheet says that it is not.
        var cue = Write("game.cue", $"FILE \"game.img\" BINARY\r\n  TRACK 01 MODE1/2352\r\n    INDEX 01 00:00:00\r\n  TRACK 02 AUDIO\r\n" +
            $"    PREGAP 00:00:{Pause:00}\r\n    INDEX 01 00:00:{DataSectors}\r\n");
        foreach (var path in new[] { cue, Path.Combine(directory, "game.img"), Path.Combine(directory, "game.ccd") })
        {
            using var disc = CompactDisc.Open(path);
            Check(disc);
        }
    }

    [Theory]
    [InlineData("game.cue")]
    [InlineData("game.bin")]
    public void ReadsTracksByACueSheet(string name)
    {
        Write("game.bin", Raw());
        Write("GAME.CUE".Equals(name, StringComparison.OrdinalIgnoreCase) ? name : "game.CUE", $"FILE \"C:\\rips\\game.bin\" BINARY\n" +
            $"TRACK 01 MODE1/2352\nINDEX 01 00:00:00\nTRACK 02 AUDIO\nINDEX 00 00:00:{DataSectors}\nINDEX 01 00:00:{DataSectors + Pause}\n" +
            $"TRACK 03 AUDIO\nINDEX 01 00:00:{DataSectors + Pause + FirstSong}\n");
        using var disc = CompactDisc.Open(Path.Combine(directory, name));
        Check(disc);
    }

    [Fact]
    public void ReadsAFileForEachTrack()
    {
        var raw = Raw();
        var data = DataSectors * CompactDisc.RawSector;
        Write("one.bin", raw[..data]);
        Write("two.bin", raw[data..((DataSectors + Pause + FirstSong) * CompactDisc.RawSector)]);
        using var disc = CompactDisc.Open(Write("game.cue", "FILE one.bin BINARY\nTRACK 01 MODE1/2352\nINDEX 01 00:00:00\n" +
            $"FILE two.bin BINARY\nTRACK 02 AUDIO\nINDEX 00 00:00:00\nINDEX 01 00:00:{Pause:00}\n"));
        Assert.Equal(file, disc.ReadFile("DATA/TILES.16"));
        Assert.Equal(new CompactDiscTrack(2, true, Pause, FirstSong), disc.Tracks[1]);
        Assert.Equal(Song(2, 0), disc.ReadAudio(2, 0, 1));
    }

    [Fact]
    public void RefusesWhatIsNoDisc()
    {
        Assert.Throws<InvalidDataException>(() => CompactDisc.Open(Write("short.iso", new byte[100])));
        Assert.Throws<InvalidDataException>(() => CompactDisc.Open(Write("empty.iso", new byte[100 * CompactDisc.DataSector])));
        Assert.Throws<InvalidDataException>(() => CompactDisc.Open(Write("lost.cue", "FILE \"lost.bin\" BINARY\nTRACK 01 MODE1/2352\nINDEX 01 00:00:00\n")));
        Assert.Throws<InvalidDataException>(() => CompactDisc.Open(Write("wave.cue", "FILE \"lost.wav\" WAVE\nTRACK 01 AUDIO\nINDEX 01 00:00:00\n")));
    }

    [Fact]
    public void RefusesFilesAndFoldersOutsideTheDisc()
    {
        var sectors = Data();
        Record(sectors[Folder], 0, "TILES.16", 9999, 10, isFolder: false);
        using (var disc = CompactDisc.Open(Write("file.iso", [.. sectors.SelectMany(sector => sector)])))
            Assert.Throws<InvalidDataException>(() => disc.ReadFile("DATA/TILES.16"));
        // A folder that holds itself.
        sectors = Data();
        Record(sectors[Folder], 0, "DATA", Folder, CompactDisc.DataSector, isFolder: true);
        Assert.Throws<InvalidDataException>(() => CompactDisc.Open(Write("loop.iso", [.. sectors.SelectMany(sector => sector)])));
    }

    private static void Check(CompactDisc disc)
    {
        Assert.Equal(file, disc.ReadFile("DATA/TILES.16"));
        Assert.Equal([new(1, false, 0, DataSectors), new(2, true, DataSectors + Pause, FirstSong),
            new(3, true, DataSectors + Pause + FirstSong, SecondSong)], disc.Tracks);
        Assert.Equal([.. Enumerable.Range(0, FirstSong).SelectMany(sector => Song(2, sector))], disc.ReadAudio(2));
        Assert.Equal(Song(3, 2), disc.ReadAudio(3, 2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => disc.ReadAudio(3, 2, SecondSong));
        Assert.Throws<InvalidDataException>(() => disc.ReadAudio(4));
    }

    private string Write(string name, string text) => Write(name, Encoding.Latin1.GetBytes(text));

    private string Write(string name, byte[] content)
    {
        var path = Path.Combine(directory, name);
        File.WriteAllBytes(path, content);
        return path;
    }

    private static byte[] Song(int track, int sector) => [.. Enumerable.Range(0, CompactDisc.RawSector).Select(index => (byte)(track * 50 + sector + index))];

    /// <summary>A data track, a pause, and two songs.</summary>
    private static byte[] Raw()
    {
        var output = new MemoryStream();
        foreach (var sector in Data())
        {
            output.Write([0, .. Enumerable.Repeat((byte)0xFF, 10), 0, 0, 2, 0, 1]);
            output.Write(sector);
            output.Write(new byte[CompactDisc.RawSector - 16 - CompactDisc.DataSector]);
        }
        output.Write(new byte[Pause * CompactDisc.RawSector]);
        for (var i = 0; i < FirstSong; i++)
            output.Write(Song(2, i));
        for (var i = 0; i < SecondSong; i++)
            output.Write(Song(3, i));
        return output.ToArray();
    }

    private static byte[][] Data()
    {
        var sectors = Enumerable.Range(0, DataSectors).Select(_ => new byte[CompactDisc.DataSector]).ToArray();
        sectors[16][0] = 1;
        "CD001"u8.CopyTo(sectors[16].AsSpan(1));
        Record(sectors[16], 156, "\0", Root, CompactDisc.DataSector, isFolder: true);
        var next = Record(sectors[Root], 0, "\0", Root, CompactDisc.DataSector, isFolder: true);
        next = Record(sectors[Root], next, "\x01", Root, CompactDisc.DataSector, isFolder: true);
        Record(sectors[Root], next, "DATA", Folder, CompactDisc.DataSector, isFolder: true);
        Record(sectors[Folder], 0, "TILES.16;1", Content, file.Length, isFolder: false);
        for (var at = 0; at < file.Length; at += CompactDisc.DataSector)
            file.AsSpan(at, Math.Min(CompactDisc.DataSector, file.Length - at)).CopyTo(sectors[Content + at / CompactDisc.DataSector]);
        return sectors;
    }

    private static int Record(byte[] sector, int at, string name, int place, int length, bool isFolder)
    {
        var size = (33 + name.Length + 1) / 2 * 2;
        var record = sector.AsSpan(at);
        record[..size].Clear();
        record[0] = (byte)size;
        BinaryPrimitives.WriteInt32LittleEndian(record[2..], place);
        BinaryPrimitives.WriteInt32LittleEndian(record[10..], length);
        record[25] = (byte)(isFolder ? 2 : 0);
        record[32] = (byte)name.Length;
        Encoding.Latin1.GetBytes(name).CopyTo(record[33..]);
        return at + size;
    }
}
