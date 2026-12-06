using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

public sealed record Ultima1IndexedArt(int Width, int Height, int Frames, ReadOnlyMemory<byte> Pixels);

/// <summary>The title, map and ending art imported from the player's DOS files.</summary>
public sealed record Ultima1DosArt(Ultima1IndexedArt Castle, Ultima1IndexedArt Overworld, Ultima1IndexedArt Settlement,
    Ultima1IndexedArt Chamber, Ultima1IndexedArt Ending)
{
    private const string PackId = "dos-retail";
    private const string Prefix = "packs/" + PackId + "/";

    public static Ultima1DosArt Load(string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        using var file = ModulePaths.Open(root, "module.json");
        return ReadJson(file, "module", manifest =>
        {
            var packs = RequiredProperty(manifest, "presentationPacks", JsonValueKind.Array);
            var matches = packs.EnumerateArray().Where(pack => ReadString(pack, "id") == PackId).ToArray();
            if (matches.Length != 1)
                throw new InvalidDataException("Expected one Ultima I DOS presentation pack.");

            var path = RequirePackPath(ReadString(matches[0], "path"));
            using var packFile = ModulePaths.Open(root, path);
            return ReadJson(packFile, "presentation pack", pack =>
            {
                var resources = new ModuleResources(root, ReadResourceIndex(pack), Prefix);
                return new Ultima1DosArt(ReadArt("image/dos/castle-16", 320, 200, 1),
                    ReadArt("image/dos/egatiles-bin", 16, 16, 52), ReadArt("image/dos/egatown-bin", 8, 8, 51),
                    ReadArt("image/dos/egamond-bin", 16, 16, 19),
                    ReadArt(OpenSosaria.Core.Ultima1MondainEncounter.EndingImageResource, 320, 168, 1, mask: true));

                Ultima1IndexedArt ReadArt(string id, int width, int height, int frames, bool mask = false) =>
                    resources.Read(id, image =>
                    {
                        ValidateFields(image, "indexed image", "encoding", "width", "height", "frames", "variants", "data");
                        if (ReadString(image, "encoding") != (mask ? "mask8" : "indexed8") || !Is("width", width) ||
                            !Is("height", height) || !Is("frames", frames) || !Is("variants", 1))
                            throw new InvalidDataException($"Invalid indexed image dimensions or encoding for '{id}'.");

                        using var input = ModulePaths.Open(root, RequirePackPath(ReadString(image, "data")));
                        var pixels = new byte[width * height * frames];
                        if (input.Length != pixels.Length)
                            throw new InvalidDataException($"Invalid pixel count for '{id}'.");
                        input.ReadExactly(pixels);
                        if (pixels.Any(pixel => pixel > (mask ? 1 : 15)))
                            throw new InvalidDataException($"Invalid palette index in '{id}'.");
                        if (mask)
                            for (var i = 0; i < pixels.Length; i++)
                                pixels[i] *= 15;
                        return new Ultima1IndexedArt(width, height, frames, pixels);

                        bool Is(string name, int expected) =>
                            RequiredProperty(image, name, JsonValueKind.Number).TryGetInt32(out var value) && value == expected;
                    });
            });
        });
    }

    private static string RequirePackPath(string path) => path.StartsWith(Prefix, StringComparison.Ordinal)
        ? path : throw new InvalidDataException($"DOS artwork path must be under {Prefix}.");
}
