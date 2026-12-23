using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>What a data file of the Origin DOS edition holds.</summary>
public enum Ultima4DosFileKind { World, Place, Talk, Dungeon, Ground, DungeonCamp, Party, Objects, DungeonLevels, Tiles, Font, Picture }

/// <summary>One run of bytes in a file, by its name in docs/re/ultima4/dos-formats.md.</summary>
internal sealed record Ultima4DosField(string Name, int Length);

/// <summary>A data file by its DOS name, and the module resource that holds it.</summary>
/// <param name="IsPacked">A picture packed with 12-bit codes instead of runs. TITLE.EXE shows these.</param>
internal sealed record Ultima4DosFile(string Name, Ultima4DosFileKind Kind, bool IsPacked = false)
{
    internal const string PackId = "dos-retail";
    /// <summary>The pack of the CGA's own art. The Tandy shows the files of the EGA.</summary>
    internal const string CgaPackId = "dos-cga";
    internal const string PixelsField = "pixels";

    internal string Id => Name.ToLowerInvariant();
    /// <summary>Kept as one palette index per pixel, not as the file's bytes.</summary>
    internal bool IsArt => Kind is Ultima4DosFileKind.Tiles or Ultima4DosFileKind.Font or Ultima4DosFileKind.Picture;
    internal bool IsSave => Kind is Ultima4DosFileKind.Party or Ultima4DosFileKind.Objects or Ultima4DosFileKind.DungeonLevels;
    /// <summary>Art for the CGA, in four colours.</summary>
    internal bool IsCga => Name.EndsWith(".CGA", StringComparison.Ordinal) || Name.EndsWith(".PIC", StringComparison.Ordinal);
    internal string Pack => IsCga ? CgaPackId : PackId;
    internal string Scope => IsArt ? Pack : "module";

    /// <summary>The fields of the resource. For art this is not the length of the file.</summary>
    internal IReadOnlyList<Ultima4DosField> Fields => Ultima4DosFiles.Fields(this);
    /// <summary>The length of the file, or null when it is packed.</summary>
    internal int? Length => Kind switch
    {
        Ultima4DosFileKind.Picture => null,
        Ultima4DosFileKind.Tiles => IsCga ? 16384 : 32768,
        Ultima4DosFileKind.Font => IsCga ? 2048 : 8192,
        _ => Fields.Sum(part => part.Length)
    };

    internal string Key => Kind switch
    {
        Ultima4DosFileKind.World => "map",
        Ultima4DosFileKind.Place => "place",
        Ultima4DosFileKind.Talk => "talk",
        Ultima4DosFileKind.Dungeon => "dungeon",
        Ultima4DosFileKind.Ground or Ultima4DosFileKind.DungeonCamp => "combat-map",
        Ultima4DosFileKind.Party or Ultima4DosFileKind.Objects or Ultima4DosFileKind.DungeonLevels => "save",
        _ => "image"
    } + "/" + (IsArt ? "dos" : "base") + "/" + (Kind == Ultima4DosFileKind.DungeonCamp ? "dungeon-camp" :
        Name == "PARTY.NEW" ? "new-party" : Path.GetFileNameWithoutExtension(Id));

    internal string ResourcePath => (IsArt ? $"packs/{Pack}/" : "data/") + Key + ".json";

    /// <summary>Splits a file that is not art into its fields.</summary>
    internal Dictionary<string, byte[]> Split(ReadOnlySpan<byte> file)
    {
        if (file.Length != Length)
            throw new InvalidDataException($"{Name} must contain {Length} bytes; found {file.Length}.");
        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var field in Fields)
        {
            result.Add(field.Name, file[..field.Length].ToArray());
            file = file[field.Length..];
        }
        return result;
    }

    /// <summary>Puts the fields of a file that is not art back together.</summary>
    internal byte[] Join(IReadOnlyDictionary<string, byte[]> resource)
    {
        Require(resource);
        return [.. Fields.SelectMany(field => resource[field.Name])];
    }

    internal void Require(IReadOnlyDictionary<string, byte[]> resource)
    {
        foreach (var field in Fields)
            if (!resource.TryGetValue(field.Name, out var value) || value is null || value.Length != field.Length)
                throw new InvalidDataException($"Invalid field '{field.Name}' for {Name}.");
        if (resource.Count != Fields.Count)
            throw new InvalidDataException($"Unexpected fields for {Name}.");
    }
}

/// <summary>The data files of the 1987 Origin DOS edition and their layouts. See docs/re/ultima4/dos-formats.md.</summary>
internal static class Ultima4DosFiles
{
    internal const int TileSize = 16, TileCount = 256, CharacterSize = 8, CharacterCount = 256, ScreenWidth = 320, ScreenHeight = 200;
    private const int RoomLength = 256, SmallDungeonRooms = 16, AbyssRooms = 64;

    internal static readonly Ultima4DosFile[] All =
    [
        new("WORLD.MAP", Ultima4DosFileKind.World),
        .. Files(Ultima4DosFileKind.Place, "BRITAIN.ULT COVE.ULT DEN.ULT EMPATH.ULT JHELOM.ULT LCB-1.ULT LCB-2.ULT LYCAEUM.ULT " +
            "MAGINCIA.ULT MINOC.ULT MOONGLOW.ULT PAWS.ULT SERPENT.ULT SKARA.ULT TRINSIC.ULT VESPER.ULT YEW.ULT"),
        .. Files(Ultima4DosFileKind.Talk, "BRITAIN.TLK COVE.TLK DEN.TLK EMPATH.TLK JHELOM.TLK LCB.TLK LYCAEUM.TLK MAGINCIA.TLK " +
            "MINOC.TLK MOONGLOW.TLK PAWS.TLK SERPENT.TLK SKARA.TLK TRINSIC.TLK VESPER.TLK YEW.TLK"),
        .. Files(Ultima4DosFileKind.Dungeon, "ABYSS.DNG COVETOUS.DNG DECEIT.DNG DESPISE.DNG DESTARD.DNG HYTHLOTH.DNG SHAME.DNG WRONG.DNG"),
        .. Files(Ultima4DosFileKind.Ground, "BRICK.CON BRIDGE.CON BRUSH.CON CAMP.CON DNG0.CON DNG1.CON DNG2.CON DNG3.CON DNG4.CON " +
            "DNG5.CON DNG6.CON DUNGEON.CON FOREST.CON GRASS.CON HILL.CON INN.CON MARSH.CON SHIPSEA.CON SHIPSHIP.CON SHIPSHOR.CON " +
            "SHORE.CON SHORSHIP.CON SHRINE.CON"),
        new("CAMP.DNG", Ultima4DosFileKind.DungeonCamp),
        .. Files(Ultima4DosFileKind.Party, "PARTY.NEW PARTY.SAV"),
        .. Files(Ultima4DosFileKind.Objects, "MONSTERS.SAV OUTMONST.SAV"),
        new("DNGMAP.SAV", Ultima4DosFileKind.DungeonLevels),
        new("SHAPES.EGA", Ultima4DosFileKind.Tiles),
        new("CHARSET.EGA", Ultima4DosFileKind.Font),
        .. Files(Ultima4DosFileKind.Picture, "COMPASSN.EGA COURAGE.EGA HONESTY.EGA HONOR.EGA HUMILITY.EGA JUSTICE.EGA KEY7.EGA LOVE.EGA " +
            "RUNE-0.EGA RUNE-1.EGA RUNE-2.EGA RUNE-3.EGA RUNE-4.EGA RUNE-5.EGA SACRIFIC.EGA SPIRIT.EGA START.EGA STONCRCL.EGA " +
            "TRUTH.EGA VALOR.EGA"),
        .. Files(Ultima4DosFileKind.Picture, "ABACUS.EGA ANIMATE.EGA GYPSY.EGA HONCOM.EGA INSIDE.EGA OUTSIDE.EGA PORTAL.EGA " +
            "SACHONOR.EGA SPIRHUM.EGA TITLE.EGA TREE.EGA VALJUS.EGA WAGON.EGA").Select(file => file with { IsPacked = true })
    ];

    /// <summary>The same art for the CGA, in files of the same names.</summary>
    internal static readonly Ultima4DosFile[] Cga = [.. All.Where(file => file.IsArt).Select(file => file with
    {
        Name = Path.ChangeExtension(file.Name, file.Kind == Ultima4DosFileKind.Picture ? ".PIC" : ".CGA")
    })];

    internal static Ultima4DosFile? Find(string name) =>
        Array.Find(All, file => file.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<Ultima4DosFile> Files(Ultima4DosFileKind kind, string names) =>
        names.Split(' ').Select(name => new Ultima4DosFile(name, kind));

    internal static IReadOnlyList<Ultima4DosField> Fields(Ultima4DosFile file) => file.Kind switch
    {
        Ultima4DosFileKind.World => [new("cells", 65536)],
        Ultima4DosFileKind.Place => [new("cells", 1024), new("shown", 32), new("columns", 32), new("rows", 32), new("tiles", 32),
            new("previousColumns", 32), new("previousRows", 32), new("behaviour", 32), new("talk", 32)],
        Ultima4DosFileKind.Talk => [new("people", 16 * 288)],
        Ultima4DosFileKind.Dungeon => [new("cells", 512), new("rooms", RoomLength * (file.Name == "ABYSS.DNG" ? AbyssRooms : SmallDungeonRooms))],
        Ultima4DosFileKind.Ground or Ultima4DosFileKind.DungeonCamp => [new("creatureColumns", 16), new("creatureRows", 16),
            new("memberColumns", 8), new("memberRows", 8), new("unused", 16), new("cells", 121), new("end", 7)],
        Ultima4DosFileKind.Party => [new("party", Ultima4Party.Length)],
        Ultima4DosFileKind.Objects => [new("objects", Ultima4Objects.Length)],
        Ultima4DosFileKind.DungeonLevels => [new("cells", 512)],
        Ultima4DosFileKind.Tiles => [Pixels(TileSize * TileSize * TileCount)],
        Ultima4DosFileKind.Font => [Pixels(CharacterSize * CharacterSize * (file.IsCga ? CharacterCount / 2 : CharacterCount))],
        Ultima4DosFileKind.Picture => [Pixels(ScreenWidth * ScreenHeight)],
        _ => throw new ArgumentOutOfRangeException(nameof(file))
    };

    private static Ultima4DosField Pixels(int count) => new(Ultima4DosFile.PixelsField, count);
}
