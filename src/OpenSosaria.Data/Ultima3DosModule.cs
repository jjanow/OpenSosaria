using System.Text.Json;
using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>Loads the rules data and CGA pack built from an Origin IBM DOS Ultima III module.</summary>
public sealed class Ultima3DosModule
{
    internal const string Profile = RulesProfile.Ultima3DosRetailId;
    internal const string PackPath = "packs/" + Ultima3DosFile.PackId + "/pack.json";
    internal const string GameTextKey = "string-table/base/exodus";
    internal const string StartupTextKey = "string-table/base/bootup";
    internal const string GameTablesKey = "rule-table/base/exodus";
    internal const string TitleTablesKey = "rule-table/base/ultima";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };
    private readonly ModuleResources data;
    private readonly ModuleResources art;

    private Ultima3DosModule(string root, Dictionary<string, JsonElement> resources)
    {
        data = new(root, resources);
        using var pack = ModulePaths.Open(root, PackPath);
        art = ModuleRules.ReadJson(pack, "DOS pack", element =>
            new ModuleResources(root, ModuleRules.ReadResourceIndex(element), $"packs/{Ultima3DosFile.PackId}/"));
    }

    public static Ultima3DosModule Load(string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        using var manifest = ModulePaths.Open(root, "module.json");
        return ModuleRules.ReadJson(manifest, "module", element =>
        {
            var profile = ModuleRules.ReadProfile(element, out var resources);
            if (profile.Id != Profile)
                throw new InvalidDataException("The module does not hold the Origin IBM DOS edition of Ultima III.");
            return new Ultima3DosModule(root, resources);
        });
    }

    /// <summary>The strings of EXODUS.COM that the rules use.</summary>
    public Ultima3Text GameText() => new(Texts(GameTextKey));
    /// <summary>The strings of BOOTUP.COM, the party organisation program.</summary>
    public Ultima3Text StartupText() => new(Texts(StartupTextKey));
    public Ultima3Rules Rules() => new(Tables(GameTablesKey));

    internal Dictionary<string, string> Texts(string key) => data.Read(key, Deserialize<Dictionary<string, string>>);
    internal Dictionary<string, byte[]> Tables(string key) => data.Read(key, Deserialize<Dictionary<string, byte[]>>);

    /// <summary>The bytes of a data file as the disk holds it, or null when the disk has no such file.</summary>
    public byte[]? OriginalFile(string name) => Ultima3DosFiles.Find(name) is { } file ? file.Encode(Fields(file)) : null;

    /// <summary>One field of a data file, by the names in docs/data-format.md.</summary>
    internal byte[] Field(string name, string field) =>
        Fields(Ultima3DosFiles.Find(name) ?? throw new ArgumentException($"Unknown file '{name}'.", nameof(name)))[field];

    /// <summary>The 80 pictures of 16 by 16 palette indices, one after another.</summary>
    public byte[] Tiles() => Pixels("SHAPES.ULT");
    /// <summary>The 128 characters of 8 by 8 palette indices, one after another.</summary>
    public byte[] Font() => Pixels("CHARSET.ULT");
    /// <summary>A 320 by 200 picture, BLANK.IBM or EXOD.IBM.</summary>
    public byte[] Picture(string name) => Pixels(name);
    /// <summary>The title's sixteen 92 by 16 frames of walking figures: four poses at each of four pixel offsets.</summary>
    public byte[] WalkFrames() => Pixels("ANIMATE.DAT");
    /// <summary>The points of the title's signature: x and height in turn, ended by a zero.</summary>
    public byte[] Signature() => OriginalFile("NAME.DAT")!;
    /// <summary>A table of ULTIMA.COM, by the names the importer gives them.</summary>
    public byte[] TitleTable(string name) => Tables(TitleTablesKey).TryGetValue(name, out var table) ? table :
        throw new InvalidDataException($"The module has no title table '{name}'.");

    /// <summary>
    /// The game session over a player's files. The sixteen seed bytes are the date and time words, taken twice, that
    /// the program reads from DOS.
    /// </summary>
    /// <param name="forAmiga">Also reports what the Amiga's presentation shows and plays and the DOS one does not.</param>
    public Ultima3Session CreateSession(IUltima3Files files, ReadOnlySpan<byte> seed, bool forAmiga = false) =>
        new(files, GameText(), new Ultima3Random(seed), Rules())
        {
            ReportsOccasions = forAmiga,
            ShowsCharacterPages = forAmiga
        };

    private byte[] Pixels(string name)
    {
        var pixels = Field(name, Ultima3DosFiles.PixelsField);
        return pixels.All(pixel => pixel <= 3) ? pixels : throw new InvalidDataException($"Invalid colours in {name}.");
    }

    private Dictionary<string, byte[]> Fields(Ultima3DosFile file)
    {
        var fields = (file.IsArt ? art : data).Read(file.Key, Deserialize<Dictionary<string, byte[]>>);
        foreach (var field in file.Fields)
            if (!fields.TryGetValue(field.Name, out var value) || value is null || value.Length != field.StoredLength)
                throw new InvalidDataException($"Invalid field '{field.Name}' for {file.Name}.");
        return fields;
    }

    private static T Deserialize<T>(JsonElement element) => element.Deserialize<T>(JsonOptions)
        ?? throw new InvalidDataException("Missing Ultima III resource.");
}
