using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

/// <summary>Finds the optional FM Towns pack of an Ultima V module. See docs/re/ultima5/fmtowns-formats.md.</summary>
public static class Ultima5TownsPresentation
{
    public const string PackId = "fmtowns-fujitsu";
    internal const string PackDirectory = "packs/" + PackId + "/";
    internal const string PackPath = PackDirectory + "pack.json";
    internal const string SourcePath = "sources/" + PackId + "/source.json";

    /// <summary>Whether the module holds the pack.</summary>
    public static bool HasPack(string directory) => OpenPack(directory) is not null;

    internal const string ArtKey = "image/fmtowns/art";
    internal static string PictureKey(string name) => "image/fmtowns/" + name.ToLowerInvariant();

    /// <summary>The pack's graphics, or null when the module was imported without them. The pictures are read when they are wanted.</summary>
    public static (Ultima5TownsArt Art, Func<string, Ultima5TownsPicture> Picture)? LoadGraphics(string directory)
    {
        if (OpenPack(directory) is not { } resources || !resources.Contains(ArtKey))
            return null;
        var art = resources.Read(ArtKey, Deserialize<Ultima5TownsArt>);
        art.Validate();
        return (art, name =>
        {
            var picture = resources.Read(PictureKey(name), Deserialize<Ultima5TownsPicture>);
            picture.Validate(name);
            return picture;
        });
    }

    /// <summary>The pack's resources, or null when the module was imported without the disc.</summary>
    internal static ModuleResources? OpenPack(string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        using var manifest = ModulePaths.Open(root, "module.json");
        return ReadJson(manifest, "module", module =>
        {
            var indices = RequiredProperty(module, "presentationPacks", JsonValueKind.Array).EnumerateArray()
                .Where(pack => ReadString(pack, "id") == PackId).ToArray();
            if (indices.Length == 0)
                return null;
            if (indices.Length != 1 || ReadString(indices[0], "path") != PackPath || ReadProfile(module, out _).Id != Ultima5DosModule.Profile)
                throw new InvalidDataException("Invalid Ultima V FM Towns pack index.");
            using var packFile = ModulePaths.Open(root, PackPath);
            return ReadJson(packFile, "FM Towns pack", pack =>
            {
                ValidateFields(pack, "presentation pack", "sourceSet", "resources", "bindings");
                if (ReadString(pack, "sourceSet") != PackId)
                    throw new InvalidDataException("Invalid Ultima V FM Towns source set.");
                return new ModuleResources(root, ReadResourceIndex(pack), PackDirectory);
            });
        });
    }

    internal static T Deserialize<T>(JsonElement resource) => resource.Deserialize<T>(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    }) ?? throw new InvalidDataException("Missing FM Towns presentation resource.");
}
