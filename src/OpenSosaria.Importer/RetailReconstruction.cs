using System.Text.Json;
using static OpenSosaria.Importer.RetailModuleFiles;

namespace OpenSosaria.Importer;

internal static class RetailReconstruction
{
    internal delegate void EncodePart(Block block, Part part, Span<byte> destination);

    internal static Dictionary<string, byte[]> Build(RetailModuleFiles files, SourceManifest source,
        Dictionary<string, JsonElement> resources, Dictionary<string, byte[]> titleImages)
    {
        if (source.Blocks.Length != 12 || !source.Blocks.Any(block => block.Id == source.Inputs[0].Block))
            throw new InvalidDataException("Expected the D13 and eleven payloads in source set 'rules'.");

        return Build(files, source, AkalabethRetailDisk.ImageLength, Encode, Validate);

        void Validate(Block block)
        {
            var titleKey = AkalabethTitlePack.ResourceForBlock(block.Id);
            if (titleImages.Count > 0 && titleKey is not null &&
                block.Parts is not [{ Kind: "encode", Scope: AkalabethTitlePack.Id, Codec: AkalabethTitlePack.Codec }])
                throw new InvalidDataException($"Expected one Apple II title image recipe in block '{block.Id}'.");
        }

        void Encode(Block block, Part part, Span<byte> destination)
        {
            switch (part)
            {
                case { Scope: "module", Codec: { } codec, Resources: [var key], Blocks: [], Metadata: { } metadata }:
                    var location = files.ReadJson<AkalabethRetailResources.EncodingLocation>(SourceFile(metadata));
                    if (!resources.TryGetValue(key, out var resource))
                        throw new InvalidDataException($"Missing encoding resource '{key}' in block '{block.Id}'.");
                    var encoded = RetailCodecs.Encode(codec, resource, location.Pointer);
                    if (encoded.Length != part.Length)
                    {
                        throw new InvalidDataException(
                            $"Encoded '{key}{location.Pointer}' at Applesoft line {location.Line} in block '{block.Id}' " +
                            $"uses {encoded.Length} bytes. The original range requires {part.Length}.");
                    }
                    encoded.CopyTo(destination);
                    break;
                case { Scope: AkalabethTitlePack.Id, Codec: AkalabethTitlePack.Codec,
                    Resources: [var image], Blocks: [], Metadata: { } layout }:
                    if (image != AkalabethTitlePack.ResourceForBlock(block.Id) ||
                        !titleImages.TryGetValue(image, out var scanlines))
                        throw new InvalidDataException($"Invalid Apple II title image '{image}' in block '{block.Id}'.");
                    var padding = files.ReadJson<AkalabethTitlePack.Layout>(SourceFile(layout)).Padding;
                    AkalabethTitlePack.Encode(scanlines, padding, destination);
                    break;
                default:
                    throw new InvalidDataException($"Invalid '{part.Kind}' recipe in block '{block.Id}'.");
            }
        }
    }

    internal static Dictionary<string, byte[]> Build(RetailModuleFiles files, SourceManifest source,
        int maxBlockLength, EncodePart encode, Action<Block>? validate = null)
    {
        var recipes = new Dictionary<string, Block>(StringComparer.Ordinal);
        foreach (var block in source.Blocks)
        {
            if (block.Length < 0 || block.Length > maxBlockLength || !recipes.TryAdd(block.Id, block))
                throw new InvalidDataException($"Invalid or duplicate block '{block.Id}' in source set 'rules'.");
        }

        var active = new HashSet<string>(StringComparer.Ordinal);
        var rebuilt = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var block in source.Blocks)
            Rebuild(block.Id);
        return rebuilt;

        byte[] Rebuild(string id)
        {
            if (rebuilt.TryGetValue(id, out var completed))
                return completed;
            if (!recipes.TryGetValue(id, out var block))
                throw new InvalidDataException($"Missing block '{id}' in source set 'rules'.");
            if (!active.Add(id))
                throw new InvalidDataException($"Reconstruction dependency cycle at block '{id}' in source set 'rules'.");

            validate?.Invoke(block);
            var bytes = new byte[block.Length];
            var cursor = 0;
            foreach (var part in block.Parts)
            {
                if (part.Length <= 0 || part.Length > bytes.Length - cursor)
                    throw new InvalidDataException($"Invalid part length at byte offset {cursor} in block '{id}'.");

                var destination = bytes.AsSpan(cursor, part.Length);
                switch (part)
                {
                    case { Kind: "raw", Path: { } path }:
                        using (var file = files.Open(SourceFile(path)))
                        {
                            if (file.Length != part.Length)
                                throw new InvalidDataException($"Raw range '{path}' must contain {part.Length} bytes.");
                            file.ReadExactly(destination);
                        }
                        break;
                    case { Kind: "copy", Block: { } dependency, Offset: >= 0 and int offset }:
                        var data = Rebuild(dependency);
                        if (offset > data.Length - part.Length)
                            throw new InvalidDataException($"Copy range from block '{dependency}' is out of bounds in block '{id}'.");
                        data.AsSpan(offset, part.Length).CopyTo(destination);
                        break;
                    case { Kind: "encode" }:
                        encode(block, part, destination);
                        break;
                    default:
                        throw new InvalidDataException($"Invalid '{part.Kind}' recipe in block '{id}'.");
                }
                cursor += part.Length;
            }
            if (cursor != bytes.Length)
                throw new InvalidDataException($"Reconstructed length of block '{id}' is {cursor} instead of {bytes.Length}.");

            active.Remove(id);
            rebuilt.Add(id, bytes);
            return bytes;
        }
    }

    internal static void ValidateReferences(Dictionary<string, JsonElement> resources)
    {
        var attributes = Resource(AkalabethRetailResources.Character).GetProperty("attributeLabels");
        if (attributes.GetArrayLength() != 6)
            throw new InvalidDataException("Retail character creation requires six attribute labels.");
        foreach (var label in attributes.EnumerateArray())
            ValidateLabel(label);

        for (var slot = 1; slot <= 10; slot++)
            ValidateLabel(Resource(AkalabethRetailResources.Creature(slot)).GetProperty("name"));

        var offers = Resource(AkalabethRetailResources.Shop).GetProperty("offers");
        if (offers.GetArrayLength() != 6)
            throw new InvalidDataException("The retail shop requires six offers.");
        for (var slot = 0; slot < offers.GetArrayLength(); slot++)
        {
            var offer = offers[slot];
            var key = offer.GetProperty("item").GetString();
            if (key != AkalabethRetailResources.Item(slot))
                throw new InvalidDataException($"Invalid shop item '{key}' at retail slot {slot}.");
            if (offer.GetProperty("price").GetInt32() <= 0 || offer.GetProperty("quantity").GetInt32() <= 0)
                throw new InvalidDataException($"Shop item '{key}' must have a positive price and quantity.");
            ValidateLabel(Resource(key).GetProperty("name"));
        }

        JsonElement Resource(string key) => resources.TryGetValue(key, out var resource)
            ? resource
            : throw new InvalidDataException($"Missing module resource '{key}'.");

        void ValidateLabel(JsonElement label)
        {
            var table = label.GetProperty("table").GetString();
            var entry = label.GetProperty("entry").GetString();
            if (table is null || !table.StartsWith("string-table/", StringComparison.Ordinal) || entry is null ||
                !Resource(table).GetProperty("entries").TryGetProperty(entry, out _))
                throw new InvalidDataException($"Invalid label reference '{table}/{entry}'.");
        }
    }

    private static string SourceFile(string path) => path.StartsWith(SourceDirectory, StringComparison.Ordinal)
        ? path
        : throw new InvalidDataException($"Recipe path '{path}' must be inside the rules source set.");
}
