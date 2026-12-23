namespace OpenSosaria.Data;

/// <summary>What a file of the Origin DOS edition holds, as far as the module treats it differently.</summary>
internal enum Ultima5DosFileKind { Data, Tiles, Pictures, Letters, Font }

/// <summary>A data file by its DOS name, and the module resource that holds it.</summary>
/// <param name="Length">The length of the file, or null when it is packed or its length says nothing.</param>
internal sealed record Ultima5DosFile(string Name, Ultima5DosFileKind Kind, int? Length = null)
{
    internal const string PackId = "dos-retail";
    /// <summary>The pack of the CGA's own art. The Tandy shows the files of the EGA.</summary>
    internal const string CgaPackId = "dos-cga";
    internal const string ContentField = "content";

    internal string Id => Name.ToLowerInvariant();
    /// <summary>Kept as pictures of one palette index per pixel, not as the file's bytes.</summary>
    internal bool IsArt => Kind != Ultima5DosFileKind.Data;
    internal bool IsCga => Name.EndsWith(".4", StringComparison.Ordinal);
    internal string Pack => IsCga ? CgaPackId : PackId;
    internal string Scope => IsArt ? Pack : "module";
    /// <summary>Pictures of both adapters have the same key, each in its own pack.</summary>
    internal string Key => IsArt ? "image/dos/" + (Kind is Ultima5DosFileKind.Tiles or Ultima5DosFileKind.Pictures ?
        Path.GetFileNameWithoutExtension(Id) : Id.Replace('.', '-')) : "file/base/" + Id.Replace('.', '-');
    internal string ResourcePath => (IsArt ? $"packs/{Pack}/" : "data/") + Key + ".json";
}

/// <summary>The files of the 1988 Origin DOS edition, 1.16, that a module is made from. See docs/re/ultima5/dos-formats.md.</summary>
internal static class Ultima5DosFiles
{
    internal const string NewGame = "INIT.GAM", SavedGame = "SAVED.GAM", SavedObjects = "SAVED.OOL";
    /// <summary>The saved game of Ultima IV that the Avatar comes from.</summary>
    internal const string Ultima4Game = "PARTY.SAV";
    internal const int SavedGameLength = 0x1060, ObjectsLength = 0x100, SavedObjectsLength = 2 * ObjectsLength;
    /// <summary>The driver that holds how the logo's lines turn, and where. The other two drivers hold the same list.</summary>
    internal const string LogoTurnsFile = "EGA.DRV";
    internal const int LogoTurnsStart = 0x1E8C, LogoTurnsLength = 264;
    private const int PlacesLength = 16 * 1024, PeopleLength = 8 * 576;

    internal static readonly Ultima5DosFile[] All =
    [
        new("BRIT.DAT", Ultima5DosFileKind.Data, 205 * 256),
        new("UNDER.DAT", Ultima5DosFileKind.Data, 256 * 256),
        .. Data("CASTLE.DAT DWELLING.DAT KEEP.DAT TOWNE.DAT", PlacesLength),
        .. Data("CASTLE.NPC DWELLING.NPC KEEP.NPC TOWNE.NPC", PeopleLength),
        .. Data("CASTLE.TLK DWELLING.TLK KEEP.TLK TOWNE.TLK"),
        new("DUNGEON.DAT", Ultima5DosFileKind.Data, 8 * 512),
        new("BRIT.CBT", Ultima5DosFileKind.Data, 16 * 352),
        new("DUNGEON.CBT", Ultima5DosFileKind.Data, 112 * 352),
        .. Data("BRITISH.PTH END.DAT ENDMSG.DAT KARMA.DAT LOOK2.DAT MISCMAPS.DAT MISCMSG.DAT QUESTION.DAT SHOPPE.DAT SIGNS.DAT STORY.DAT"),
        new(NewGame, Ultima5DosFileKind.Data, SavedGameLength),
        .. Data("BRIT.OOL INIT.OOL UNDER.OOL", ObjectsLength),
        new("TILES.16", Ultima5DosFileKind.Tiles),
        .. Pictures("CREATE.16 DNG1.16 DNG2.16 DNG3.16 END1.16 END2.16 ENDSC.16 ITEMS.16 MON0.16 MON1.16 MON2.16 MON3.16 MON4.16 MON5.16 " +
            "MON6.16 MON7.16 STARTSC.16 STORY1.16 STORY2.16 STORY3.16 STORY4.16 STORY5.16 STORY6.16 TEXT.16 ULTIMA.16"),
        .. "BRITISH.BIT PROPORT.PCS TITLE.BIT WD.BIT".Split(' ').Select(name => new Ultima5DosFile(name, Ultima5DosFileKind.Letters)),
        new("IBM.CH", Ultima5DosFileKind.Font, 128 * 8),
        new("RUNES.CH", Ultima5DosFileKind.Font, 128 * 8)
    ];

    /// <summary>The same art for the CGA. Pictures of one colour and the fonts serve all adapters.</summary>
    internal static readonly Ultima5DosFile[] Cga = [.. All.Where(file => file.Name.EndsWith(".16", StringComparison.Ordinal))
        .Select(file => file with { Name = Path.ChangeExtension(file.Name, ".4") })];

    /// <summary>What the program writes, and the length it has. A game that has not been played has none of these but the last two.</summary>
    internal static readonly IReadOnlyDictionary<string, int> Written = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        [SavedGame] = SavedGameLength, [SavedObjects] = SavedObjectsLength, ["BRIT.OOL"] = ObjectsLength, ["UNDER.OOL"] = ObjectsLength
    };

    internal static Ultima5DosFile? Find(string name) =>
        Array.Find(All, file => file.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<Ultima5DosFile> Data(string names, int? length = null) =>
        names.Split(' ').Select(name => new Ultima5DosFile(name, Ultima5DosFileKind.Data, length));

    private static IEnumerable<Ultima5DosFile> Pictures(string names) =>
        names.Split(' ').Select(name => new Ultima5DosFile(name, Ultima5DosFileKind.Pictures));
}
