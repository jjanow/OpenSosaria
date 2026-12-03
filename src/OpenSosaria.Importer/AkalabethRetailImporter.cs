using System.Text.Json;
using OpenSosaria.Data;
using static OpenSosaria.Importer.RetailModuleFiles;

namespace OpenSosaria.Importer;

/// <summary>Imports and checks the original retail Apple II release of Akalabeth.</summary>
public static class AkalabethRetailImporter
{
    private const string Profile = "akalabeth-apple2-retail";
    private const string Adapter = "akalabeth-apple2-retail-d13-v1";
    private const string Release = "california-pacific-1980-retail";
    private const string DiskId = "d13";

    public static void Import(string inputPath, string moduleDirectory)
    {
        var disk = AkalabethRetailDisk.Read(inputPath);
        var resources = new AkalabethRetailResources(disk);
        var output = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var resourceIndex = resources.Documents.OrderBy(resource => resource.Key, StringComparer.Ordinal)
            .Select(resource =>
            {
                var path = $"data/{resource.Key}.json";
                output.Add(path, Json(resource.Value));
                return new ResourceIndex(resource.Key, path);
            }).ToArray();

        var titleRecipes = AkalabethTitlePack.Export(disk, output);
        var blocks = new List<Block>();
        var physicalSpans = new List<(string Id, AkalabethRetailDisk.PayloadSpan Span)>();
        foreach (var (id, file) in disk.Files)
        {
            if (titleRecipes.TryGetValue(id, out var titleRecipe))
            {
                blocks.Add(new(id, file.Bytes.Length, AkalabethRetailDisk.Sha256(file.Bytes), [titleRecipe]));
            }
            else
            {
                var recipe = new Recipe(output, id, file.Bytes);
                if (resources.Fields.TryGetValue(id, out var fields))
                {
                    foreach (var field in fields.OrderBy(field => field.Range.Offset))
                        recipe.Encode(field);
                }
                blocks.Add(recipe.Finish());
            }
            physicalSpans.AddRange(file.Spans.Select(span => (id, span)));
        }

        var diskRecipe = new Recipe(output, DiskId, disk.Image);
        foreach (var (id, span) in physicalSpans.OrderBy(mapping => mapping.Span.DiskOffset))
            diskRecipe.Copy(span.DiskOffset, span.Length, id, span.PayloadOffset);
        blocks.Insert(0, diskRecipe.Finish());

        output.Add(SourcePath, Json(new SourceManifest("apple2", Release, Adapter, "1.3.0",
            [new(Path.GetFileName(inputPath), DiskId)], blocks.ToArray(), DescribeSource(disk))));
        output.Add(ManifestPath, Json(new ModuleManifest(1, Profile, "akalabeth", Profile, "en",
            resourceIndex, [new(AkalabethTitlePack.Id, AkalabethTitlePack.Manifest)], [new("rules", SourcePath)],
            AkalabethTitlePack.Id)));

        new RetailModuleFiles(moduleDirectory).Write(output);
    }

    /// <summary>Rebuilds the image and extracted payloads from a module's resources and opaque ranges.</summary>
    public static IReadOnlyDictionary<string, byte[]> Rebuild(string moduleDirectory)
    {
        var module = new RetailModuleFiles(moduleDirectory);
        var (source, resources, titleImages, _, _) = ReadModule(module);
        return RetailReconstruction.Build(module, source, resources, titleImages);
    }

    /// <summary>Checks every reconstructed block against the specified original image and recorded hashes.</summary>
    public static IReadOnlyList<BlockVerification> Verify(string inputPath, string moduleDirectory)
    {
        var disk = AkalabethRetailDisk.Read(inputPath);
        var module = new RetailModuleFiles(moduleDirectory);
        var (source, resources, titleImages, dungeon, overworld) = ReadModule(module);
        if (source.Extensions is not JsonElement extensions || !JsonElement.DeepEquals(extensions, DescribeSource(disk)))
            throw new InvalidDataException("Source set 'rules' has incorrect DOS catalog or payload provenance.");

        var originals = disk.Files.ToDictionary(file => file.Key, file => file.Value.Bytes, StringComparer.Ordinal);
        originals.Add(DiskId, disk.Image);
        if (!originals.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(source.Blocks.Select(block => block.Id)))
            throw new InvalidDataException("Source set 'rules' has an incorrect retail block inventory.");

        if (dungeon is not null)
            AkalabethDungeonMasks.Verify(disk, dungeon);
        if (overworld is not null && !overworld.Matches(AkalabethOverworldMasks.Extract(disk)))
            throw new InvalidDataException("Apple II overworld masks differ from the source image.");

        var rebuilt = RetailReconstruction.Build(module, source, resources, titleImages);
        var results = new List<BlockVerification>();
        foreach (var block in source.Blocks.OrderBy(block => block.Id == DiskId))
        {
            var original = originals[block.Id];
            var bytes = rebuilt[block.Id];
            if (!original.AsSpan().SequenceEqual(bytes))
            {
                var offset = 0;
                while (offset < original.Length && offset < bytes.Length && original[offset] == bytes[offset])
                    offset++;
                throw new InvalidDataException($"Source set 'rules', block '{block.Id}' differs at byte offset {offset}.");
            }
            if (AkalabethRetailDisk.Sha256(bytes) != block.Sha256)
                throw new InvalidDataException($"Source set 'rules', block '{block.Id}' has an incorrect SHA-256.");
            var opaque = block.Parts.Any(part => part.Kind == "raw" || part.Codec == AkalabethTitlePack.Codec) ||
                block.Id == DiskId && results.Any(result => result.ContainsOpaqueRanges);
            results.Add(new(block.Id, bytes.Length, opaque));
        }
        return results;
    }

    private static (SourceManifest Source, Dictionary<string, JsonElement> Resources,
        Dictionary<string, byte[]> TitleImages, Apple2DungeonArt? Dungeon, Apple2OverworldArt? Overworld)
        ReadModule(RetailModuleFiles files)
    {
        using var manifest = files.Open(ManifestPath);
        var profile = ModuleRules.Read(manifest);
        manifest.Position = 0;
        var layout = DecodeJson<ModuleManifest>(manifest);
        if (profile.Id != Profile || layout.Id != Profile || layout.DefaultLocale != "en" ||
            layout.SourceSets is not [{ Id: "rules", Path: SourcePath }])
        {
            throw new InvalidDataException("Expected a retail Akalabeth module with a rules source set.");
        }

        var paths = new HashSet<string>(StringComparer.Ordinal) { ManifestPath, SourcePath };
        foreach (var path in layout.Resources.Select(resource => resource.Path)
            .Concat(layout.PresentationPacks.Select(pack => pack.Path)))
        {
            ModulePaths.Validate(path);
            if (!paths.Add(path))
                throw new InvalidDataException($"Duplicate module index path '{path}'.");
        }

        var source = files.ReadJson<SourceManifest>(SourcePath);
        if (source.Adapter != Adapter)
            throw new InvalidDataException($"Unknown Akalabeth source adapter '{source.Adapter}'.");
        if (source.Platform != "apple2" || source.Release != Release)
            throw new InvalidDataException("Expected the 1980 California Pacific Apple II retail source set.");
        if (source.Inputs is not [{ Block: DiskId, Name.Length: > 0 }])
            throw new InvalidDataException("Expected one retail D13 input in the rules source set.");

        var resources = layout.Resources.ToDictionary(resource => resource.Key,
            resource => files.ReadJson<JsonElement>(resource.Path), StringComparer.Ordinal);
        RetailReconstruction.ValidateReferences(resources);
        var packs = layout.PresentationPacks.ToDictionary(pack => pack.Id, StringComparer.Ordinal);
        if (layout.DefaultPresentationPack is { } defaultPack && !packs.ContainsKey(defaultPack))
            throw new InvalidDataException($"Missing default presentation pack '{defaultPack}'.");
        var (titleImages, dungeon, overworld) = packs.TryGetValue(AkalabethTitlePack.Id, out var apple2)
            ? AkalabethTitlePack.Read(files, apple2.Path, paths)
            : (new Dictionary<string, byte[]>(StringComparer.Ordinal), null, null);
        return (source, resources, titleImages, dungeon, overworld);
    }

    private static JsonElement DescribeSource(AkalabethRetailDisk disk) => JsonValue(new
    {
        akalabethRetail = new
        {
            catalog = disk.Catalog,
            payloads = disk.Files.Select(file => new
            {
                id = file.Key,
                headerLength = file.Value.HeaderLength,
                loadAddress = file.Value.LoadAddress,
                spans = file.Value.Spans
            })
        }
    });

    public sealed record BlockVerification(string Id, int Length, bool ContainsOpaqueRanges);

    private sealed class Recipe(Dictionary<string, byte[]> files, string id, byte[] original)
    {
        private readonly List<Part> parts = [];
        private int cursor;

        public void Encode(AkalabethRetailResources.Field field)
        {
            var (offset, length) = field.Range;
            AddGap(offset);
            var metadata = NewPath("json");
            files.Add(metadata, Json(field.Location));
            parts.Add(new("encode", length, Codec: field.Codec, Scope: "module",
                Resources: [field.Resource], Blocks: [], Metadata: metadata));
            cursor += length;
        }

        public void Copy(int offset, int length, string block, int blockOffset)
        {
            AddGap(offset);
            parts.Add(new("copy", length, Block: block, Offset: blockOffset));
            cursor += length;
        }

        public Block Finish()
        {
            AddGap(original.Length);
            return new(id, original.Length, AkalabethRetailDisk.Sha256(original), parts.ToArray());
        }

        private void AddGap(int end)
        {
            if (end < cursor || end > original.Length)
                throw new InvalidDataException($"Overlapping or out-of-bounds source fields in block '{id}'.");
            if (end == cursor)
                return;

            var path = NewPath("bin");
            files.Add(path, original.AsSpan(cursor, end - cursor).ToArray());
            parts.Add(new("raw", end - cursor, Path: path));
            cursor = end;
        }

        private string NewPath(string extension) =>
            $"{SourceDirectory}{id}/{parts.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)}.{extension}";
    }
}
