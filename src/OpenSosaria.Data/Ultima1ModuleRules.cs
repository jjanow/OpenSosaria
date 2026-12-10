using System.Resources;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenSosaria.Core;
using static OpenSosaria.Core.Ultima1OutdoorLocations;

namespace OpenSosaria.Data;

internal static class Ultima1ModuleRules
{
    internal const string SurfaceKey = "rule-table/base/surface-rules";
    internal const string SurfaceTextKey = "string-table/base/surface-text";
    internal const string SpaceKey = "rule-table/base/space-rules";
    internal const string ChamberKey = "rule-table/base/chamber-rules";
    internal const string ChamberTextKey = "string-table/base/chamber-text";
    internal const string ShipPixelsPath = "packs/dos-retail/cgaspace-bin.bin";

    private static readonly ResourceManager LegacyChamberText =
        new("OpenSosaria.Data.Ultima1LegacyChamberText", typeof(Ultima1ModuleRules).Assembly);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    internal static Ultima1Rules Read(ModuleResources resources, string moduleDirectory)
    {
        if (!resources.Contains(SurfaceKey))
            throw new InvalidDataException("Reimport the Ultima I DOS program files to add the headless rule resources.");

        var surface = resources.Read(SurfaceKey, Decode<SurfaceTables>);
        var text = resources.Read(SurfaceTextKey, Decode<SurfaceText>).ToCatalogue();
        return surface.ToRules(text) with
        {
            LoadSpace = () => ReadSpace(resources, moduleDirectory),
            LoadMondain = () => ReadChamber(resources)
        };
    }

    private static Ultima1SpaceRules ReadSpace(ModuleResources resources, string moduleDirectory)
    {
        var space = ReadSpaceTables(resources);

        var berths = new (int, int)[4, 3];
        for (var port = 0; port < space.BerthOffsets.Length; port++)
        {
            for (var ship = 0; ship < space.BerthOffsets[port].Length; ship++)
                berths[port, ship] = space.BerthOffsets[port][ship].Coordinates;
        }

        var pixels = new byte[12 * Ultima1SpaceRules.ShipVariants *
            Ultima1SpaceRules.ShipWidth * Ultima1SpaceRules.ShipHeight];
        using var input = ModulePaths.Open(moduleDirectory, ShipPixelsPath);
        if (input.Length != pixels.Length)
            throw new InvalidDataException("Invalid Ultima I space ship pixel count.");
        input.ReadExactly(pixels);
        if (pixels.Any(pixel => pixel > 3))
            throw new InvalidDataException("Invalid Ultima I space ship pixels.");

        return new(berths, space.AimBounds, space.Planet, space.Star, space.Station, pixels);
    }

    internal static SpaceTables ReadSpaceTables(ModuleResources resources)
    {
        var space = resources.Read(SpaceKey, Decode<SpaceTables>);
        if (space.BerthOffsets.Length != 4 || space.BerthOffsets.Any(port => port is not { Length: 3 }) ||
            space.AimBounds.Length != 7 || !ValidShape(space.Planet, 21, 18) ||
            !ValidShape(space.Star, 19, 18) || !ValidShape(space.Station, 20, 20) ||
            space.Text is { } text && (string.IsNullOrEmpty(text.LiftedOff) ||
                string.IsNullOrEmpty(text.CountdownSeparator) || string.IsNullOrEmpty(text.ShieldDrained) ||
                text.Lines is { } lines && Enum.GetValues<Ultima1DosFlightLine>().Any(line =>
                    !lines.TryGetValue(line, out var value) || string.IsNullOrEmpty(value))))
            throw new InvalidDataException("Invalid Ultima I space tables.");
        return space;

        static bool ValidShape(Ultima1SpaceShape shape, int width, int height) =>
            shape.Width == width && shape.Height == height && shape.Pixels.Length == width * height &&
            shape.Pixels.All(pixel => pixel <= 3);
    }

    private static Ultima1MondainRules ReadChamber(ModuleResources resources)
    {
        var map = resources.Read(ChamberKey, Decode<ChamberTables>);
        var text = resources.Read(ChamberTextKey, Decode<ChamberText>);
        if (map.Chamber.Length != Ultima1MondainRules.Width * Ultima1MondainRules.Height ||
            map.WeaponRanges.Length != Ultima1DosSave.WeaponCount || map.GraphicsLengthBytes.Length != 5 ||
            !ValidPosition(map.Arrival) || !ValidPosition(map.MondainStart) ||
            text.AttackWeapons.Length != Ultima1DosSave.WeaponCount || text.Directions.Length != 5 ||
            text.ArrivalPanels.Length != 4 || !HasEveryKey(text.Messages) ||
            text.KillStrengthened is { Length: not 3 })
            throw new InvalidDataException("Invalid Ultima I final chamber tables.");

        return new(map.Chamber, map.GraphicsLengthBytes, map.Arrival.Coordinates, map.MondainStart.Coordinates,
            map.MondainHitPoints, map.WeaponRanges, text.AttackWeapons, text.Directions, id => text.Messages[id],
            text.ArrivalPanels, text.DefeatPanel, text.GemIntact, text.GemGone,
            text.KillStrengthened ?? [LegacyChamberText.GetString(nameof(ChamberText.KillStrengthened))!]);

        static bool ValidPosition(Point position) =>
            position.X >= 0 && position.X < Ultima1MondainRules.Width &&
            position.Y >= 0 && position.Y < Ultima1MondainRules.Height;
    }

    internal static Ultima1CharacterLabels ReadCharacterLabels(ModuleResources resources)
    {
        var text = resources.Read(SurfaceTextKey, Decode<SurfaceText>).ToCatalogue();
        return new(Names(Ultima1NameList.Attributes, 1), Names(Ultima1NameList.Races), Names(Ultima1NameList.Classes));

        string[] Names(Ultima1NameList list, int first = 0) => Enumerable.Range(first, NameCount(list) - first)
            .Select(index => text.ReadName(list, index)).ToArray();
    }

    private static T Decode<T>(JsonElement json) =>
        json.Deserialize<T>(JsonOptions) ?? throw new InvalidDataException("Missing Ultima I resource document.");

    private static bool HasEveryKey<TKey, TValue>(Dictionary<TKey, TValue> table) where TKey : struct, Enum =>
        table.Count == Enum.GetValues<TKey>().Length && Enum.GetValues<TKey>().All(key => table.ContainsKey(key));

    internal readonly record struct Point(int X, int Y)
    {
        internal (int X, int Y) Coordinates => (X, Y);
    }

    internal sealed record SurfaceTables(
        ushort[] SpawnThresholds, ushort[] MonsterWeights, ushort[] MonsterDamage, ushort[] WeaponRanges,
        ushort[] PursuitThresholds, ushort[] FoodIntervals, Point[] LandmarkPositions,
        ushort[] SignpostRewardAttributes, Ultima1SettlementActor[][] SettlementActors, Point[] DungeonObstacles)
    {
        internal Ultima1Rules ToRules(Ultima1TextCatalogue text)
        {
            if (SpawnThresholds.Length != 10 || MonsterWeights.Length != 15 || MonsterDamage.Length != 15 ||
                WeaponRanges.Length != Ultima1DosSave.WeaponCount ||
                PursuitThresholds.Length != Ultima1DosSave.TransportCount ||
                FoodIntervals.Length != Ultima1DosSave.TransportCount ||
                LandmarkPositions.Length != LandmarkCount || SignpostRewardAttributes.Length != SignpostCount ||
                SettlementActors.Length != SettlementCount ||
                SettlementActors.Any(residents => residents is not { Length: ActorsPerSettlement }) ||
                DungeonObstacles.Length != Ultima1DungeonFloor.ObstacleCount ||
                DungeonObstacles.Any(point => !Ultima1DungeonFloor.IsObstacleCell(point.Coordinates)))
                throw new InvalidDataException("Invalid Ultima I surface rule tables.");

            return new(SpawnThresholds, MonsterWeights, MonsterDamage, WeaponRanges, PursuitThresholds, FoodIntervals)
            {
                Locations = ToLocations(text),
                Inventory = new(text),
                Text = text,
                DungeonObstacles = Array.ConvertAll(DungeonObstacles, point => point.Coordinates)
            };
        }

        internal Ultima1OutdoorLocations ToLocations(Ultima1TextCatalogue text) =>
            new(new(Array.ConvertAll(LandmarkPositions, point => point.Coordinates),
                SignpostRewardAttributes, SettlementActors), text);
    }

    internal sealed record SurfaceText(
        Dictionary<Ultima1Text, string> Messages, Dictionary<Ultima1NameList, string[]> Names,
        Dictionary<Ultima1TextBlock, string[][]> Blocks)
    {
        internal Ultima1TextCatalogue ToCatalogue()
        {
            if (!HasEveryKey(Messages) || Messages.Values.Any(message => message is null) ||
                !HasEveryKey(Names) || Names.Any(entry => entry.Value?.Length != NameCount(entry.Key)) ||
                !HasEveryKey(Blocks) || Blocks.Any(entry => entry.Value?.Length != BlockCount(entry.Key)))
                throw new InvalidDataException("Invalid Ultima I surface text catalogue.");

            return new(id => Messages[id], (list, index) => Names[list][index],
                (block, index) => Blocks[block][index]);
        }
    }

    internal static int NameCount(Ultima1NameList names) => names switch
    {
        Ultima1NameList.Weapons or Ultima1NameList.AttackWeapons => Ultima1DosSave.WeaponCount,
        Ultima1NameList.Races or Ultima1NameList.Classes or Ultima1NameList.Continents or
            Ultima1NameList.CastleQuestMonsters => 4,
        Ultima1NameList.Attributes => 7,
        Ultima1NameList.Spells or Ultima1NameList.Incantations => Ultima1DosSave.SpellCount,
        Ultima1NameList.Armour => Ultima1DosSave.ArmourCount,
        Ultima1NameList.Transports => Ultima1DosSave.TransportCount,
        Ultima1NameList.Gems => Ultima1DosSave.GemCount,
        Ultima1NameList.Landmarks => LandmarkCount + 1,
        Ultima1NameList.Directions => 5,
        Ultima1NameList.DungeonCreatures => Ultima1DungeonFloor.MaximumDepth / 2 *
            Ultima1DungeonFloor.CreatureTypesPerBand,
        _ => throw new ArgumentOutOfRangeException(nameof(names))
    };

    internal static int BlockCount(Ultima1TextBlock block) => block switch
    {
        Ultima1TextBlock.SignpostInscription => SignpostCount,
        Ultima1TextBlock.CastleGemClues => 4,
        Ultima1TextBlock.MerchantHeading => Enum.GetValues<Ultima1Merchant>().Length * Ultima1TextCatalogue.TownCount,
        Ultima1TextBlock.TavernAdvice => 8,
        _ => 1
    };

    internal sealed record SpaceTables(
        Point[][] BerthOffsets, Ultima1SpaceAimBounds[] AimBounds,
        Ultima1SpaceShape Planet, Ultima1SpaceShape Star, Ultima1SpaceShape Station)
    {
        /// <summary>The countdown and death lines (1.8.0 on) and the command and event lines (1.10.0 on).</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Ultima1DosSpaceText? Text { get; init; }
    }

    internal sealed record ChamberTables(
        byte[] Chamber, byte[] GraphicsLengthBytes, Point Arrival, Point MondainStart,
        short MondainHitPoints, ushort[] WeaponRanges);

    internal sealed record ChamberText(
        Dictionary<Ultima1MondainText, string> Messages, string[] AttackWeapons, string[] Directions,
        Ultima1MondainLine[][] ArrivalPanels, Ultima1MondainLine[] DefeatPanel, string[] GemIntact, string[] GemGone)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string[]? KillStrengthened { get; init; }
    }
}
