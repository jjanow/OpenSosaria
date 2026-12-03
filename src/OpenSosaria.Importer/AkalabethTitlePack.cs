using OpenSosaria.Data;
using static OpenSosaria.Importer.RetailModuleFiles;

namespace OpenSosaria.Importer;

internal static class AkalabethTitlePack
{
    internal const string Id = "apple2";
    internal const string DirectoryPath = "packs/" + Id + "/";
    internal const string Manifest = DirectoryPath + "pack.json";
    internal const string Codec = "apple2-hgr-scanlines";
    internal const int BytesPerRow = 40;
    internal const int Rows = 192;
    internal const int ImageBytes = BytesPerRow * Rows;
    private const int PageBytes = 0x2000;
    private const int LastRowEnd = 0x1ff8;

    private static readonly Plate[] Plates =
    [
        new("initial", "title-base"),
        new("wipe-first", "title-second"),
        new("wipe-second", "title-first")
    ];

    internal static Dictionary<string, Part> Export(AkalabethRetailDisk disk, Dictionary<string, byte[]> output)
    {
        var index = new List<ResourceIndex>();
        var bindings = new Dictionary<string, string>(StringComparer.Ordinal);
        var recipes = new Dictionary<string, Part>(StringComparer.Ordinal);
        foreach (var plate in Plates)
        {
            var resourcePath = $"{DirectoryPath}{plate.Key}.json";
            var dataPath = $"{DirectoryPath}{plate.Key}.bin";
            var metadata = $"{SourceDirectory}{plate.Block}/layout.json";
            var page = disk.Files[plate.Block].Bytes;
            var (scanlines, padding) = Decode(page);
            output.Add(resourcePath, Json(new Image(Codec, dataPath)));
            output.Add(dataPath, scanlines);
            output.Add(metadata, Json(new Layout(padding)));
            index.Add(new(plate.Key, resourcePath));
            bindings.Add(plate.Slot, plate.Key);
            recipes.Add(plate.Block, new("encode", page.Length, Codec: Codec, Scope: Id,
                Resources: [plate.Key], Blocks: [], Metadata: metadata));
        }

        const string dungeonResource = DirectoryPath + "dungeon-geometry.json";
        const string dungeonData = DirectoryPath + "dungeon-geometry.br";
        output.Add(dungeonResource, Json(new Image(Apple2DungeonArt.Encoding, dungeonData)));
        output.Add(dungeonData, AkalabethDungeonMasks.Compress(AkalabethDungeonMasks.Extract(disk)));
        index.Add(new(AkalabethDungeonMasks.Key, dungeonResource));
        bindings.Add(AkalabethDungeonMasks.Slot, AkalabethDungeonMasks.Key);
        output.Add(Manifest, Json(new PackManifest("rules", index.ToArray(), bindings)));
        return recipes;
    }

    internal static (Dictionary<string, byte[]> Images, Apple2DungeonArt? Dungeon) Read(
        RetailModuleFiles files, string manifest, HashSet<string> paths)
    {
        CheckPackPath(manifest);
        var pack = files.ReadJson<PackManifest>(manifest);
        var hasDungeon = pack.Bindings.ContainsKey(AkalabethDungeonMasks.Slot);
        var expectedCount = Plates.Length + (hasDungeon ? 1 : 0);
        if (pack.SourceSet != "rules" || pack.Resources.Length != expectedCount || pack.Bindings.Count != expectedCount)
            throw new InvalidDataException("The Akalabeth Apple II pack must bind all three title plates to the rules source set.");

        var images = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var plate in Plates)
        {
            var entries = pack.Resources.Where(resource => resource.Key == plate.Key).ToArray();
            if (entries is not [{ Path: var path }] || !pack.Bindings.TryGetValue(plate.Slot, out var key) || key != plate.Key)
                throw new InvalidDataException($"Invalid Apple II title binding '{plate.Slot}'.");

            AddPath(path);
            var image = files.ReadJson<Image>(path);
            if (image.Encoding != Codec)
                throw new InvalidDataException($"Unsupported title encoding '{image.Encoding}' for '{key}'.");
            AddPath(image.Data);
            using var data = files.Open(image.Data);
            if (data.Length != ImageBytes)
                throw new InvalidDataException($"Apple II title image '{key}' must contain {ImageBytes} bytes.");
            var scanlines = new byte[ImageBytes];
            data.ReadExactly(scanlines);
            images.Add(key, scanlines);
        }
        if (hasDungeon)
        {
            var entries = pack.Resources.Where(resource => resource.Key == AkalabethDungeonMasks.Key).ToArray();
            if (entries is not [{ Path: var path }] || pack.Bindings[AkalabethDungeonMasks.Slot] != AkalabethDungeonMasks.Key)
                throw new InvalidDataException("Invalid Apple II dungeon graphics binding.");
            AddPath(path);
            var image = files.ReadJson<Image>(path);
            if (image.Encoding != Apple2DungeonArt.Encoding)
                throw new InvalidDataException("Unsupported Apple II dungeon geometry encoding.");
            AddPath(image.Data);
            using var data = files.Open(image.Data);
            return (images, new Apple2DungeonArt(data));
        }
        return (images, null);

        void AddPath(string path)
        {
            CheckPackPath(path);
            if (!paths.Add(path))
                throw new InvalidDataException($"Duplicate module index path '{path}'.");
        }
    }

    internal static string? ResourceForBlock(string id) => Plates.FirstOrDefault(plate => plate.Block == id)?.Key;

    internal static (byte[] Scanlines, byte[] Padding) Decode(ReadOnlySpan<byte> page)
    {
        ValidatePageLength(page.Length);
        var scanlines = new byte[ImageBytes];
        for (var row = 0; row < Rows; row++)
            page.Slice(RowOffset(row), BytesPerRow).CopyTo(scanlines.AsSpan(row * BytesPerRow));

        var padding = new byte[page.Length - ImageBytes];
        var cursor = 0;
        foreach (var (offset, length) in PaddingRanges(page.Length))
        {
            page.Slice(offset, length).CopyTo(padding.AsSpan(cursor));
            cursor += length;
        }
        return (scanlines, padding);
    }

    internal static void Encode(ReadOnlySpan<byte> scanlines, ReadOnlySpan<byte> padding, Span<byte> page)
    {
        ValidatePageLength(page.Length);
        if (scanlines.Length != ImageBytes || padding.Length != page.Length - ImageBytes)
            throw new InvalidDataException("Incorrect scanline or padding length for an Apple II title page.");

        for (var row = 0; row < Rows; row++)
            scanlines.Slice(row * BytesPerRow, BytesPerRow).CopyTo(page[RowOffset(row)..]);

        var cursor = 0;
        foreach (var (offset, length) in PaddingRanges(page.Length))
        {
            padding.Slice(cursor, length).CopyTo(page[offset..]);
            cursor += length;
        }
    }

    private static int RowOffset(int row) =>
        (row % 8) * 0x400 + (row / 8 % 8) * 0x80 + (row / 64) * BytesPerRow;

    private static IEnumerable<(int Offset, int Length)> PaddingRanges(int pageLength)
    {
        const int groupSize = 0x80;
        const int displayBytes = 3 * BytesPerRow;
        for (var offset = displayBytes; offset < pageLength; offset += groupSize)
            yield return (offset, Math.Min(groupSize - displayBytes, pageLength - offset));
    }

    private static void ValidatePageLength(int length)
    {
        if (length is < LastRowEnd or > PageBytes)
            throw new InvalidDataException($"Invalid Apple II title page length {length}.");
    }

    private static void CheckPackPath(string path)
    {
        if (!path.StartsWith(DirectoryPath, StringComparison.Ordinal))
            throw new InvalidDataException($"Title resource path '{path}' must be inside the Apple II pack.");
    }

    internal sealed record Layout(byte[] Padding);
    private sealed record Image(string Encoding, string Data);
    private sealed record PackManifest(string SourceSet, ResourceIndex[] Resources, Dictionary<string, string> Bindings);
    private sealed record Plate(string Name, string Block)
    {
        public string Key => $"title-image/base/{Name}";
        public string Slot => $"title-{Name}";
    }
}
