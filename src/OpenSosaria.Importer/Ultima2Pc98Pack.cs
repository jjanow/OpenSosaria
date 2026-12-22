using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using OpenSosaria.Data;
using static OpenSosaria.Importer.RetailModuleFiles;
using static OpenSosaria.Data.Ultima2Pc98Presentation;
using Index = OpenSosaria.Importer.RetailModuleFiles.Index;

namespace OpenSosaria.Importer;

/// <summary>Decodes presentation images from the extracted Pony Canyon Program disk.</summary>
internal static class Ultima2Pc98Pack
{
    private const int TilePlaneBytes = Ultima2Pc98Art.TileSize * Ultima2Pc98Art.TileSize / 8;
    private const int ScreenPlaneBytes = Ultima2Pc98Art.ScreenWidth * Ultima2Pc98Art.ScreenHeight / 8;
    private const int ScreenRowBytes = Ultima2Pc98Art.ScreenWidth / 8;
    private const int EndingHeaderBytes = 0x1810;
    private const int GlyphRecordBytes = 34;
    private const int FirstGlyphCode = 0x7621;
    private const int PresentsOffset = 0x72B0;
    private const string Platform = "pc98";
    private const string Release = "pony-canyon-1989";
    private const string Adapter = "ultima2-pc98-files-v1";
    private const string Version = "1.0.0";
    private static readonly int[] CreditOffsets = [0x70C0, 0x70CA, 0x70E9, 0x710F, 0x7137, 0x7156, 0x7175];
    private static readonly int[] TrademarkOffsets = [0x71B8, 0x71DF, 0x7202, 0x7217];
    private static readonly int[] CounterOffsets = [0xEB0C, 0xEB12, 0xEB18, 0xEB1E];
    private static readonly int[] SpaceOffsets = [0xF482, 0xF488, 0xF48E, 0xF494];
    // Four white 16 by 16 cursor shapes, then the left and right arrows as a blue plane and a shared red and green plane.
    private const int CursorOffset = 0x105B2;
    private const int ArrowOffset = 0x108D4;
    private const int CellBytes = Ultima2Pc98Art.GlyphSize * Ultima2Pc98Art.GlyphSize / 8;
    private static readonly string[] EndingNames = Enumerable.Range(1, 5).Select(number => $"END{number}.IMG").ToArray();
    private static readonly string[] Names = ["U2TILE.BIN", "U2TILE.BI1", "U2TILE.BI2", "ORIGIN.BIN",
        "TITLE.BIN", "TITLE.DIF", "USKCG.SYS", "EGCDANG.BIN", "SKULL.BIN", "SCORE.DAT", "VOICE.DAT",
        "ULTIMA.EXE", "OUT.EXE", "END.EXE", .. EndingNames];

    internal static readonly Index PackIndex = new(PackId, PackPath);
    internal static readonly Index SourceIndex = new(PackId, Ultima2Pc98Presentation.SourcePath);
    private static readonly PackManifest Pack = new(PackId, [new(ArtKey, ArtPath), new(MusicKey, MusicPath)], new());

    internal static void Export(string directory, Dictionary<string, byte[]> output)
    {
        var inputs = ReadInputs(directory);
        output.Add(ArtPath, Json(Decode(inputs)));
        output.Add(MusicPath, Json(Ultima2Pc98Score.Decode(inputs["SCORE.DAT"], inputs["VOICE.DAT"])));
        output.Add(PackPath, Json(Pack));
        output.Add(SourceIndex.Path, Json(Source(inputs)));
        foreach (var name in Names.Where(name => !IsProgram(name)))
            output.Add(RawPath(name), inputs[name]);
    }

    internal static IReadOnlyList<Ultima2DosImporter.BlockVerification> Verify(string directory,
        string moduleDirectory)
    {
        var inputs = ReadInputs(directory);
        var files = new RetailModuleFiles(moduleDirectory);
        if (!Json(files.ReadJson<PackManifest>(PackPath)).AsSpan().SequenceEqual(Json(Pack)) ||
            !Json(files.ReadJson<SourceManifest>(SourceIndex.Path)).AsSpan().SequenceEqual(Json(Source(inputs))) ||
            !Json(Ultima2Pc98Presentation.Load(moduleDirectory)).AsSpan().SequenceEqual(Json(Decode(inputs))) ||
            !Json(Ultima2Pc98Presentation.LoadMusic(moduleDirectory)).AsSpan().SequenceEqual(
                Json(Ultima2Pc98Score.Decode(inputs["SCORE.DAT"], inputs["VOICE.DAT"]))))
            throw new InvalidDataException("The PC-9801 presentation does not match its source files.");
        foreach (var name in Names.Where(name => !IsProgram(name)))
        {
            using var original = files.Open(RawPath(name));
            using var copy = new MemoryStream();
            original.CopyTo(copy);
            if (!copy.ToArray().AsSpan().SequenceEqual(inputs[name]))
                throw new InvalidDataException($"PC-9801 source data for {name} differs from the player's file.");
        }
        return Names.Select(name => new Ultima2DosImporter.BlockVerification(name.ToLowerInvariant(), inputs[name].Length,
            true) { SourceSet = PackId }).ToArray();
    }

    private static Dictionary<string, byte[]> ReadInputs(string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        ModulePaths.RejectLink(root);
        var paths = Directory.EnumerateFiles(root).ToLookup(Path.GetFileName, StringComparer.OrdinalIgnoreCase);
        var inputs = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var name in Names)
        {
            var matches = paths[name].ToArray();
            if (matches.Length != 1)
                throw new InvalidDataException($"Expected one PC-9801 resource named {name}.");
            ModulePaths.RejectLink(matches[0]);
            inputs.Add(name, File.ReadAllBytes(matches[0]));
        }
        return inputs;
    }

    private static SourceManifest Source(Dictionary<string, byte[]> inputs)
    {
        var data = Names.Where(name => !IsProgram(name)).ToArray();
        return new(Platform, Release, Adapter, Version, data.Select(name => new Input(name, name.ToLowerInvariant())).ToArray(),
            data.Select(name => new Block(name.ToLowerInvariant(), inputs[name].Length, Hash(inputs[name]),
                [new Part("raw", inputs[name].Length, Path: RawPath(name))])).ToArray(),
            JsonValue(new { pc98Programs = Names.Where(IsProgram).Select(name =>
                new SourceDescription(name, inputs[name].Length, Hash(inputs[name]))).ToArray() }));
    }

    private static bool IsProgram(string name) => name.EndsWith(".EXE", StringComparison.Ordinal);
    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static string RawPath(string name) => $"sources/{PackId}/raw/{name.ToLowerInvariant()}";

    private static Ultima2Pc98Art Decode(Dictionary<string, byte[]> inputs)
    {
        var title = DecodeScreenPlanes(inputs["TITLE.BIN"], 0);
        var art = new Ultima2Pc98Art(DecodeTiles(inputs["U2TILE.BIN"], 115), DecodeTiles(inputs["U2TILE.BI1"], 13),
            DecodeTiles(inputs["U2TILE.BI2"], 13), DecodeOrigin(inputs["ORIGIN.BIN"]),
            DecodeTitleFrames(title, inputs["TITLE.DIF"]), EndingNames.Select(name =>
                DecodeEnding(inputs[name])).ToArray(), DecodeGlyphs(inputs["USKCG.SYS"]),
            DecodePlanarPictures(inputs["EGCDANG.BIN"], Ultima2Pc98Art.DungeonPictureSize,
                Ultima2Pc98Art.DungeonPictureSize, 26),
            DecodePlanarPictures(inputs["SKULL.BIN"], Ultima2Pc98Art.DeathWidth, Ultima2Pc98Art.DeathHeight, 1)[0],
            DecodeCredits(inputs["ULTIMA.EXE"]), Ultima2Pc98Geometry.Decode(inputs["OUT.EXE"]),
            Ultima2Pc98Ending.Decode(inputs["END.EXE"]), ReadLabel(inputs["ULTIMA.EXE"], PresentsOffset),
            CounterOffsets.Select(offset => ReadLabel(inputs["OUT.EXE"], offset)).ToArray(),
            SpaceOffsets.Select(offset => ReadLabel(inputs["OUT.EXE"], offset)).ToArray(),
            Ultima2Pc98Ending.DecodeCollapse(inputs["OUT.EXE"]),
            Enumerable.Range(0, 4).Select(frame => DecodeCell(inputs["OUT.EXE"], CursorOffset + frame * CellBytes,
                CursorOffset + frame * CellBytes)).ToArray(),
            Enumerable.Range(0, 2).Select(side => DecodeCell(inputs["OUT.EXE"], ArrowOffset + side * 2 * CellBytes,
                ArrowOffset + (side * 2 + 1) * CellBytes)).ToArray(),
            TrademarkOffsets.Select(offset => ReadLabel(inputs["ULTIMA.EXE"], offset)).ToArray(),
            Ultima2Pc98Ending.DecodeMinaxSight(inputs["OUT.EXE"]));
        art.Validate();
        return art;
    }

    internal static Ultima2Pc98Tile[] DecodeTiles(ReadOnlySpan<byte> bytes, int count)
    {
        if (bytes.Length != count * TilePlaneBytes * 4)
            throw new InvalidDataException("Invalid PC-9801 tile file length.");
        var tiles = new Ultima2Pc98Tile[count];
        for (var index = 0; index < count; index++)
        {
            var tile = bytes.Slice(index * TilePlaneBytes * 4, TilePlaneBytes * 4);
            var mask = ExpandBits(tile[..TilePlaneBytes]);
            var colors = ExpandColorPlanes(tile[TilePlaneBytes..], TilePlaneBytes);
            tiles[index] = new(colors, mask);
        }
        return tiles;
    }

    internal static byte[] DecodeScreenPlanes(ReadOnlySpan<byte> bytes, int offset)
    {
        if ((uint)offset >= bytes.Length)
            throw new InvalidDataException("Missing PC-9801 compressed image.");
        var planes = new byte[ScreenPlaneBytes * 3];
        for (var plane = 0; plane < 3; plane++)
            ExpandRuns(bytes, ref offset, planes.AsSpan(plane * ScreenPlaneBytes, ScreenPlaneBytes));
        if (offset != bytes.Length)
            throw new InvalidDataException("Unexpected bytes after PC-9801 compressed image.");
        return planes;
    }

    internal static void ExpandRuns(ReadOnlySpan<byte> bytes, ref int offset, Span<byte> plane)
    {
        var written = 0;
        while (written < plane.Length)
        {
            if ((uint)offset >= bytes.Length)
                throw new InvalidDataException("Truncated PC-9801 image run.");
            var value = bytes[offset++];
            var count = 1;
            if (offset < bytes.Length && bytes[offset] == value)
            {
                offset++;
                if (offset >= bytes.Length)
                    throw new InvalidDataException("Truncated PC-9801 image run count.");
                count = bytes[offset++];
                if (count == 0)
                    count = 256;
            }
            if (count > plane.Length - written)
                throw new InvalidDataException("PC-9801 image run crosses a plane boundary.");
            plane.Slice(written, count).Fill(value);
            written += count;
        }
    }

    internal static byte[][] DecodeTitleFrames(byte[] initialPlanes, ReadOnlySpan<byte> patches)
    {
        var planes = (byte[])initialPlanes.Clone();
        var frames = new byte[7][];
        frames[0] = ExpandColorPlanes(planes, ScreenPlaneBytes);
        for (var frame = 1; frame < frames.Length; frame++)
        {
            for (var plane = 0; plane < 3; plane++)
            {
                if (patches.Length < 8)
                    throw new InvalidDataException("Truncated PC-9801 title rectangle.");
                var x = BinaryPrimitives.ReadUInt16LittleEndian(patches);
                var y = BinaryPrimitives.ReadUInt16LittleEndian(patches[2..]);
                var width = BinaryPrimitives.ReadUInt16LittleEndian(patches[4..]);
                var height = BinaryPrimitives.ReadUInt16LittleEndian(patches[6..]);
                patches = patches[8..];
                if (x + width > ScreenRowBytes || y + height > Ultima2Pc98Art.ScreenHeight ||
                    width * height > patches.Length)
                    throw new InvalidDataException("Invalid PC-9801 title rectangle.");
                for (var row = 0; row < height; row++)
                {
                    var destination = plane * ScreenPlaneBytes + (y + row) * ScreenRowBytes + x;
                    patches.Slice(row * width, width).CopyTo(planes.AsSpan(destination, width));
                }
                patches = patches[(width * height)..];
            }
            frames[frame] = ExpandColorPlanes(planes, ScreenPlaneBytes);
        }
        if (!patches.IsEmpty)
            throw new InvalidDataException("Unexpected PC-9801 title patch data.");
        return frames;
    }

    private static byte[] DecodeEnding(byte[] bytes) =>
        ExpandColorPlanes(DecodeScreenPlanes(bytes, EndingHeaderBytes), ScreenPlaneBytes);

    private static byte[] DecodeOrigin(byte[] bytes)
    {
        if (bytes.Length != Ultima2Pc98Art.OriginWidth * Ultima2Pc98Art.OriginHeight / 8)
            throw new InvalidDataException("Invalid PC-9801 Origin logo size.");
        return ExpandBits(bytes);
    }

    internal static byte[][] DecodeGlyphs(ReadOnlySpan<byte> bytes)
    {
        const int count = 63;
        if (bytes.Length != 2304 || BinaryPrimitives.ReadUInt16LittleEndian(bytes) != count)
            throw new InvalidDataException("Invalid PC-9801 custom character generator.");
        var glyphs = new byte[count][];
        for (var index = 0; index < count; index++)
        {
            var record = bytes.Slice((index + 1) * GlyphRecordBytes, GlyphRecordBytes);
            if (BinaryPrimitives.ReadUInt16LittleEndian(record) != FirstGlyphCode + index)
                throw new InvalidDataException("Unexpected PC-9801 glyph code.");
            glyphs[index] = ExpandBits(record[2..]);
        }
        return glyphs;
    }

    internal static byte[][] DecodePlanarPictures(ReadOnlySpan<byte> bytes, int width, int height, int count)
    {
        var planeBytes = width * height / 8;
        var pictureBytes = planeBytes * 3;
        if (bytes.Length != pictureBytes * count)
            throw new InvalidDataException("Invalid PC-9801 planar picture bank length.");
        var pictures = new byte[count][];
        for (var index = 0; index < count; index++)
            pictures[index] = ExpandColorPlanes(bytes.Slice(index * pictureBytes, pictureBytes), planeBytes);
        return pictures;
    }

    private static string[] DecodeCredits(byte[] program)
    {
        if (program.Length != 32773 || program[0] != 'M' || program[1] != 'Z')
            throw new InvalidDataException("Unexpected Pony Canyon startup executable.");
        return CreditOffsets.Select(offset => ReadLabel(program, offset)).ToArray();
    }

    private static string ReadLabel(byte[] program, int offset)
    {
        var text = program.AsSpan(offset, 41);
        var end = text.IndexOf((byte)0);
        if (end <= 0 || text[..end].ContainsAnyExceptInRange((byte)' ', (byte)'~'))
            throw new InvalidDataException("Invalid PC-9801 display string.");
        return Encoding.ASCII.GetString(text[..end]);
    }

    internal static byte[] DecodeCell(ReadOnlySpan<byte> program, int bluePlane, int redAndGreenPlane)
    {
        var blue = ExpandBits(program.Slice(bluePlane, CellBytes));
        var other = ExpandBits(program.Slice(redAndGreenPlane, CellBytes));
        return blue.Select((bit, index) => (byte)(bit | other[index] * 6)).ToArray();
    }

    private static byte[] ExpandBits(ReadOnlySpan<byte> plane)
    {
        var pixels = new byte[plane.Length * 8];
        for (var index = 0; index < pixels.Length; index++)
            pixels[index] = (byte)((plane[index / 8] >> (7 - index % 8)) & 1);
        return pixels;
    }

    private static byte[] ExpandColorPlanes(ReadOnlySpan<byte> planes, int planeBytes)
    {
        var pixels = new byte[planeBytes * 8];
        for (var plane = 0; plane < 3; plane++)
        {
            var bits = ExpandBits(planes.Slice(plane * planeBytes, planeBytes));
            for (var index = 0; index < pixels.Length; index++)
                pixels[index] |= (byte)(bits[index] << plane);
        }
        return pixels;
    }

    private sealed record SourceDescription(string Name, int Length, string Sha256);
    private sealed record PackManifest(string SourceSet, ResourceIndex[] Resources, Dictionary<string, string> Bindings);
}
