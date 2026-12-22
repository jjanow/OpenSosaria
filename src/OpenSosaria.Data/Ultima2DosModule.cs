using System.Text;
using System.Text.Json;
using OpenSosaria.Core;

namespace OpenSosaria.Data;

public enum Ultima2DosDisk { PlayerMaster, Galactic }

/// <summary>The two selectors of a map, qualified by the data disk that contains it.</summary>
public readonly record struct Ultima2DosMapId(Ultima2DosDisk Disk, int World, int Area)
{
    public string Selector => World is >= 0 and <= 9 && Area is >= 0 and <= 9
        ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{World}{Area}")
        : throw new ArgumentOutOfRangeException(nameof(World), "Map selectors must be single decimal digits.");
    public bool IsInterior => Area is 4 or 5;
    internal static Ultima2DosMapId ForPlayer(int planet, int world, int area) =>
        new(planet == Ultima2Surface.Earth ? Ultima2DosDisk.PlayerMaster : Ultima2DosDisk.Galactic, world, area);

    internal string Bank => Disk switch
    {
        Ultima2DosDisk.PlayerMaster => "player-master",
        Ultima2DosDisk.Galactic => "galactic",
        _ => throw new ArgumentOutOfRangeException(nameof(Disk))
    };
    internal string Key(string kind) => $"{kind}/{Bank}/{Selector}";
}

public sealed record Ultima2DosMap(int Width, int Height, int Floors, byte[] Cells)
{
    public byte Cell(int x, int y, int floor = 0)
    {
        if ((uint)x >= Width || (uint)y >= Height || (uint)floor >= Floors)
            throw new ArgumentOutOfRangeException(nameof(x), "Map cell is outside the grid.");
        return Cells[(floor * Height + y) * Width + x];
    }
}

/// <summary>A MONX slot. The map determines the interpretation of the fields with two names.</summary>
public sealed record Ultima2DosActor(byte X, byte Y, byte HitPoints, byte TileOrMonster, byte GroundOrFloor,
    byte Selector, byte DeltaOrCandidateX, byte DeltaOrCandidateY)
{
    public bool IsOccupied => TileOrMonster != 0;
}

/// <summary>Completed DOS dialogue entries and any bytes after the final delimiter.</summary>
public sealed record Ultima2DosDialogue(byte[][] Entries, byte[] UnterminatedTail)
{
    public string? Line(int entry)
    {
        if (entry == 0)
            return "";
        if (entry < 1 || entry > Entries.Length)
            return null;
        return Encoding.ASCII.GetString(Entries[entry - 1].Select(value => (byte)(value & 0x7F)).ToArray());
    }
}

public sealed record Ultima2DosPicture(int Width, int Height, ReadOnlyMemory<byte> Pixels);

public readonly record struct Ultima2DosMonsterPoint(byte X, byte Y, byte ColorPattern);

/// <summary>Dungeon monster art. Points are in four-pixel units relative to the view origin.</summary>
public sealed class Ultima2DosMonsterArt
{
    internal const int PageSize = 256;
    internal const int PageCount = 8;
    internal const int Length = PageSize * PageCount;
    internal static ReadOnlySpan<int> Distances => [0x80, 0xC0, 0xE0, 0xF0, 0xF8, 0xFC, PageSize];
    private readonly MonsterGraphics graphics;

    internal Ultima2DosMonsterArt(MonsterGraphics graphics) => this.graphics = graphics;

    public IReadOnlyList<Ultima2DosMonsterPoint> Points(int monsterId, int distance)
    {
        if ((uint)monsterId >= PageCount || (uint)distance > 7)
            throw new ArgumentOutOfRangeException(nameof(monsterId), "Monster ID and distance must be 0 to 7.");
        if (monsterId == 0 || distance == 0)
            return [];
        return distance == 1 ? graphics.Near[monsterId - 1].Points : graphics.Shared[distance - 2].Points;
    }

    internal sealed record MonsterGraphics(byte[] Prefix, MonsterShape[] Shared, MonsterShape[] Near)
    {
        internal void Validate()
        {
            if (Prefix.Length != Distances[0] || Shared.Length != Distances.Length - 1 || Near.Length != PageCount - 1)
                throw new InvalidDataException("Invalid DOS monster page layout.");
            for (var i = 0; i < Shared.Length; i++)
                ValidateShape(Shared[i], Distances[i + 1] - Distances[i]);
            foreach (var shape in Near)
                ValidateShape(shape, PageSize);
        }

        private static void ValidateShape(MonsterShape? shape, int size)
        {
            if (shape is null || shape.Points.Length * 2L + 1 + shape.Gap.Length != size ||
                shape.Points.Any(point => point is { X: 0 or > 63 } or { Y: > 31 } or { ColorPattern: > 7 }))
                throw new InvalidDataException("Invalid DOS monster point list.");
        }
    }

    internal sealed record MonsterShape(Ultima2DosMonsterPoint[] Points, byte[] Gap);
}

/// <summary>Loads the data and CGA pack built from a Sierra IBM DOS Ultima II module.</summary>
public sealed class Ultima2DosModule
{
    internal const string Profile = RulesProfile.Ultima2DosRetailId;
    internal const string PackId = "dos-retail";
    internal const string PackDirectory = "packs/" + PackId + "/";
    internal const string PackPath = PackDirectory + "pack.json";
    internal const string PlayerKey = "save/base/player";
    internal const string TimeDoorsKey = "rules/earth/time-doors";
    internal const string TimeDoorsPath = "data/earth-time-doors.json";
    internal const string MerchantTextKey = "rules/settlements/merchant-text";
    internal const string MerchantTextPath = "data/settlement-merchant-text.json";
    internal const string SettlementTextKey = "rules/settlements/actor-text";
    internal const string SettlementTextPath = "data/settlement-actor-text.json";
    internal const string CombatTextKey = "rules/surface/combat-text";
    internal const string CombatTextPath = "data/surface-combat-text.json";
    internal const string ExchangeTextKey = "rules/surface/exchange-text";
    internal const string ExchangeTextPath = "data/surface-exchange-text.json";
    internal const string StealTextKey = "rules/surface/steal-text";
    internal const string StealTextPath = "data/surface-steal-text.json";
    internal const string EndingTextKey = "rules/surface/ending-text";
    internal const string EndingTextPath = "data/surface-ending-text.json";
    internal const string VehicleTextKey = "rules/surface/vehicle-text";
    internal const string VehicleTextPath = "data/surface-vehicle-text.json";
    internal const string SpaceRulesKey = "rules/surface/space-travel";
    internal const string SpaceRulesPath = "data/space-travel.json";
    internal const string InteriorTextKey = "rules/interiors/text";
    internal const string InteriorTextPath = "data/interior-text.json";
    internal const string SharedTextKey = "rules/shared/text";
    internal const string SharedTextPath = "data/shared-text.json";
    internal const string SurfaceTilesKey = "image/dos/surface-tiles";
    internal const string SurfaceTilesPath = PackDirectory + "surface-tiles.json";
    internal const string InteriorGeometryKey = "image/dos/interior-geometry";
    internal const string InteriorGeometryPath = PackDirectory + "interior-geometry.json";
    internal const string HitMarkKey = "image/dos/hit-mark";
    internal const string HitMarkPath = PackDirectory + "hit-mark.json";
    public const int SurfaceTileSize = 16;
    internal const int SurfaceTileCount = 64;
    internal const int EarthEraCount = 5;
    internal const int TimeDoorsPerEra = 4;
    internal const string MonsterKey = "image/dos/dungeon-monsters";
    internal const int PictureWidth = 320;
    internal const int PictureHeight = 200;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };

    private readonly ModuleResources data;
    private readonly ModuleResources art;
    private readonly string root;

    private Ultima2DosModule(string root, ModuleResources data, ModuleResources art)
    {
        this.root = root;
        this.data = data;
        this.art = art;
    }

    public static Ultima2DosModule Load(string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        using var manifest = ModulePaths.Open(root, "module.json");
        return ModuleRules.ReadJson(manifest, "module", module =>
        {
            if (ModuleRules.ReadProfile(module, out var dataIndex).Id != RulesProfile.Ultima2DosRetailId)
                throw new InvalidDataException("Expected an Ultima II Sierra DOS module.");

            var packs = ModuleRules.RequiredProperty(module, "presentationPacks", JsonValueKind.Array);
            var dos = packs.EnumerateArray().Where(pack => ModuleRules.ReadString(pack, "id") == PackId).ToArray();
            if (dos.Length != 1 || ModuleRules.ReadString(dos[0], "path") != PackPath)
                throw new InvalidDataException("Expected one Ultima II DOS presentation pack.");
            using var packFile = ModulePaths.Open(root, PackPath);
            var art = ModuleRules.ReadJson(packFile, "DOS pack",
                pack => new ModuleResources(root, ModuleRules.ReadResourceIndex(pack), PackDirectory));
            return new Ultima2DosModule(root, new(root, dataIndex), art);
        });
    }

    public Ultima2DosMap Map(Ultima2DosMapId id)
    {
        var map = data.Read(id.Key("map"), Deserialize<Ultima2DosMap>);
        var size = id.IsInterior ? 16 : 64;
        var floors = id.IsInterior ? 16 : 1;
        if (map.Width != size || map.Height != size || map.Floors != floors || map.Cells.Length != size * size * floors)
            throw new InvalidDataException($"Invalid dimensions for map {id.Bank}/{id.Selector}.");
        return map;
    }

    public IReadOnlyList<Ultima2DosActor> Actors(Ultima2DosMapId id)
    {
        var actors = data.Read(id.Key("actor-table"), Deserialize<Ultima2DosActor[]>);
        if (actors.Length != 32 || actors.Any(actor => actor is null))
            throw new InvalidDataException($"Expected 32 actor slots for map {id.Bank}/{id.Selector}.");
        return actors;
    }

    public Ultima2DosDialogue? Dialogue(Ultima2DosMapId id)
    {
        var key = id.Key("string-table");
        return data.Contains(key) ? data.Read(key, Deserialize<Ultima2DosDialogue>) : null;
    }

    public Ultima2DosSave PlayerMaster()
    {
        var payload = data.Read(PlayerKey, Deserialize<byte[]>);
        if (payload.Length != Ultima2DosSave.PayloadLength)
            throw new InvalidDataException("Invalid module PLAYER payload length.");
        return new Ultima2DosSave(payload);
    }

    internal bool HasTimeDoors => data.Contains(TimeDoorsKey);
    internal bool HasMerchantText => data.Contains(MerchantTextKey);
    internal bool HasSettlementText => data.Contains(SettlementTextKey);
    internal bool HasCombatText => data.Contains(CombatTextKey);
    internal bool HasExchangeText => data.Contains(ExchangeTextKey);
    internal bool HasStealText => data.Contains(StealTextKey);
    internal bool HasEndingText => data.Contains(EndingTextKey);
    internal bool HasVehicleText => data.Contains(VehicleTextKey);
    internal bool HasSpaceRules => data.Contains(SpaceRulesKey);
    internal bool HasInteriorText => data.Contains(InteriorTextKey);
    internal bool HasSharedText => data.Contains(SharedTextKey);

    public Ultima2DosSharedText? SharedText() => HasSharedText ? data.Read(SharedTextKey, resource =>
    {
        var text = Deserialize<Ultima2DosSharedText>(resource);
        text.Validate();
        return text;
    }) : null;

    internal Ultima2DosInteriorText? InteriorText() => HasInteriorText ? data.Read(InteriorTextKey, resource =>
    {
        var text = Deserialize<Ultima2DosInteriorText>(resource);
        text.Validate();
        return text;
    }) : null;

    public Ultima2SpaceRules? SpaceRules() => HasSpaceRules ? data.Read(SpaceRulesKey, resource =>
    {
        var rules = Deserialize<Ultima2SpaceRules>(resource);
        if (rules.Planets.Length != 10 || rules.PlanetNames.Length != rules.Planets.Length ||
            rules.Planets.Distinct().Count() != rules.Planets.Length ||
            rules.Planets.Any(p => p.Xeno is < 0 or > 9 || p.Yako is < 0 or > 9 || p.Zabo is < 0 or > 9) ||
            rules.PlanetNames.Any(string.IsNullOrEmpty) ||
            Enum.GetValues<Ultima2SpaceMessage>().Any(message => rules.Message(message) is null))
            throw new InvalidDataException("Invalid Ultima II DOS space travel data.");
        return rules;
    }) : null;

    internal Dictionary<string, string>? VehicleText() => HasVehicleText ? data.Read(VehicleTextKey, resource =>
    {
        var lines = Deserialize<Dictionary<string, string>>(resource);
        if (Enum.GetValues<Ultima2VehicleMessage>().Any(message => lines.GetValueOrDefault(message.ToString()) is null))
            throw new InvalidDataException("Invalid Ultima II DOS surface vehicle text.");
        return lines;
    }) : null;

    internal Dictionary<string, string>? EndingText() => HasEndingText ? data.Read(EndingTextKey, resource =>
    {
        var lines = Deserialize<Dictionary<string, string>>(resource);
        if (Enum.GetValues<Ultima2EndingMessage>().Any(message => lines.GetValueOrDefault(message.ToString()) is null))
            throw new InvalidDataException("Invalid Ultima II DOS ending text.");
        return lines;
    }) : null;

    internal Dictionary<string, string>? StealText() => HasStealText ? data.Read(StealTextKey, resource =>
    {
        var lines = Deserialize<Dictionary<string, string>>(resource);
        // Earlier imports labelled the original food reward as a key reward.
        if (!lines.ContainsKey("Food") && lines.ContainsKey("Key"))
            lines = lines.ToDictionary(pair => pair.Key == "Key" ? "Food" : pair.Key, pair => pair.Value);
        if (Enum.GetValues<Ultima2StealMessage>().Any(message => lines.GetValueOrDefault(message.ToString()) is null))
            throw new InvalidDataException("Invalid Ultima II DOS surface Steal text.");
        return lines;
    }) : null;

    internal Dictionary<string, string>? ExchangeText() => HasExchangeText ? data.Read(ExchangeTextKey, resource =>
    {
        var lines = Deserialize<Dictionary<string, string>>(resource);
        if (Enum.GetValues<Ultima2ExchangeMessage>().Any(message => lines.GetValueOrDefault(message.ToString()) is null))
            throw new InvalidDataException("Invalid Ultima II DOS surface exchange text.");
        return lines;
    }) : null;

    internal Ultima2DosCombatText? CombatText() => HasCombatText ? data.Read(CombatTextKey, resource =>
    {
        var text = Deserialize<Ultima2DosCombatText>(resource);
        text.Validate();
        return text;
    }) : null;

    internal Dictionary<string, string>? SettlementText() => HasSettlementText ? data.Read(SettlementTextKey, resource =>
    {
        var lines = Deserialize<Dictionary<string, string>>(resource);
        if (Enum.GetValues<Ultima2SettlementMessage>().Any(message => message != Ultima2SettlementMessage.TransactPrompt &&
                lines.GetValueOrDefault(message.ToString()) is null))
            throw new InvalidDataException("Invalid Ultima II DOS settlement actor text.");
        return lines;
    }) : null;

    internal Ultima2DosMerchantText? MerchantText() => HasMerchantText ? data.Read(MerchantTextKey, resource =>
    {
        var text = Deserialize<Ultima2DosMerchantText>(resource);
        text.Validate();
        return text;
    }) : null;

    internal Ultima2DosTimeDoor[][] TimeDoors() => data.Read(TimeDoorsKey, resource =>
    {
        var eras = Deserialize<Ultima2DosTimeDoor[][]>(resource);
        if (eras.Length != EarthEraCount || eras.Any(era => era is null || era.Length != TimeDoorsPerEra ||
                era.Any(point => (uint)point.X >= Ultima2SurfaceMap.Width || (uint)point.Y >= Ultima2SurfaceMap.Width)))
            throw new InvalidDataException("Invalid Ultima II DOS Earth time-door locations.");
        return eras;
    });

    public Ultima2DosMonsterArt DungeonMonsters() => new(MonsterGraphics());

    internal bool HasSurfaceTiles => art.Contains(SurfaceTilesKey);
    internal bool HasInteriorGeometry => art.Contains(InteriorGeometryKey);
    internal bool HasHitMark => art.Contains(HitMarkKey);

    public Ultima2DosInteriorGeometry? InteriorGeometry() => HasInteriorGeometry ? art.Read(InteriorGeometryKey, resource =>
    {
        var geometry = Deserialize<Ultima2DosInteriorGeometry>(resource);
        geometry.Validate();
        return geometry;
    }) : null;

    /// <summary>Each surface tile is one 16 by 16 array of CGA palette indices.</summary>
    public IReadOnlyList<byte[]> SurfaceTiles() => art.Read(SurfaceTilesKey, resource =>
    {
        var tiles = Deserialize<byte[][]>(resource);
        if (tiles.Length != SurfaceTileCount || tiles.Any(tile => tile is null ||
                tile.Length != SurfaceTileSize * SurfaceTileSize || tile.Any(pixel => pixel > 3)))
            throw new InvalidDataException("Invalid Ultima II DOS surface tiles.");
        return tiles;
    });

    /// <summary>
    /// The mark drawn over a square that is hit: one 16 by 16 array of values that are combined with the picture's
    /// palette indices by exclusive or. Null in a module imported before it was read.
    /// </summary>
    public byte[]? HitMark() => HasHitMark ? art.Read(HitMarkKey, resource =>
    {
        var mark = Deserialize<byte[]>(resource);
        if (mark.Length != SurfaceTileSize * SurfaceTileSize || mark.Any(pixel => pixel > 3))
            throw new InvalidDataException("Invalid Ultima II DOS hit mark.");
        return mark;
    }) : null;

    internal Ultima2DosMonsterArt.MonsterGraphics MonsterGraphics()
    {
        var graphics = art.Read(MonsterKey, Deserialize<Ultima2DosMonsterArt.MonsterGraphics>);
        graphics.Validate();
        return graphics;
    }

    /// <param name="name">A DOS picture filename such as PICOUT.</param>
    public Ultima2DosPicture Picture(string name) => art.Read(PictureKey(name), image =>
    {
        var format = Deserialize<ImageResource>(image);
        if (format is not { Encoding: "indexed8", Width: PictureWidth, Height: PictureHeight, Frames: 1, Variants: 1 }
            || !format.Data.StartsWith(PackDirectory, StringComparison.Ordinal))
            throw new InvalidDataException($"Invalid DOS picture '{name}'.");
        using var file = ModulePaths.Open(root, format.Data);
        if (file.Length != PictureWidth * PictureHeight)
            throw new InvalidDataException($"Invalid pixel count for '{name}'.");
        var pixels = new byte[PictureWidth * PictureHeight];
        file.ReadExactly(pixels);
        if (pixels.Any(pixel => pixel > 3))
            throw new InvalidDataException($"Invalid CGA color index for '{name}'.");
        return new Ultima2DosPicture(PictureWidth, PictureHeight, pixels);
    });

    internal static string PictureKey(string name) => "image/dos/" + name.ToLowerInvariant();

    internal sealed record ImageResource(string Encoding, int Width, int Height, int Frames, int Variants, string Data);

    private static T Deserialize<T>(JsonElement element) => element.Deserialize<T>(JsonOptions)
        ?? throw new InvalidDataException("Missing DOS resource.");
}
