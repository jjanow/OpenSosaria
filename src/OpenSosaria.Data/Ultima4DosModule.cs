using System.Text.Json;
using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>Loads the rules data and EGA pack built from Origin's 1987 IBM DOS edition of Ultima IV.</summary>
public sealed class Ultima4DosModule
{
    internal const string Profile = RulesProfile.Ultima4DosRetailId;
    internal const string PackPath = "packs/" + Ultima4DosFile.PackId + "/pack.json";
    internal const string CgaPackPath = "packs/" + Ultima4DosFile.CgaPackId + "/pack.json";
    internal const string GameTextKey = "string-table/base/avatar";
    internal const string TitleTextKey = "string-table/base/title";
    internal const string GameTablesKey = "rule-table/base/avatar";
    internal const string TitleTablesKey = "rule-table/base/title";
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
    // The table that the importer added last. A module without it would fail in the middle of a game.
    private const string NewestTable = "text-before-map";

    private Ultima4DosModule(string root, Dictionary<string, JsonElement> resources, bool hasCga)
    {
        data = new(root, resources);
        art = Pack(root, Ultima4DosFile.PackId);
        cgaArt = hasCga ? Pack(root, Ultima4DosFile.CgaPackId) : null;
    }

    private static ModuleResources Pack(string root, string id)
    {
        using var pack = ModulePaths.Open(root, $"packs/{id}/pack.json");
        return ModuleRules.ReadJson(pack, "DOS pack", element =>
            new ModuleResources(root, ModuleRules.ReadResourceIndex(element), $"packs/{id}/"));
    }

    public static Ultima4DosModule Load(string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        using var manifest = ModulePaths.Open(root, "module.json");
        return ModuleRules.ReadJson(manifest, "module", element =>
        {
            var profile = ModuleRules.ReadProfile(element, out var resources);
            if (profile.Id != Profile)
                throw new InvalidDataException("The module does not hold the Origin IBM DOS edition of Ultima IV.");
            var hasCga = ModuleRules.RequiredProperty(element, "presentationPacks", JsonValueKind.Array).EnumerateArray()
                .Any(pack => ModuleRules.ReadString(pack, "id") == Ultima4DosFile.CgaPackId);
            var module = new Ultima4DosModule(root, resources, hasCga);
            if (!module.GameTables().ContainsKey(NewestTable))
                throw new InvalidDataException("An older version of the importer made this Ultima IV module. Import the game again into a new directory.");
            return module;
        });
    }

    /// <summary>The strings of AVATAR.EXE that the rules use.</summary>
    public Ultima4Text GameText() => new(Texts(GameTextKey));
    /// <summary>The strings of TITLE.EXE.</summary>
    public Ultima4Text TitleText() => new(Texts(TitleTextKey));
    public Ultima4Rules Rules() => new(Tables(GameTablesKey));

    /// <summary>The rule tables of AVATAR.EXE, by the names the importer gives them.</summary>
    public IReadOnlyDictionary<string, byte[]> GameTables() => Tables(GameTablesKey);

    /// <summary>A table of TITLE.EXE, by the names the importer gives them.</summary>
    public IReadOnlyDictionary<string, byte[]> TitleTables() => Tables(TitleTablesKey);

    /// <summary>The bytes of a data file as the disk holds it, or null for art and for names the game has no file of.</summary>
    public byte[]? OriginalFile(string name) => Ultima4DosFiles.Find(name) is { IsArt: false } file ? file.Join(Fields(file)) : null;

    /// <summary>The 256 pictures of 16 by 16 palette indices, one after another.</summary>
    public byte[] Tiles() => Pixels("SHAPES.EGA");
    /// <summary>The 128 characters of 8 by 8 palette indices, one after another, and an unused half of the file.</summary>
    public byte[] Font() => Pixels("CHARSET.EGA");
    /// <summary>A 320 by 200 picture by its file name, such as START.EGA.</summary>
    public byte[] Picture(string name) => Pixels(name);

    /// <summary>
    /// The game session over a player's files. The sixteen seed bytes are the time and date words, taken twice, that
    /// the program reads from DOS.
    /// </summary>
    public Ultima4Session CreateSession(IUltima4Files files, ReadOnlySpan<byte> seed, int ticksPerSecond = 18) =>
        new(files, GameText(), Rules(), new Ultima4Random(seed)) { TicksPerSecond = ticksPerSecond };

    /// <summary>The introduction, the menu and the new game, which writes PARTY.SAV and MONSTERS.SAV.</summary>
    public Ultima4TitleSession CreateTitle(IUltima4Files files, ReadOnlySpan<byte> seed) =>
        new(files, TitleText(), new Ultima4TitleRules(TitleTables()), new Ultima4Random(seed));

    internal Dictionary<string, string> Texts(string key) => data.Read(key, Deserialize<Dictionary<string, string>>);
    internal Dictionary<string, byte[]> Tables(string key) => data.Read(key, Deserialize<Dictionary<string, byte[]>>);

    /// <summary>Whether the module holds the CGA's art. Those imported before it was read do not.</summary>
    public bool HasCga => cgaArt is not null;
    /// <summary>The 256 tiles in the four colours of the CGA.</summary>
    public byte[] CgaTiles() => Pixels("SHAPES.CGA");
    /// <summary>The 128 characters in the four colours of the CGA.</summary>
    public byte[] CgaFont() => Pixels("CHARSET.CGA");
    /// <summary>The CGA's version of a picture, by the name of the EGA's or its own.</summary>
    public byte[] CgaPicture(string name) => Pixels(Path.ChangeExtension(name, ".PIC"));

    private byte[] Pixels(string name)
    {
        var file = Array.Find([.. Ultima4DosFiles.All, .. Ultima4DosFiles.Cga], file => file.IsArt && file.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ??
            throw new ArgumentException($"Ultima IV has no picture '{name}'.", nameof(name));
        var pixels = Fields(file)[Ultima4DosFile.PixelsField];
        var colours = file.IsCga ? 4 : 16;
        return pixels.All(pixel => pixel < colours) ? pixels : throw new InvalidDataException($"Invalid colours in {name}.");
    }

    internal Dictionary<string, byte[]> Fields(Ultima4DosFile file)
    {
        var source = !file.IsArt ? data : !file.IsCga ? art :
            cgaArt ?? throw new InvalidDataException("The module has no CGA graphics. Import the game again.");
        var fields = source.Read(file.Key, Deserialize<Dictionary<string, byte[]>>);
        file.Require(fields);
        return fields;
    }

    private static T Deserialize<T>(JsonElement element) => element.Deserialize<T>(JsonOptions)
        ?? throw new InvalidDataException("Missing Ultima IV resource.");
}
