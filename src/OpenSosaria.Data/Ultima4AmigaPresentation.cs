using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

/// <summary>A picture 320 pixels wide, a colour a pixel. Those of the introduction have their own colours, as 0xRGB.</summary>
public sealed record Ultima4AmigaPicture(byte[] Pixels, int[]? Palette = null);

/// <summary>Artwork of Origin's 1988 Amiga edition, decoded from the player's disk. See docs/re/ultima4/amiga-formats.md.</summary>
/// <param name="Palette">Sixteen colours as 0xRGB, for the title, Britannia and the places.</param>
/// <param name="DungeonPalette">The same for dungeons, with stone colours in the middle.</param>
/// <param name="EndingPalette">The same for the last picture.</param>
/// <param name="Tiles">256 tiles of 16 by 16 colours, in the DOS edition's order.</param>
/// <param name="Font">128 characters of eight rows, a bit a pixel.</param>
/// <param name="Pictures">Pictures by the names of their files.</param>
/// <param name="Codex">
/// Pictures of 176 by 176 colours that the Codex adds to the view: eight virtues, three principles, the chamber, the Codex.
/// </param>
/// <param name="Signature">The points of the title's signature: x and height in turn, ended by a zero.</param>
/// <param name="Dissolve">The points of eight that the title shows at each step while it appears.</param>
/// <param name="Menu">The lines of the menu.</param>
/// <param name="Runes">Where the rune of each virtue's vision stands in its picture: x and y in turn.</param>
/// <param name="DungeonLayouts">Where the dungeon view's walls and doors come from and go to, by <see cref="LayoutNames"/>.</param>
/// <param name="DungeonLines">Coordinates of its ladders and holes, four depths to a coordinate.</param>
/// <param name="GemKinds">How each tile looks from above: its low four bits number a pattern.</param>
/// <param name="GemPatterns">The points of those patterns one after another, a nibble each for x and y. The last of a
/// pattern has its high bit set.</param>
/// <param name="LevelSigns">How a dungeon's level looks from above: a character for each kind of cell, then its ink of four bytes.</param>
/// <param name="EndingPages">What stands under the last picture. The number of turns comes between the last two.</param>
/// <param name="MemberTitle">The title of a character's page, before the number.</param>
public sealed record Ultima4AmigaArt(int[] Palette, int[] DungeonPalette, int[] EndingPalette, byte[] Tiles, byte[] Font,
    Dictionary<string, Ultima4AmigaPicture> Pictures, byte[][] Codex, byte[] Signature, byte[] Dissolve, string[] Menu, int[] Runes,
    Dictionary<string, int[]> DungeonLayouts, byte[] DungeonLines, byte[] GemKinds, byte[] GemPatterns, byte[] LevelSigns, string[] EndingPages,
    string MemberTitle)
{
    public const int Colours = 16, TileCount = 256, TilePixels = 16 * 16, CharacterCount = 128, CharacterRows = 8, Width = 320,
        ScreenRows = 200, StoryRows = 152, CodexCount = 13, CodexSize = 176, Virtues = 8, DungeonLineBytes = 64, GemKindCount = 128,
        GemPatternBytes = 73, LevelSignBytes = 16 + 16 * 4, MenuLines = 6, DissolveBytes = 64, EndingPageCount = 6, MemberTitleLength = 4;
    /// <summary>The picture files, those with 152 rows and those with 200.</summary>
    public static readonly IReadOnlyList<string> StoryPictures = ["TREE", "PRTL", "LOOK", "FAIR", "WAGN", "GYPS"];
    public static readonly IReadOnlyList<string> Sheets = ["BGND", "ANIM", "DNGP", "RUNI", "CRDS"];
    /// <summary>
    /// Each layout has a line for a depth: column, last column and last row, both counted from zero, the source's first byte and
    /// offset and, for doors, the offset in the view.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (int Lines, int Words)> LayoutNames = new Dictionary<string, (int, int)>
    {
        ["door-left"] = (4, 6), ["door-right"] = (4, 6), ["wall-left"] = (4, 5), ["wall-right"] = (4, 5), ["opening-left"] = (4, 5),
        ["opening-right"] = (4, 5), ["wall-ahead"] = (3, 5), ["door-ahead-left"] = (3, 6), ["door-ahead-right"] = (3, 6)
    };

    internal void Validate()
    {
        var palettes = Pictures.Values.Select(picture => picture.Palette).OfType<int[]>().Concat([Palette, DungeonPalette, EndingPalette]);
        if (palettes.Any(colours => colours.Length != Colours || colours.Any(colour => colour is < 0 or > 0xFFF)) ||
            Tiles.Length != TileCount * TilePixels || Font.Length != CharacterCount * CharacterRows ||
            Codex.Length != CodexCount || Codex.Any(picture => picture is not { Length: CodexSize * CodexSize }) ||
            Tiles.Concat(Codex.SelectMany(picture => picture)).Any(colour => colour >= Colours) ||
            Signature.Length < 3 || Signature.Length % 2 != 1 || Signature[^1] != 0 || Dissolve.Length != DissolveBytes || Menu.Length != MenuLines ||
            Menu.Any(line => line.Length > 38) || Runes.Length != 2 * Virtues || DungeonLines.Length != DungeonLineBytes ||
            GemKinds.Length != GemKindCount || GemPatterns.Length != GemPatternBytes || GemPatterns[^1] < 0x80 ||
            LevelSigns.Length != LevelSignBytes || EndingPages.Length != EndingPageCount || MemberTitle.Length != MemberTitleLength ||
            Runes.Chunk(2).Any(rune => rune[0] is < 0 or > Width - 80 || rune[1] is < 0 or > ScreenRows - 59) ||
            GemKinds.Any(kind => (kind & 15) > 13) || GemPatterns.Any(point => (point & 0x7F) > 0x33))
            throw new InvalidDataException("Invalid Ultima IV Amiga artwork.");
        foreach (var (names, rows, hasPalette) in new[] { (StoryPictures, StoryRows, true), (Sheets, ScreenRows, false) })
            foreach (var name in names)
                if (!Pictures.TryGetValue(name, out var picture) || picture.Pixels.Length != Width * rows ||
                    picture.Pixels.Any(colour => colour >= Colours) || picture.Palette is not null != (hasPalette || name == "CRDS"))
                    throw new InvalidDataException($"Invalid Ultima IV Amiga picture {name}.");
        foreach (var (name, (lines, words)) in LayoutNames)
            if (!DungeonLayouts.TryGetValue(name, out var layout) || layout.Length != lines * words || layout.Any(word => word is < 0 or > 0x7D00) ||
                layout.Chunk(words).Any(line => line[0] + line[1] > 23 || line[2] >= CodexSize))
                throw new InvalidDataException($"Invalid Ultima IV Amiga dungeon layout {name}.");
    }
}

/// <summary>Loads the optional Amiga pack of an Ultima IV module.</summary>
public static class Ultima4AmigaPresentation
{
    public const string PackId = "amiga-origin";
    internal const string PackDirectory = "packs/" + PackId + "/";
    internal const string PackPath = PackDirectory + "pack.json";
    internal const string ArtKey = "image/amiga/art";
    internal const string ArtPath = PackDirectory + "art.json";
    internal const string SourcePath = "sources/" + PackId + "/source.json";
    // What the importer added last.
    private const string NewestField = "memberTitle";

    /// <summary>The pack's art and sound, or null when the module was imported without the Amiga disk.</summary>
    public static (Ultima4AmigaArt Art, Ultima4AmigaAudio Audio)? Load(string directory)
    {
        if (OpenPack(directory) is not { } resources)
            return null;
        var art = resources.Read(ArtKey, resource => resource.TryGetProperty(NewestField, out _) ? Deserialize<Ultima4AmigaArt>(resource) :
            throw new InvalidDataException("An older version of the importer made this Amiga pack. Import the game again into a new directory."));
        var audio = resources.Read(Ultima4AmigaAudio.Key, Deserialize<Ultima4AmigaAudio>);
        art.Validate();
        audio.Validate();
        return (art, audio);
    }

    /// <summary>The pack's resources, or null when the module has no Amiga pack.</summary>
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
            if (indices.Length != 1 || ReadString(indices[0], "path") != PackPath ||
                ReadProfile(module, out _).Id != Ultima4DosModule.Profile)
                throw new InvalidDataException("Invalid Ultima IV Amiga pack index.");
            using var packFile = ModulePaths.Open(root, PackPath);
            return ReadJson(packFile, "Amiga pack", pack =>
            {
                ValidateFields(pack, "presentation pack", "sourceSet", "resources", "bindings");
                if (ReadString(pack, "sourceSet") != PackId)
                    throw new InvalidDataException("Invalid Ultima IV Amiga source set.");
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
    }) ?? throw new InvalidDataException("Missing Amiga presentation resource.");
}
