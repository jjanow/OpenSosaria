using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

/// <summary>Apple II high-resolution title plates in display order.</summary>
public sealed class Apple2TitlePack
{
    public const int BytesPerRow = 40;
    public const int Rows = 192;
    public const int PlateBytes = BytesPerRow * Rows;

    private Apple2TitlePack(byte[] initial, byte[] firstWipe, byte[] secondWipe, Apple2DungeonArt? dungeon)
    {
        Initial = initial;
        FirstWipe = firstWipe;
        SecondWipe = secondWipe;
        Dungeon = dungeon;
    }

    public ReadOnlyMemory<byte> Initial { get; }
    public ReadOnlyMemory<byte> FirstWipe { get; }
    public ReadOnlyMemory<byte> SecondWipe { get; }
    public Apple2DungeonArt? Dungeon { get; }

    public static Apple2TitlePack Load(string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        using var file = ModulePaths.Open(root, "module.json");
        return ReadJson(file, "module", manifest =>
        {
            ReadProfile(manifest, out _);
            var id = ReadString(manifest, "defaultPresentationPack");
            var matches = RequiredProperty(manifest, "presentationPacks", JsonValueKind.Array).EnumerateArray()
                .Where(entry => ReadString(entry, "id") == id).ToArray();
            if (!IsKeyComponent(id) || matches.Length != 1)
                throw new InvalidDataException($"Invalid default presentation pack '{id}'.");

            var prefix = $"packs/{id}/";
            var path = ReadString(matches[0], "path");
            RequirePackPath(path, prefix);
            using var pack = ModulePaths.Open(root, path);
            return ReadJson(pack, "presentation pack", data => ReadPack(root, prefix, data));
        });
    }

    private static Apple2TitlePack ReadPack(string root, string prefix, JsonElement pack)
    {
        var resources = new ModuleResources(root, ReadResourceIndex(pack), prefix);
        var bindings = RequiredProperty(pack, "bindings", JsonValueKind.Object);
        return new(ReadPlate("title-initial"), ReadPlate("title-wipe-first"), ReadPlate("title-wipe-second"),
            bindings.TryGetProperty("dungeon-geometry", out _) ? ReadDungeon() : null);

        Apple2DungeonArt ReadDungeon()
        {
            var key = ReadString(bindings, "dungeon-geometry");
            if (!key.StartsWith("dungeon-geometry/", StringComparison.Ordinal))
                throw new InvalidDataException("The dungeon-geometry slot must bind dungeon geometry.");
            return resources.Read(key, image =>
            {
                ValidateFields(image, "dungeon geometry", "encoding", "data");
                if (ReadString(image, "encoding") != Apple2DungeonArt.Encoding)
                    throw new InvalidDataException("Unsupported Apple II dungeon geometry encoding.");
                var path = ReadString(image, "data");
                RequirePackPath(path, prefix);
                using var data = ModulePaths.Open(root, path);
                return new Apple2DungeonArt(data);
            });
        }

        byte[] ReadPlate(string slot)
        {
            var key = ReadString(bindings, slot);
            if (!key.StartsWith("title-image/", StringComparison.Ordinal))
                throw new InvalidDataException($"Presentation slot '{slot}' must bind a title image.");
            return resources.Read(key, image =>
            {
                ValidateFields(image, "title image", "encoding", "data");
                if (ReadString(image, "encoding") != "apple2-hgr-scanlines")
                    throw new InvalidDataException($"Unsupported Apple II title encoding for '{slot}'.");
                var path = ReadString(image, "data");
                RequirePackPath(path, prefix);
                using var data = ModulePaths.Open(root, path);
                if (data.Length != PlateBytes)
                    throw new InvalidDataException($"Apple II title image '{slot}' must contain {PlateBytes} bytes.");
                var bytes = new byte[PlateBytes];
                data.ReadExactly(bytes);
                return bytes;
            });
        }
    }

    private static void RequirePackPath(string path, string prefix)
    {
        if (!path.StartsWith(prefix, StringComparison.Ordinal))
            throw new InvalidDataException($"Presentation path '{path}' must be under {prefix}.");
    }
}
