using System.Security.Cryptography;
using System.Text.Json;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima1ModuleRules;
using static OpenSosaria.Importer.RetailModuleFiles;
using static OpenSosaria.Importer.Ultima1DosGraphics;
using Index = OpenSosaria.Importer.RetailModuleFiles.Index;

namespace OpenSosaria.Importer;

/// <summary>Imports the file set of the 1987 DOS retail release of the Ultima I remake.</summary>
public static partial class Ultima1DosImporter
{
    private const string Profile = "ultima1-dos-retail";
    private const string Adapter = "ultima1-dos-retail-files-v1";
    private const string Release = "origin-1987-retail";
    // 1.10.0 adds SPACE's command and event lines to the space rules.
    private const string FlightLinesImporterVersion = "1.10.0";
    // 1.9.0 times the speaker cues with a cycle-exact XT model: loops, write paths and the port restores.
    private const string CycleXtSpeakerImporterVersion = "1.9.0";
    // 1.8.0 adds SPACE's lift-off, countdown separator and shield-drained lines to the space rules.
    private const string SpaceTextImporterVersion = "1.8.0";
    // 1.7.0 times the byte delay loops of the speaker cues at IBM XT pace; earlier versions used the 8086 table.
    private const string XtSpeakerImporterVersion = "1.7.0";
    private const string TitleImporterVersion = "1.6.0";
    private const string DungeonImporterVersion = "1.5.0";
    private const string AudioImporterVersion = "1.4.0";
    private const string LegacyAudioImporterVersion = "1.3.0";
    private const string PackId = "dos-retail";
    private const string PackDirectory = "packs/" + PackId + "/";
    private const string PackPath = PackDirectory + "pack.json";
    private const int MzHeaderLength = 512;
    private const int MaxFileLength = 69858;
    private const string OverworldKey = "rule-table/base/overworld-map";
    private const string SettlementsKey = "rule-table/base/settlement-layouts";

    private static readonly FileLayout[] Inputs =
    [
        new("CASTLE.4", new Layout(Storage.CgaTitle, 320, 200)),
        new("CASTLE.16", new Layout(Storage.Tandy, 320, 200)),
        new("CGAFIGHT.BIN", new Layout(Storage.Cga, 24, 19, 7, 4)),
        new("CGAMOND.BIN", new Layout(Storage.Cga, 16, 16, 19)),
        new("CGASPACE.BIN", new Layout(Storage.Cga, 32, 19, 12, 4)),
        new("CGATILES.BIN", new Layout(Storage.Cga, 16, 16, 52)),
        new("CGATOWN.BIN", new Layout(Storage.Cga, 8, 8, 51)),
        new("EGAFIGHT.BIN", new Layout(Storage.Mask, 24, 19, 7, 8)),
        new("EGAMOND.BIN", new Layout(Storage.Ega, 16, 16, 19)),
        new("EGASPACE.BIN", new Layout(Storage.Mask, 32, 19, 12, 8)),
        new("EGATILES.BIN", new Layout(Storage.Ega, 16, 16, 52)),
        new("EGATOWN.BIN", new Layout(Storage.Ega, 8, 8, 51)),
        new("GEN.EXE", 20112),
        new("MAP.BIN", new MapLayout(OverworldKey, 168, 156, 1, Packed: true)),
        new("MONDAIN.EXE", 31650),
        new("NIF.BIN", new Layout(Storage.Mask, 320, 168)),
        new("OUT.EXE", MaxFileLength),
        new("SPACE.EXE", 39824),
        new("T1KFIGHT.BIN", new Layout(Storage.Tandy, 24, 19, 7, 2)),
        new("T1KMOND.BIN", new Layout(Storage.Tandy, 16, 16, 19)),
        new("T1KSPACE.BIN", new Layout(Storage.Tandy, 32, 19, 12, 2)),
        new("T1KTILES.BIN", new Layout(Storage.Tandy, 16, 16, 52)),
        new("T1KTOWN.BIN", new Layout(Storage.Tandy, 8, 8, 51)),
        new("TCD.BIN", new MapLayout(SettlementsKey, 38, 18, 10, Packed: false)),
        new("ULTIMA.EXE", 36880)
    ];

    private static readonly ResourceIndex[] MapIndex = Inputs.Where(file => file.Map is not null)
        .Select(file => new ResourceIndex(file.Map!.Key, file.ResourcePath)).ToArray();
    private static readonly ResourceIndex[] RuntimeIndex =
        [.. MapIndex, .. new[] { SurfaceKey, SurfaceTextKey, SpaceKey, ChamberKey, ChamberTextKey }
            .Select(key => new ResourceIndex(key, RuntimePath(key)))];
    private static readonly ResourceIndex[] ImageIndex = Inputs.Where(file => file.Image is not null)
        .Select(file => new ResourceIndex(file.ImageKey, file.ResourcePath)).ToArray();
    private static readonly ResourceIndex[] AudioIndex =
        [.. ImageIndex, new(Ultima1DosAudio.ResourceKey, Ultima1DosAudio.ResourcePath)];
    private static readonly ResourceIndex[] DungeonIndex =
        [.. AudioIndex, new(Ultima1DosDungeonArt.ResourceKey, Ultima1DosDungeonArt.ResourcePath)];
    private static readonly ResourceIndex[] PresentationIndex = [.. DungeonIndex, .. TitleIndex];

    private static readonly Index DosPack = new(PackId, PackPath);
    private static readonly Index DosSource = new("rules", SourcePath);
    private static readonly Index IigsPack = new(Ultima1IigsPresentation.PackId, Ultima1IigsPresentation.PackPath);
    private static readonly Index IigsSource = new(Ultima1IigsPresentation.PackId, Ultima1IigsPack.SourceManifestPath);

    /// <summary>
    /// Imports the DOS program directory, and with both Vitesse forks (<paramref name="iigsResourceFork"/> and the
    /// program file <paramref name="iigsProgram"/>) the Apple IIGS presentation pack.
    /// </summary>
    public static void Import(string inputDirectory, string moduleDirectory, string? iigsResourceFork = null,
        string? iigsProgram = null)
    {
        RequireBothForks(iigsResourceFork, iigsProgram);
        var originals = ReadInputs(inputDirectory);
        var output = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var blocks = new List<Block>(Inputs.Length);
        var inputs = new List<Input>(Inputs.Length);
        foreach (var file in Inputs)
        {
            var (name, bytes) = originals[file.Id];
            if (file.Map is { } map)
            {
                output.Add(file.ResourcePath, Json(map.Decode(bytes)));
            }
            else if (file.Image is { } image)
            {
                output.Add(file.ResourcePath, Json(file.DescribeImage(image)));
                output.Add(file.PixelsPath, image.Decode(bytes));
                if (image.Storage == Storage.CgaTitle)
                    output.Add(file.MetadataPath, Json(new CgaPadding(bytes[8000..8192], bytes[16192..])));
            }
            else
            {
                output.Add(file.MetadataPath, Json(DosMzHeader.Decode(bytes, MzHeaderLength)));
                output.Add(file.LoadImagePath, bytes[MzHeaderLength..]);
            }
            inputs.Add(new(name, file.Id));
            blocks.Add(new(file.Id, bytes.Length, Sha256(bytes), file.Parts()));
        }

        foreach (var (path, bytes) in ReadRuntimeResources(originals))
            output.Add(path, bytes);
        output.Add(Ultima1DosAudio.ResourcePath, Json(ReadDosAudio(originals, Ultima1DosSpeakerTiming.IbmXt)));
        output.Add(Ultima1DosDungeonArt.ResourcePath, Json(ReadDungeonView(originals)));
        foreach (var (path, bytes) in ReadTitle(originals))
            output.Add(path, bytes);
        output.Add(SourcePath, Json(new SourceManifest("dos", Release, Adapter, FlightLinesImporterVersion,
            inputs.ToArray(), blocks.ToArray())));
        output.Add(PackPath, Json(new PackManifest("rules", PresentationIndex, [])));
        if (iigsResourceFork is not null)
            Ultima1IigsPack.Export(iigsResourceFork, iigsProgram!, output);
        output.Add(ManifestPath, Json(new ModuleManifest(1, Profile, "ultima1", Profile, "en",
            RuntimeIndex, iigsResourceFork is null ? [DosPack] : [DosPack, IigsPack],
            iigsResourceFork is null ? [DosSource] : [DosSource, IigsSource],
            iigsResourceFork is null ? null : IigsPack.Id)));
        new RetailModuleFiles(moduleDirectory).Write(output);
    }

    /// <summary>Rebuilds each original file, indexed by its source block ID.</summary>
    public static IReadOnlyDictionary<string, byte[]> Rebuild(string moduleDirectory)
    {
        var files = new RetailModuleFiles(moduleDirectory);
        var source = ReadModule(files, out _, out _, out var hasIigs, out _);
        var rebuilt = Rebuild(files, source);
        if (hasIigs)
        {
            foreach (var (block, bytes) in Ultima1IigsPack.Rebuild(files))
                rebuilt.Add(block, bytes);
        }
        return rebuilt;
    }

    public static IReadOnlyList<BlockVerification> Verify(string inputDirectory, string moduleDirectory,
        string? iigsResourceFork = null, string? iigsProgram = null)
    {
        RequireBothForks(iigsResourceFork, iigsProgram);
        var originals = ReadInputs(inputDirectory);
        var files = new RetailModuleFiles(moduleDirectory);
        var source = ReadModule(files, out var hasRuntimeResources, out var hasAudio, out var hasIigs, out var hasTitle);
        var hasDungeon = HasDungeon(source.ImporterVersion);
        if (hasIigs && iigsResourceFork is null)
            throw new InvalidDataException("Supply the Vitesse resource fork and program file used to create this module.");
        if (!hasIigs && iigsResourceFork is not null)
            throw new InvalidDataException("The module does not contain an Apple IIGS presentation pack.");
        var rebuilt = Rebuild(files, source);
        var results = new List<BlockVerification>(Inputs.Length);
        foreach (var block in source.Blocks)
        {
            var original = originals[block.Id].Bytes;
            var bytes = rebuilt[block.Id];
            if (!original.AsSpan().SequenceEqual(bytes))
            {
                var offset = 0;
                while (original[offset] == bytes[offset])
                    offset++;
                throw new InvalidDataException($"Source set 'rules', block '{block.Id}' differs at byte offset {offset}.");
            }
            if (Sha256(bytes) != block.Sha256)
                throw new InvalidDataException($"Source set 'rules', block '{block.Id}' has an incorrect SHA-256.");
            results.Add(new(block.Id, bytes.Length, block.Parts.Any(part => part.Kind == "raw")));
        }
        if (hasRuntimeResources)
        {
            foreach (var (path, bytes) in ReadRuntimeResources(originals, includeKillText: source.ImporterVersion != "1.1.0",
                includeSpaceText: HasSpaceText(source.ImporterVersion),
                includeFlightLines: HasFlightLines(source.ImporterVersion)))
            {
                using var expected = JsonDocument.Parse(bytes);
                if (!JsonElement.DeepEquals(expected.RootElement, files.ReadJson<JsonElement>(path)))
                    throw new InvalidDataException($"Ultima I runtime resource '{path}' differs from the DOS input files.");
            }
        }
        // Importer 1.3.0 cues are superseded; reimport to replace them. 1.4.0 to 1.6.0 verify against the 8086 timing
        // they were made with, and keep playing at that pace until the files are imported again.
        if (hasAudio && SpeakerTiming(source.ImporterVersion) is { } timing &&
            !JsonElement.DeepEquals(JsonValue(ReadDosAudio(originals, timing)),
                files.ReadJson<JsonElement>(Ultima1DosAudio.ResourcePath)))
            throw new InvalidDataException("Ultima I DOS speaker cues differ from the DOS input files.");
        if (hasDungeon && !JsonElement.DeepEquals(JsonValue(ReadDungeonView(originals)),
                files.ReadJson<JsonElement>(Ultima1DosDungeonArt.ResourcePath)))
            throw new InvalidDataException("The Ultima I DOS dungeon view tables differ from the DOS input files.");
        if (hasTitle)
            VerifyTitle(originals, files);
        if (iigsResourceFork is not null)
        {
            foreach (var (block, length) in Ultima1IigsPack.Verify(iigsResourceFork, iigsProgram!, files))
                results.Add(new(block, length, true) { SourceSet = IigsSource.Id });
        }
        return results;
    }

    private static void RequireBothForks(string? resourceFork, string? program)
    {
        if ((resourceFork is null) != (program is null))
            throw new ArgumentException("The Apple IIGS pack needs both the Vitesse resource fork and its program file.");
    }

    private static bool HasAudio(string version) =>
        version is FlightLinesImporterVersion or CycleXtSpeakerImporterVersion or SpaceTextImporterVersion or
            XtSpeakerImporterVersion or TitleImporterVersion or DungeonImporterVersion or AudioImporterVersion or
            LegacyAudioImporterVersion;

    private static bool HasDungeon(string version) =>
        version is FlightLinesImporterVersion or CycleXtSpeakerImporterVersion or SpaceTextImporterVersion or
            XtSpeakerImporterVersion or TitleImporterVersion or DungeonImporterVersion;

    private static bool HasTitle(string version) =>
        version is FlightLinesImporterVersion or CycleXtSpeakerImporterVersion or SpaceTextImporterVersion or
            XtSpeakerImporterVersion or TitleImporterVersion;

    /// <summary>Whether a module's space rules carry SPACE's message lines (importer 1.8.0 on).</summary>
    internal static bool HasSpaceText(string version) =>
        version is FlightLinesImporterVersion or CycleXtSpeakerImporterVersion or SpaceTextImporterVersion;

    /// <summary>Whether a module's space text carries SPACE's command and event lines (importer 1.10.0 on).</summary>
    internal static bool HasFlightLines(string version) => version is FlightLinesImporterVersion;

    /// <summary>The machine timing a module's speaker cues were made with; null for the superseded 1.3.0 cues.</summary>
    internal static Ultima1DosSpeakerTiming? SpeakerTiming(string version) => version switch
    {
        FlightLinesImporterVersion or CycleXtSpeakerImporterVersion => Ultima1DosSpeakerTiming.IbmXt,
        SpaceTextImporterVersion or XtSpeakerImporterVersion => Ultima1DosSpeakerTiming.IbmXt86Box,
        TitleImporterVersion or DungeonImporterVersion or AudioImporterVersion => Ultima1DosSpeakerTiming.Intel8086,
        _ => null
    };

    private static Ultima1DosAudio ReadDosAudio(Dictionary<string, (string Name, byte[] Bytes)> originals,
        Ultima1DosSpeakerTiming timing)
    {
        return Ultima1DosSpeaker.Decode(Image("gen-exe"), Image("out-exe"), Image("space-exe"), Image("mondain-exe"),
            timing);

        ReadOnlySpan<byte> Image(string block) => originals[block].Bytes.AsSpan(MzHeaderLength);
    }

    private static Ultima1DosDungeonArt ReadDungeonView(Dictionary<string, (string Name, byte[] Bytes)> originals) =>
        Ultima1DosDungeonLines.Decode(originals["out-exe"].Bytes.AsSpan(MzHeaderLength));

    private static Dictionary<string, byte[]> ReadRuntimeResources(
        Dictionary<string, (string Name, byte[] Bytes)> originals, bool includeKillText = true,
        bool includeSpaceText = true, bool includeFlightLines = true)
    {
        var surface = Ultima1DosLayout.Decode(Image("out-exe"));
        var decoded = Ultima1DosSpaceLayout.Decode(Image("space-exe"));
        var space = !includeSpaceText ? decoded with { Text = null }
            : includeFlightLines ? decoded : decoded with { Text = decoded.Text! with { Lines = null } };
        var chamber = Ultima1DosMondainLayout.Decode(Image("mondain-exe"));
        var chamberText = includeKillText ? chamber.Text : chamber.Text with { KillStrengthened = null };
        return new(StringComparer.Ordinal)
        {
            [RuntimePath(SurfaceKey)] = Json(surface.Tables),
            [RuntimePath(SurfaceTextKey)] = Json(surface.Text),
            [RuntimePath(SpaceKey)] = Json(space),
            [RuntimePath(ChamberKey)] = Json(chamber.Tables),
            [RuntimePath(ChamberTextKey)] = Json(chamberText)
        };

        ReadOnlySpan<byte> Image(string block) => originals[block].Bytes.AsSpan(MzHeaderLength);
    }

    private static string RuntimePath(string key) => $"data/{key}.json";

    private static Dictionary<string, byte[]> Rebuild(RetailModuleFiles files, SourceManifest source)
    {
        var layouts = Inputs.ToDictionary(file => file.Id, StringComparer.Ordinal);
        return RetailReconstruction.Build(files, source, MaxFileLength, Encode);

        void Encode(Block block, Part part, Span<byte> destination)
        {
            var layout = layouts[block.Id];
            if (layout.Map is { } map)
            {
                map.Encode(files.ReadJson<MapData>(layout.ResourcePath), destination);
            }
            else if (layout.Image is { } image)
            {
                if (files.ReadJson<ImageData>(layout.ResourcePath) != layout.DescribeImage(image))
                    throw new InvalidDataException($"Unexpected image layout for block '{block.Id}'.");
                using var data = files.Open(layout.PixelsPath);
                if (data.Length != image.PixelCount)
                    throw new InvalidDataException($"Incorrect pixel data length for block '{block.Id}'.");
                var pixels = new byte[image.PixelCount];
                data.ReadExactly(pixels);
                image.Encode(pixels, destination);
                if (image.Storage == Storage.CgaTitle)
                {
                    var padding = files.ReadJson<CgaPadding>(layout.MetadataPath);
                    if (padding.Even.Length != 192 || padding.Odd.Length != 192)
                        throw new InvalidDataException($"Incorrect CGA bank padding for block '{block.Id}'.");
                    padding.Even.CopyTo(destination[8000..8192]);
                    padding.Odd.CopyTo(destination[16192..]);
                }
            }
            else
            {
                files.ReadJson<DosMzHeader>(layout.MetadataPath).Encode(destination, block.Length);
            }
        }
    }

    private static SourceManifest ReadModule(RetailModuleFiles files, out bool hasRuntimeResources, out bool hasAudio,
        out bool hasIigs, out bool hasTitle)
    {
        var module = files.ReadJson<ModuleManifest>(ManifestPath);
        hasRuntimeResources = module.Resources.SequenceEqual(RuntimeIndex);
        hasIigs = module.PresentationPacks.SequenceEqual([DosPack, IigsPack]);
        if (module.FormatVersion != 1 || module.Id != Profile || module.RulesProfile != Profile ||
            module.Game != "ultima1" || module.DefaultLocale != "en" ||
            (!hasRuntimeResources && !module.Resources.SequenceEqual(MapIndex)) ||
            (hasIigs
                ? !hasRuntimeResources || !module.SourceSets.SequenceEqual([DosSource, IigsSource]) ||
                    module.DefaultPresentationPack != IigsPack.Id
                : !module.SourceSets.SequenceEqual([DosSource]) || !module.PresentationPacks.SequenceEqual([DosPack]) ||
                    module.DefaultPresentationPack is not null))
            throw new InvalidDataException("Expected a version 1 Ultima I DOS retail module.");

        var pack = files.ReadJson<PackManifest>(PackPath);
        hasTitle = pack.Resources.SequenceEqual(PresentationIndex);
        var hasDungeon = hasTitle || pack.Resources.SequenceEqual(DungeonIndex);
        hasAudio = hasDungeon || pack.Resources.SequenceEqual(AudioIndex);
        if (pack.SourceSet != "rules" || (!hasAudio && !pack.Resources.SequenceEqual(ImageIndex)) || pack.Bindings.Count != 0)
            throw new InvalidDataException("Unexpected Ultima I DOS presentation inventory.");

        var source = files.ReadJson<SourceManifest>(SourcePath);
        if (source.Platform != "dos" || source.Release != Release || source.Adapter != Adapter ||
            source.Inputs.Length != Inputs.Length || source.Blocks.Length != Inputs.Length)
            throw new InvalidDataException("Expected the 1987 Ultima I DOS retail source set.");
        if (!hasRuntimeResources && source.ImporterVersion != "1.0.0")
            throw new InvalidDataException("The Ultima I DOS module is missing its runtime resource index.");
        if (HasAudio(source.ImporterVersion) != hasAudio)
            throw new InvalidDataException("The Ultima I DOS speaker cues do not match the importer version.");
        if (HasDungeon(source.ImporterVersion) != hasDungeon)
            throw new InvalidDataException("The Ultima I DOS dungeon view does not match the importer version.");
        if (HasTitle(source.ImporterVersion) != hasTitle)
            throw new InvalidDataException("The Ultima I DOS title art does not match the importer version.");

        for (var i = 0; i < Inputs.Length; i++)
        {
            var layout = Inputs[i];
            var input = source.Inputs[i];
            var block = source.Blocks[i];
            if (input.Block != layout.Id || !input.Name.Equals(layout.Name, StringComparison.OrdinalIgnoreCase) ||
                block.Id != layout.Id || block.Length != layout.Length ||
                !JsonElement.DeepEquals(JsonValue(block.Parts), JsonValue(layout.Parts())))
                throw new InvalidDataException($"Incorrect file or reconstruction recipe for '{layout.Name}'.");
        }
        return source;
    }

    /// <summary>Refuses a folder without the 25 files of the retail program.</summary>
    internal static void Check(string directory) => ReadInputs(directory);

    private static Dictionary<string, (string Name, byte[] Bytes)> ReadInputs(string directory)
    {
        var paths = Directory.EnumerateFiles(directory).ToLookup(path => Path.GetFileName(path),
            StringComparer.OrdinalIgnoreCase);
        var originals = new Dictionary<string, (string Name, byte[] Bytes)>(StringComparer.Ordinal);
        foreach (var layout in Inputs)
        {
            var matches = paths[layout.Name].ToArray();
            if (matches.Length != 1)
                throw new InvalidDataException($"Expected exactly one '{layout.Name}' in the DOS program directory.");

            using var input = File.OpenRead(matches[0]);
            if (input.Length != layout.Length)
                throw new InvalidDataException($"'{layout.Name}' must contain {layout.Length} bytes.");
            var bytes = new byte[layout.Length];
            input.ReadExactly(bytes);
            originals.Add(layout.Id, (Path.GetFileName(matches[0]), bytes));
        }
        return originals;
    }

    private static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    public sealed record BlockVerification(string Id, int Length, bool ContainsOpaqueRanges)
    {
        public string SourceSet { get; init; } = "rules";
    }

    private sealed record CgaPadding(byte[] Even, byte[] Odd);
    private sealed record PackManifest(string SourceSet, ResourceIndex[] Resources, Dictionary<string, string> Bindings);
    private sealed record ImageData(string Encoding, int Width, int Height, int Frames, int Variants, string Data);
    internal sealed record MapData(int Width, int Height, int Count, int[] Tiles);

    private sealed record FileLayout(string Name, int Length, MapLayout? Map = null, Layout? Image = null)
    {
        internal FileLayout(string name, MapLayout map) : this(name, map.Length, Map: map) { }
        internal FileLayout(string name, Layout image) : this(name, image.Length, Image: image) { }

        internal string Id => Name.ToLowerInvariant().Replace('.', '-');
        internal string ImageKey => $"image/dos/{Id}";
        internal string ResourcePath => Map is { } map ? $"data/{map.Key}.json" : $"{PackDirectory}{Id}.json";
        internal string PixelsPath => $"{PackDirectory}{Id}.bin";
        internal string MetadataPath => $"{SourceDirectory}{Id}.json";
        internal string LoadImagePath => $"{SourceDirectory}{Id}-load-image.bin";

        internal ImageData DescribeImage(Layout image) =>
            new(image.Encoding, image.Width, image.Height, image.Frames, image.Variants, PixelsPath);

        internal Part[] Parts() => (Map, Image) switch
        {
            ({ } map, _) => [new("encode", Length, Codec: "dos-map", Scope: "module", Resources: [map.Key], Blocks: [])],
            (_, { } image) => [new("encode", Length, Codec: "dos-bitmap", Scope: PackId, Resources: [ImageKey],
                Blocks: [], Metadata: image.Storage == Storage.CgaTitle ? MetadataPath : null)],
            _ => [new("encode", MzHeaderLength, Codec: "dos-mz-header", Scope: "module", Resources: [], Blocks: [],
                Metadata: MetadataPath), new("raw", Length - MzHeaderLength, Path: LoadImagePath)]
        };
    }

    internal sealed record MapLayout(string Key, int Width, int Height, int Count, bool Packed)
    {
        private int CellCount => Width * Height * Count;
        internal int Length => Packed ? CellCount / 2 : CellCount;

        internal MapData Decode(ReadOnlySpan<byte> bytes)
        {
            var tiles = new int[CellCount];
            for (var i = 0; i < tiles.Length; i++)
                tiles[i] = Packed ? (bytes[i / 2] >> Shift(i)) & 15 : bytes[ColumnIndex(i)];
            return new(Width, Height, Count, tiles);
        }

        internal void Encode(MapData data, Span<byte> bytes)
        {
            if (data.Width != Width || data.Height != Height || data.Count != Count || data.Tiles.Length != CellCount)
                throw new InvalidDataException($"Incorrect grid dimensions for '{Key}'.");

            var maxTile = Packed ? 15 : 255;
            bytes.Clear();
            for (var i = 0; i < data.Tiles.Length; i++)
            {
                var tile = data.Tiles[i];
                if (tile < 0 || tile > maxTile)
                    throw new InvalidDataException($"Invalid tile value {tile} at cell {i} in '{Key}'.");
                if (Packed)
                    bytes[i / 2] |= (byte)(tile << Shift(i));
                else
                    bytes[ColumnIndex(i)] = (byte)tile;
            }
        }

        private int ColumnIndex(int rowIndex)
        {
            var size = Width * Height;
            return rowIndex / size * size + rowIndex % Width * Height + rowIndex % size / Width;
        }

        private static int Shift(int index) => (1 - (index & 1)) * 4;
    }
}
