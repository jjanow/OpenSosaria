using System.Text.Json;
using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>Loads the rules data and the art packs built from Origin's 1988 IBM DOS edition of Ultima V.</summary>
public sealed class Ultima5DosModule
{
    internal const string Profile = RulesProfile.Ultima5DosRetailId;
    internal const string PackPath = "packs/" + Ultima5DosFile.PackId + "/pack.json";
    internal const string CgaPackPath = "packs/" + Ultima5DosFile.CgaPackId + "/pack.json";
    internal const string TextKey = "string-table/base/ultima";
    internal const string TablesKey = "rule-table/base/ultima";
    internal const string LogoTurnsTable = "logo-turns";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };
    private readonly ModuleResources data;
    private readonly ModuleResources art;
    private readonly ModuleResources? cgaArt;

    private Ultima5DosModule(string root, Dictionary<string, JsonElement> resources, bool hasCga)
    {
        data = new(root, resources);
        art = Pack(root, Ultima5DosFile.PackId);
        cgaArt = hasCga ? Pack(root, Ultima5DosFile.CgaPackId) : null;
    }

    private static ModuleResources Pack(string root, string id)
    {
        using var pack = ModulePaths.Open(root, $"packs/{id}/pack.json");
        return ModuleRules.ReadJson(pack, "DOS pack", element =>
            new ModuleResources(root, ModuleRules.ReadResourceIndex(element), $"packs/{id}/"));
    }

    public static Ultima5DosModule Load(string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        using var manifest = ModulePaths.Open(root, "module.json");
        return ModuleRules.ReadJson(manifest, "module", element =>
        {
            var profile = ModuleRules.ReadProfile(element, out var resources);
            if (profile.Id != Profile)
                throw new InvalidDataException("The module does not hold the Origin IBM DOS edition of Ultima V.");
            var hasCga = ModuleRules.RequiredProperty(element, "presentationPacks", JsonValueKind.Array).EnumerateArray()
                .Any(pack => ModuleRules.ReadString(pack, "id") == Ultima5DosFile.CgaPackId);
            return new Ultima5DosModule(root, resources, hasCga);
        });
    }

    /// <summary>The program's strings that the rules use, by the names the importer gives them.</summary>
    public Ultima5Text Text() => new(Texts());
    /// <summary>The program's rule tables, by the names the importer gives them.</summary>
    public Ultima5Rules Rules() => new(Tables());
    internal Dictionary<string, string> Texts() => data.Read(TextKey, Deserialize<Dictionary<string, string>>);
    internal Dictionary<string, byte[]> Tables() => data.Read(TablesKey, Deserialize<Dictionary<string, byte[]>>);

    /// <summary>The bytes of a data file as the disk holds it, or null for art and for names the game has no file of.</summary>
    public byte[]? OriginalFile(string name)
    {
        if (Ultima5DosFiles.Find(name) is not { IsArt: false } file)
            return null;
        var fields = data.Read(file.Key, Deserialize<Dictionary<string, byte[]>>);
        return fields.Count == 1 && fields.TryGetValue(Ultima5DosFile.ContentField, out var content) && content is not null &&
            content.Length == (file.Length ?? content.Length) ? content : throw new InvalidDataException($"Invalid content for {name}.");
    }

    /// <summary>Whether the module holds the CGA's art.</summary>
    public bool HasCga => cgaArt is not null;

    /// <summary>The driver's list of how the lines of the opening logo turn.</summary>
    public byte[] LogoTurns() => Tables().TryGetValue(LogoTurnsTable, out var turns) && turns.Length == Ultima5DosFiles.LogoTurnsLength ? turns :
        throw new InvalidDataException("The module has no list of the logo's turns. Import the game again.");

    /// <summary>The same list from the player's EGA.DRV.</summary>
    public static byte[] ReadLogoTurns(ReadOnlySpan<byte> driver) => driver.Slice(Ultima5DosFiles.LogoTurnsStart, Ultima5DosFiles.LogoTurnsLength).ToArray();

    /// <summary>The 512 tiles of 16 by 16 palette indices, one after another. The caller may change them, as the driver does.</summary>
    public byte[] Tiles(bool isCga = false) => ReadArt(isCga ? "TILES.4" : "TILES.16")[0]!.Pixels;

    /// <summary>The pictures of a file such as STORY1.16, by its name for the EGA. One that the file leaves out is null.</summary>
    public Ultima5Picture?[] Pictures(string name, bool isCga = false) => ReadArt(isCga ? Path.ChangeExtension(name, ".4") : name);

    /// <summary>The pictures of one colour of a file, such as the letters of PROPORT.PCS.</summary>
    public Ultima5Picture[] Letters(string name) => [.. ReadArt(name).Select(picture => picture ??
        throw new InvalidDataException($"A letter of {name} is missing."))];

    /// <summary>The 128 characters of a font, 8 bytes each: a bit for each pixel, the leftmost the highest.</summary>
    public byte[] Font(bool isRunes) => ReadArt(isRunes ? "RUNES.CH" : "IBM.CH")[0]!.Pixels;

    private Ultima5Picture?[] ReadArt(string name)
    {
        var file = Array.Find([.. Ultima5DosFiles.All, .. Ultima5DosFiles.Cga], file => file.IsArt && file.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ??
            throw new ArgumentException($"Ultima V has no picture '{name}'.", nameof(name));
        return Pictures(file);
    }

    internal Ultima5Picture?[] Pictures(Ultima5DosFile file)
    {
        var source = !file.IsCga ? art : cgaArt ?? throw new InvalidDataException("The module has no CGA graphics. Import the game again.");
        var pictures = source.Read(file.Key, Deserialize<Ultima5Picture?[]>);
        var limit = file.Kind == Ultima5DosFileKind.Font ? 256 : file.Kind == Ultima5DosFileKind.Letters ? 2 : file.IsCga ? 4 : 16;
        foreach (var picture in pictures)
            if (picture is not null && (picture.Width < 0 || picture.Height <= 0 || picture.Drawn > picture.Width || picture.Pixels.Length != picture.Width * picture.Height ||
                picture.Mask is { } mask && mask.Length != picture.Pixels.Length || picture.Pixels.Any(pixel => pixel >= limit)))
                throw new InvalidDataException($"Invalid picture in {file.Name}.");
        return pictures;
    }

    /// <summary>The program: the title, the menu and then the game over the player's files.</summary>
    /// <param name="seed">The word of DOS's clock that the generator starts from.</param>
    public Ultima5Session CreateSession(IUltima5Files files, ushort seed, Ultima5Adapter adapter = Ultima5Adapter.Ega,
        Ultima5Layout layout = Ultima5Layout.Dos) =>
        new(files, Text(), Rules(), seed) { Adapter = adapter, Layout = layout };

    private static T Deserialize<T>(JsonElement element) => element.Deserialize<T>(JsonOptions)
        ?? throw new InvalidDataException("Missing Ultima V resource.");
}
