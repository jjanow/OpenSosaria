using System.Security.Cryptography;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima1IigsPresentation;
using static OpenSosaria.Importer.RetailModuleFiles;

namespace OpenSosaria.Importer;

internal static class Ultima1IigsPack
{
    internal const string SourceManifestPath = "sources/" + PackId + "/source.json";
    internal const string ForkBlock = "ultima-i-resource-fork";
    internal const string ProgramBlock = "ultima-i-program";
    private const string ForkPath = "sources/" + PackId + "/" + ForkBlock + ".bin";
    private const string ProgramPath = "sources/" + PackId + "/" + ProgramBlock + ".bin";
    private const string Adapter = "ultima1-iigs-forks-v1";
    // 1.1.0 reads the dungeon feature rows from the program file (the data fork) and retains it; 1.2.0 adds the
    // flight text read from the same file.
    private const string ImporterVersion = "1.2.0";
    private const string ProgramImporterVersion = "1.1.0";
    private const int MaximumForkLength = 800 * 1024;

    internal static void Export(string resourceFork, string programFile, Dictionary<string, byte[]> output)
    {
        using var input = File.OpenRead(resourceFork);
        if (input.Length is <= 0 or > MaximumForkLength)
            throw new InvalidDataException("Expected the extracted Vitesse UltimaI resource fork.");
        var bytes = new byte[input.Length];
        input.ReadExactly(bytes);
        var program = ReadProgram(programFile);

        var fork = new Apple2GsResourceFork(bytes);
        var index = new List<ResourceIndex>();
        var bindings = new Dictionary<string, string>(StringComparer.Ordinal);
        var art = Ultima1IigsGraphics.Decode(fork);
        AddImage(PublisherSlot, art.Publisher);
        AddImage(TitleSlot, art.Title);
        AddImage(CreditsSlot, art.Credits);
        AddImage(AssociationSlot, art.Association);
        AddImage(SurfaceSlot, art.Surface);
        AddImage(SettlementSlot, art.Settlement);
        AddImage(EndingSlot, art.Ending);
        AddImage(EndingTextSlot, art.Ending with { Palette = art.EndingFade }, PackDirectory + EndingSlot + ".bin");
        AddImage(DeathSlot, art.Death);
        AddFlight(art.Flight, art.FlightSizes);
        AddDungeon(Ultima1IigsDungeonSprites.Decode(fork));
        AddDungeonRows(Ultima1IigsProgram.ReadDungeonRows(program));
        Add("table", FlightTextSlot, Json(Ultima1IigsProgram.ReadFlightText(program)
            .ToDictionary(entry => entry.Key.ToString(), entry => entry.Value)));
        var bandWaves = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var song in Ultima1IigsMusic.DecodeSongs(fork, program))
            AddMusic(MusicSlot(song.Id), song);
        for (uint id = 1; id <= SampleCount; id++)
        {
            var slot = SampleSlot(id);
            var sample = Apple2GsSoundSample.Decode(fork.Read(Apple2GsSoundSample.ResourceType, id));
            var dataPath = PackDirectory + slot + ".bin";
            Add("sound", slot, Json(new SoundData(SampleEncoding, sample.SampleRate, dataPath)));
            output.Add(dataPath, sample.Samples.ToArray());
        }

        output.Add(PackPath, Json(new PackManifest(PackId, index.ToArray(), bindings)));
        output.Add(ForkPath, bytes);
        output.Add(ProgramPath, program);
        output.Add(SourceManifestPath, Json(new SourceManifest("apple-iigs", "vitesse-1994", Adapter, ImporterVersion,
            [new("UltimaI.resource", ForkBlock), new("UltimaI", ProgramBlock)],
            [RawBlock(ForkBlock, bytes, ForkPath), RawBlock(ProgramBlock, program, ProgramPath)])));

        void AddImage(string slot, Ultima1IigsGraphics.Image image, string? sharedData = null)
        {
            var dataPath = sharedData ?? PackDirectory + slot + ".bin";
            Add("image", slot, Json(new ImageData(ImageEncoding, image.Width, image.Height, image.Frames,
                image.Palette, dataPath)));
            if (sharedData is null)
                output.Add(dataPath, image.Pixels);
        }

        void AddMusic(string slot, Ultima1IigsMusic.Song song)
        {
            var sequencePath = PackDirectory + slot + "-sequence.bin";
            // Songs that load the same instruments share one sound RAM image.
            if (!bandWaves.TryGetValue(song.Band, out var ramPath))
            {
                ramPath = PackDirectory + "music-waves-" + song.Band + ".bin";
                bandWaves.Add(song.Band, ramPath);
                output.Add(ramPath, song.DocRam);
            }
            Add("music", slot, Json(new MusicData(MusicEncoding, sequencePath, ramPath, song.Instruments)));
            output.Add(sequencePath, song.Sequence);
        }

        void AddFlight(Ultima1IigsGraphics.Image image, (int Width, int Height)[] sizes)
        {
            var dataPath = PackDirectory + FlightSlot + ".bin";
            Add("image", FlightSlot, Json(new SpriteSheetData(ImageEncoding, image.Width, image.Height, image.Frames,
                image.Palette, sizes.Select(size => new[] { size.Width, size.Height }).ToArray(), dataPath)));
            output.Add(dataPath, image.Pixels);
        }

        void AddDungeon(Ultima1IigsDungeonSprites.Art dungeon)
        {
            var dataPath = PackDirectory + DungeonSlot + ".bin";
            var frames = dungeon.Sprites.SelectMany(sprite => sprite.Frames).ToArray();
            Add("image", DungeonSlot, Json(new DungeonData(DungeonEncoding, dungeon.Palette,
                dungeon.Sprites.Select(sprite => sprite.Palette).ToArray(),
                frames.Select(frame => new[] { frame.X, frame.Y, frame.Width, frame.Height }).ToArray(), dataPath)));
            output.Add(dataPath, frames.SelectMany(frame => frame.Pixels).ToArray());
        }

        void AddDungeonRows(Ultima1IigsDungeonRows rows) => Add("table", DungeonRowsSlot, Json(
            new Dictionary<string, IReadOnlyList<int>>
            {
                [DungeonRowsDoorNear] = rows.DoorNearRow,
                [DungeonRowsDoorFar] = rows.DoorFarRow,
                [DungeonRowsInset] = rows.InsetRow,
                [DungeonRowsNearFloor] = rows.NearFloorRow,
                [DungeonRowsFarFloor] = rows.FarFloorRow,
                [DungeonRowsDoorTop] = rows.DoorTopRow,
                [DungeonRowsDoorNearRight] = rows.DoorNearRightRow,
                [DungeonRowsDoorFarRight] = rows.DoorFarRightRow,
                [DungeonRowsInsetRight] = rows.InsetRightRow
            }));

        void Add(string kind, string slot, byte[] metadata)
        {
            var key = $"{kind}/iigs/{slot}";
            var path = PackDirectory + slot + ".json";
            index.Add(new(key, path));
            bindings.Add(slot, key);
            output.Add(path, metadata);
        }
    }

    private static Block RawBlock(string id, byte[] bytes, string path) =>
        new(id, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)), [new("raw", bytes.Length, Path: path)]);

    private static byte[] ReadProgram(string programFile)
    {
        using var input = File.OpenRead(programFile);
        if (input.Length != Ultima1IigsProgram.Length)
            throw new InvalidDataException($"Expected the {Ultima1IigsProgram.Length}-byte Vitesse UltimaI data fork.");
        var bytes = new byte[input.Length];
        input.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>Compares every pack file and retained fork with a fresh export; returns the verified blocks.</summary>
    internal static IReadOnlyList<(string Block, int Length)> Verify(string resourceFork, string programFile,
        RetailModuleFiles files)
    {
        if (files.ReadJson<SourceManifest>(SourceManifestPath).ImporterVersion != ImporterVersion)
            throw new InvalidDataException(
                "This module's Apple IIGS pack predates the current Vitesse import; import it again.");
        var expected = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        Export(resourceFork, programFile, expected);
        foreach (var (path, bytes) in expected)
        {
            using var file = files.Open(path);
            if (file.Length != bytes.Length)
                throw Mismatch(path);
            var actual = new byte[bytes.Length];
            file.ReadExactly(actual);
            if (!bytes.AsSpan().SequenceEqual(actual))
                throw Mismatch(path);
        }
        return [(ForkBlock, expected[ForkPath].Length), (ProgramBlock, expected[ProgramPath].Length)];

        static InvalidDataException Mismatch(string path) =>
            new($"Apple IIGS resource '{path}' differs from the supplied Vitesse files.");
    }

    /// <summary>Rebuilds the retained forks; a pack from before importer 1.1.0 holds only the resource fork.</summary>
    internal static IEnumerable<(string Block, byte[] Bytes)> Rebuild(RetailModuleFiles files)
    {
        yield return (ForkBlock, Read(ForkPath, 1, MaximumForkLength, "resource fork"));
        if (files.ReadJson<SourceManifest>(SourceManifestPath).ImporterVersion is ImporterVersion or
            ProgramImporterVersion)
            yield return (ProgramBlock, Read(ProgramPath, Ultima1IigsProgram.Length, Ultima1IigsProgram.Length,
                "data fork"));

        byte[] Read(string path, int minimum, int maximum, string name)
        {
            using var input = files.Open(path);
            if (input.Length < minimum || input.Length > maximum)
                throw new InvalidDataException($"Invalid retained Vitesse {name} length.");
            var bytes = new byte[input.Length];
            input.ReadExactly(bytes);
            return bytes;
        }
    }

    private sealed record SoundData(string Encoding, int SampleRate, string Data);
    private sealed record MusicData(string Encoding, string Sequence, string Waves,
        Ultima1IigsInstrument[] Instruments);
    private sealed record SpriteSheetData(string Encoding, int Width, int Height, int Frames, uint[] Palette,
        int[][] Sizes, string Data);
    private sealed record DungeonData(string Encoding, uint[] Palette, uint[][] SpritePalettes, int[][] Frames,
        string Data);
    private sealed record ImageData(string Encoding, int Width, int Height, int Frames, uint[] Palette, string Data);
    private sealed record PackManifest(string SourceSet, ResourceIndex[] Resources, Dictionary<string, string> Bindings);
}
