using System.Buffers.Binary;
using OpenSosaria.Core;
using static OpenSosaria.Data.Ultima1ModuleRules;
using static OpenSosaria.Core.Ultima1OutdoorLocations;

namespace OpenSosaria.Data;

/// <summary>Maps each rule table and string the Core rules name to its place in the DOS rules executable.</summary>
internal static class Ultima1DosLayout
{
    private const int DataSegment = 0x0d48;
    private const int DataOffset = DataSegment << 4;
    private const int DataLength = 0x3a23;

    // Word tables.
    private const int SpawnThresholds = 0x16cc;
    private const int SpawnLevelCount = 10;
    private const int MonsterWeights = 0x3698;
    private const int MonsterDamage = 0x368c;
    private const int MonsterCount = 15;
    private const int WeaponRanges = 0x26de;
    private const int PursuitThresholds = 0x36e8;
    private const int FoodIntervals = 0x36f8;
    private const int SignpostRewardAttributes = 0x3708;
    private const int DungeonObstacleFirst = 0x3820;
    private const int DungeonObstacleSecond = 0x3840;

    // One byte per landmark.
    private const int LandmarkColumns = 0x18c8;
    private const int LandmarkRows = 0x191c;

    // Four words per actor: frame, column, row and hit points.
    private const int SettlementActors = 0x31dc;
    private const int ActorRecordSize = 8;

    // Lines that more than one block shows.
    private const int ArmourAndWeaponShopSecondLine = 0x5e4;
    private const int SharedWeaponShopHeading = 0x697;
    private const int SharedSignpostFirstLine = 0xac8;

    private static readonly int[] CastleQuestMonsters = [0x12f1, 0x1302, 0x1313, 0x131d];

    private static readonly int[][] SignpostInscriptions =
    [
        [0x99e, 0x9b6],
        [0x9c7, 0x9dd],
        [0x9f9, 0xa07],
        [0xa21, 0xa30, 0xa44, 0xa5c, 0xa6b, 0xa7d, 0xa96, 0xaae],
        [SharedSignpostFirstLine, 0xad8, 0xae8, 0xb02],
        [SharedSignpostFirstLine, 0xb1c],
        [SharedSignpostFirstLine, 0xb2e],
        [0xb44, 0xb59]
    ];

    private static readonly int[][] CastleGemClues =
    [
        [0x13ab, 0x13ca, 0x13e6],
        [0x1405, 0x1423, 0x143e, 0x1459],
        [0x146f, 0x148b, 0x14a6, 0x14c0],
        [0x14d4, 0x14f2, 0x1510, 0x152e]
    ];

    // One row per merchant in Ultima1Merchant order, one entry per town layout.
    private static readonly int[][][] MerchantHeadings =
    [
        [[0x5d1, ArmourAndWeaponShopSecondLine], [0x5fe], [0x60c], [0x61a], [], [0x62f], [], [0x64d]],
        [[0x747], [0x766], [], [0x77f], [0x78d], [0x7a4], [0x7b6], [0x7d3]],
        [[0x660, ArmourAndWeaponShopSecondLine], [0x673], [0x686], [SharedWeaponShopHeading], [0x6ac], [0x6bd], [0x6cc],
            [SharedWeaponShopHeading]],
        [[0x6dc], [0x6f4], [0x705], [0x714], [], [], [], [0x733]],
        [[0x7ec], [0x7f8], [0x80a], [0x819], [], [0x828], [0x836], [0x84a]],
        [[0x553, 0x569], [], [], [0x579], [], [0x590], [], [0x5ac, 0x5c5]]
    ];

    private static readonly int[] TavernNoCoin = [0x10d0, 0x10e0, 0x10f9];
    private static readonly int[] AleServed = [0x110e, 0x1128, 0x113f];
    private static readonly int[] TavernRobbed = [0xddf, 0xdf7, 0xe0b];

    private static readonly int[][] TavernAdvice =
    [
        [0xe1a, 0xe2e, 0xe43, 0xe5a],
        [0xe6c],
        [0xe89, 0xea6, 0xec3, 0xee2],
        [0xef7],
        [0xf12, 0xf26],
        [0xf34, 0xf51],
        [0xf6f],
        [0xf85, 0xfa2, 0xfc0, 0xfde, 0xffb]
    ];

    private static readonly int[] TavernAdviceSecondPage = [0x1005, 0x1023, 0x1041, 0x105a, 0x1077, 0x1095, 0x10b2];

    /// <summary>Decodes the surface and dungeon resources from the player's DOS executable at import.</summary>
    internal static (SurfaceTables Tables, SurfaceText Text) Decode(ReadOnlySpan<byte> loadImage)
    {
        var data = loadImage.Slice(DataOffset, DataLength).ToArray();
        var (landmarks, rewards, actors) = DecodeLocations(data);
        var first = ReadTable(data, DungeonObstacleFirst, Ultima1DungeonFloor.ObstacleCount);
        var second = ReadTable(data, DungeonObstacleSecond, Ultima1DungeonFloor.ObstacleCount);
        var obstacles = first.Zip(second, (x, y) => new Point(x, y)).ToArray();
        var tables = new SurfaceTables(
            ReadTable(data, SpawnThresholds, SpawnLevelCount), ReadTable(data, MonsterWeights, MonsterCount),
            ReadTable(data, MonsterDamage, MonsterCount), ReadTable(data, WeaponRanges, Ultima1DosSave.WeaponCount),
            ReadTable(data, PursuitThresholds, Ultima1DosSave.TransportCount),
            ReadTable(data, FoodIntervals, Ultima1DosSave.TransportCount), landmarks, rewards, actors, obstacles);
        var lookup = ReadText(data);
        var text = new SurfaceText(
            Enum.GetValues<Ultima1Text>().ToDictionary(id => id, lookup.Read),
            Enum.GetValues<Ultima1NameList>().ToDictionary(list => list, list => Enumerable.Range(0, NameCount(list))
                .Select(index => list == Ultima1NameList.Landmarks && index == 0 ? "" : lookup.ReadName(list, index))
                .ToArray()),
            Enum.GetValues<Ultima1TextBlock>().ToDictionary(block => block, block => Enumerable.Range(0, BlockCount(block))
                .Select(index => lookup.ReadBlock(block, index).ToArray()).ToArray()));
        return (tables, text);
    }

    /// <summary>Reads the landmark and settlement tables from the executable's data segment.</summary>
    internal static Ultima1OutdoorLocations ReadLocations(byte[] data)
    {
        var (landmarks, rewards, actors) = DecodeLocations(data);
        return new(new(Array.ConvertAll(landmarks, point => point.Coordinates), rewards, actors), ReadText(data));
    }

    private static (Point[] Landmarks, ushort[] Rewards, Ultima1SettlementActor[][] Actors) DecodeLocations(byte[] data)
    {
        var landmarks = new Point[LandmarkCount];
        for (var i = 0; i < landmarks.Length; i++)
            landmarks[i] = new(data[LandmarkColumns + i], data[LandmarkRows + i]);

        var actors = new Ultima1SettlementActor[SettlementCount][];
        for (var layout = 0; layout < actors.Length; layout++)
        {
            var residents = new Ultima1SettlementActor[ActorsPerSettlement];
            for (var i = 0; i < residents.Length; i++)
            {
                var offset = SettlementActors + (layout * ActorsPerSettlement + i) * ActorRecordSize;
                residents[i] = new((short)ReadWord(data, offset), ReadWord(data, offset + 2),
                    ReadWord(data, offset + 4), ReadWord(data, offset + 6));
            }
            actors[layout] = residents;
        }

        return (landmarks, ReadTable(data, SignpostRewardAttributes, SignpostCount), actors);
    }

    /// <summary>Reads strings from the executable's data segment as the rules ask for them.</summary>
    internal static Ultima1TextCatalogue ReadText(byte[] data)
    {
        return new(id => ReadString(TextOffset(id)), ReadName,
            (block, index) => Array.AsReadOnly(Array.ConvertAll(BlockOffsets(block, index), ReadString)));

        string ReadName(Ultima1NameList list, int index) => list == Ultima1NameList.CastleQuestMonsters
            ? ReadString(CastleQuestMonsters[index])
            : ReadString(ReadWord(data, PointerTable(list) + index * sizeof(ushort)));

        string ReadString(int offset)
        {
            if (offset >= data.Length)
                throw new InvalidDataException("The DOS outdoor text pointer is outside the data segment.");

            var text = data.AsSpan(offset);
            var length = text.IndexOf((byte)0);
            if (length < 0)
                throw new InvalidDataException("The DOS outdoor text has no terminator.");
            return Ultima1CharacterCreation.NameEncoding.GetString(text[..length]);
        }
    }

    private static int PointerTable(Ultima1NameList list) => list switch
    {
        Ultima1NameList.Weapons => 0x277e,
        Ultima1NameList.AttackWeapons => 0x2804,
        Ultima1NameList.Races => 0x283c,
        Ultima1NameList.Classes => 0x2860,
        Ultima1NameList.Attributes => 0x28aa,
        Ultima1NameList.Spells => 0x2910,
        Ultima1NameList.Armour => 0x2968,
        Ultima1NameList.Transports => 0x29ae,
        Ultima1NameList.Gems => 0x29e4,
        Ultima1NameList.Landmarks => 0x307c,
        Ultima1NameList.Continents => 0x3174,
        Ultima1NameList.Directions => 0x37d4,
        Ultima1NameList.Incantations => 0x2b56,
        Ultima1NameList.DungeonCreatures => 0x3930,
        _ => throw new ArgumentOutOfRangeException(nameof(list))
    };

    private static int[] BlockOffsets(Ultima1TextBlock block, int index) => block switch
    {
        Ultima1TextBlock.SignpostInscription => SignpostInscriptions[index],
        Ultima1TextBlock.CastleGemClues => CastleGemClues[index],
        Ultima1TextBlock.MerchantHeading =>
            MerchantHeadings[index / Ultima1TextCatalogue.TownCount][index % Ultima1TextCatalogue.TownCount],
        Ultima1TextBlock.TavernNoCoin => TavernNoCoin,
        Ultima1TextBlock.AleServed => AleServed,
        Ultima1TextBlock.TavernRobbed => TavernRobbed,
        Ultima1TextBlock.TavernAdvice => TavernAdvice[index],
        Ultima1TextBlock.TavernAdviceSecondPage => TavernAdviceSecondPage,
        _ => throw new ArgumentOutOfRangeException(nameof(block))
    };

    private static int TextOffset(Ultima1Text id) => id switch
    {
        Ultima1Text.DeathNoticeSuffix => 0x39fa,
        Ultima1Text.QuitCommand => 0x0d44,
        Ultima1Text.QuitOutsideOnly => 0x0d4c,
        Ultima1Text.ResurrectionNotice => 0x3a0a,
        Ultima1Text.QuestionMark => 0x0235,
        Ultima1Text.DropCommand => 0x0423,
        Ultima1Text.DropCategoryPrompt => 0x0429,
        Ultima1Text.DropAcknowledged => 0x03cb,
        Ultima1Text.DropDonation => 0x03cf,
        Ultima1Text.DropPencePrompt => 0x03d7,
        Ultima1Text.DropNothing => 0x03df,
        Ultima1Text.DropCannotAfford => 0x03e4,
        Ultima1Text.DropSpellReward => 0x03fd,
        Ultima1Text.DropItemHeading => 0x0407,
        Ultima1Text.DropWeaponPrompt => 0x040e,
        Ultima1Text.DropArmourPrompt => 0x041a,
        Ultima1Text.DropCancelled => 0x0220,
        Ultima1Text.DropItemSeparator => 0x0417,
        Ultima1Text.GetCommand => 0x0c25,
        Ultima1Text.HyperJumpCommand => 0x0c2f,
        Ultima1Text.KlimbCommand => 0x0cdc,
        Ultima1Text.NoiseCommand => 0x0d05,
        Ultima1Text.NoiseOn => 0x0d0c,
        Ultima1Text.NoiseOff => 0x0d0f,
        Ultima1Text.OpenCommand => 0x0d13,
        Ultima1Text.StealCommand => 0x0da0,
        Ultima1Text.TransactCommand => 0x162d,
        Ultima1Text.UnlockCommand => 0x16a4,
        Ultima1Text.ViewChangeCommand => 0x1637,
        Ultima1Text.UnrecognizedCommand => 0x16c6,
        Ultima1Text.SpellExhausted => 0x0394,
        Ultima1Text.CastDirectionPromptPrefix => 0x038e,
        Ultima1Text.CastDirectionPromptSuffix => 0x0237,
        Ultima1Text.SpellDungeonOnly => 0x03af,
        Ultima1Text.CastInvalidDirection => 0x01e9,
        Ultima1Text.MagicMissileCast => 0x0360,
        Ultima1Text.KillCast => 0x0371,
        Ultima1Text.SpellFailed => 0x032a,
        Ultima1Text.PrayerAnswered => 0x0332,
        Ultima1Text.PrayerRemovedMonster => 0x033b,
        Ultima1Text.PrayerNoEffect => 0x034c,
        Ultima1Text.CastRefused => 0x0385,
        Ultima1Text.DungeonContainerOpened => 0x02d8,
        Ultima1Text.DungeonCoffin => 0x02e1,
        Ultima1Text.DungeonChest => 0x02e8,
        Ultima1Text.DungeonLadderCreated => 0x02ee,
        Ultima1Text.DungeonBlinked => 0x02fe,
        Ultima1Text.DungeonSearchPrefix => 0x0c3a,
        Ultima1Text.DungeonSecretDoorFound => 0x0c4a,
        Ultima1Text.DungeonSearchNothing => 0x0220,
        Ultima1Text.DungeonOpenCoffin => 0x0d18,
        Ultima1Text.DungeonUnlockChest => 0x163d,
        Ultima1Text.DungeonNoContainer => 0x0d20,
        Ultima1Text.DungeonChestTrap => 0x1644,
        Ultima1Text.DungeonFieldCreated => 0x030a,
        Ultima1Text.DungeonFieldDestroyed => 0x0319,
        Ultima1Text.AudienceTitle => 0x156a,
        Ultima1Text.AudienceNoThrone => 0x157d,
        Ultima1Text.AudienceGuardsAlerted => 0x158d,
        Ultima1Text.AudienceOfferLine1 => 0x15a5,
        Ultima1Text.AudienceOfferLine2 => 0x15bb,
        Ultima1Text.AudiencePaymentLine1 => 0x15d0,
        Ultima1Text.AudiencePaymentLine2 => 0x15d6,
        Ultima1Text.AudienceCancelled => 0x15c8,
        Ultima1Text.AudiencePaymentCancelled => 0x03df,
        Ultima1Text.AudienceCannotAfford => 0x03e4,
        Ultima1Text.AudienceHealed => 0x15e1,
        Ultima1Text.AudienceHealedAmountPrefix => 0x15f7,
        Ultima1Text.AudienceHealedAmountSuffix => 0x15fd,
        Ultima1Text.QuestActiveLine1 => 0x1609,
        Ultima1Text.QuestActiveLine2 => 0x161d,
        Ultima1Text.QuestFindLandmark => 0x1328,
        Ultima1Text.QuestKillMonster => 0x12df,
        Ultima1Text.QuestAssignedLine1 => 0x133a,
        Ultima1Text.QuestAssignedLine2 => 0x134e,
        Ultima1Text.QuestRewardGreetingPrefix => 0x1543,
        Ultima1Text.QuestRewardGreetingSuffix => 0x1548,
        Ultima1Text.QuestRewardLine => 0x1555,
        Ultima1Text.QuestStrengthReward => 0x1361,
        Ultima1Text.QuestStrengthUnit => 0x137b,
        Ultima1Text.QuestStrengthSuffix => 0x1382,
        Ultima1Text.QuestGemReward => 0x1390,
        Ultima1Text.ContinuePrompt => 0x19d2,
        Ultima1Text.KlimbNoLadder => 0x0ce3,
        Ultima1Text.KlimbWrongFacing => 0x0cea,
        Ultima1Text.KlimbUp => 0x0cb1,
        Ultima1Text.KlimbDown => 0x0ccc,
        Ultima1Text.DungeonExitAwardPrefix => 0x0b8d,
        Ultima1Text.DungeonExitAwardUnit => 0x0cbf,
        Ultima1Text.DungeonExitAwardSuffix => 0x0cc5,
        Ultima1Text.DungeonAttackPrefix => 0x16f0,
        Ultima1Text.DungeonAttackSuffix => 0x018d,
        Ultima1Text.DungeonHitPrefix => 0x01ac,
        Ultima1Text.DungeonArmourDestroyed => 0x16fd,
        Ultima1Text.DungeonFoodStolen => 0x170e,
        Ultima1Text.DungeonMentalAttack => 0x1729,
        Ultima1Text.DungeonWeaponStolen => 0x1738,
        Ultima1Text.DungeonWeaponVowelArticleEnding => 0x1746,
        Ultima1Text.DungeonMimic => 0x085d,
        Ultima1Text.DungeonWeaponAttack => 0x0228,
        Ultima1Text.DungeonCreatureKilled => 0x01be,
        Ultima1Text.DungeonCreatureDestroyed => 0x01b2,
        Ultima1Text.DungeonQuestCompleted => 0x0b66,
        Ultima1Text.DungeonTreasure => 0x01c7,
        Ultima1Text.DungeonCopper => 0x0192,
        Ultima1Text.DungeonSilver => 0x019c,
        Ultima1Text.DungeonGold => 0x01a5,
        Ultima1Text.GetInTown => 0x0c29,
        Ultima1Text.NothingHere => 0x0c14,
        Ultima1Text.CacheRefusedLine1 => 0x0bef,
        Ultima1Text.CacheRefusedLine2 => 0x0c08,
        Ultima1Text.CaughtStealing => 0x0d63,
        Ultima1Text.FoundPrefix => 0x0c3a,
        Ultima1Text.FoundFoodUnit => 0x0d8e,
        Ultima1Text.FoundFoodSuffix => 0x0d97,
        Ultima1Text.FoundArmourArticle => 0x0d9d,
        Ultima1Text.FoundWeaponPrefix => 0x0d7d,
        Ultima1Text.TransactTitle => 0x1269,
        Ultima1Text.TradeGuardsAlerted => 0x1272,
        Ultima1Text.TradeBuyOrSell => 0x12a5,
        Ultima1Text.TradeNoCounter => 0x128a,
        Ultima1Text.TradeCancelled => 0x12b2,
        Ultima1Text.FoodPricePrefix => 0x11da,
        Ultima1Text.FoodPriceSuffix => 0x11f2,
        Ultima1Text.FoodQuantityPromptStart => 0x11f9,
        Ultima1Text.FoodQuantityPromptEnd => 0x1213,
        Ultima1Text.ArmourSaleRefused => 0x1186,
        Ultima1Text.FoodSaleRefused => 0x11c3,
        Ultima1Text.WeaponSaleRefused => 0x1164,
        Ultima1Text.SpellSaleRefused => 0x11a5,
        Ultima1Text.TavernSaleRefusedLine1 => 0x1143,
        Ultima1Text.TavernSaleRefusedLine2 => 0x115b,
        Ultima1Text.TransportSaleRefusedLine1 => 0x1231,
        Ultima1Text.TransportSaleRefusedLine2 => 0x1249,
        Ultima1Text.TransportUnavailable => 0x1255,
        Ultima1Text.TradeEnded => 0x0220,
        Ultima1Text.TradeCannotAfford => 0x0db2,
        Ultima1Text.TradeSold => 0x0dac,
        Ultima1Text.TradePurchased => 0x0da6,
        Ultima1Text.FoodPurchased => 0x1225,
        Ultima1Text.TavernAdviceIntroduction => 0x0dcc,
        Ultima1Text.TavernAdvice2EndingForMale => 0x0e7a,
        Ultima1Text.TavernAdvice2EndingForFemale => 0x0e81,
        Ultima1Text.GuardAttacks => 0x04c5,
        Ultima1Text.AttackMissed => 0x01e1,
        Ultima1Text.GuardHitPrefix => 0x04d8,
        Ultima1Text.DamageSuffix => 0x01d8,
        Ultima1Text.AttackHitPrefix => 0x04e0,
        Ultima1Text.TargetKing => 0x04e5,
        Ultima1Text.TargetGuard => 0x04ec,
        Ultima1Text.TargetMerchant => 0x04f4,
        Ultima1Text.TargetPrincess => 0x04ff,
        Ultima1Text.TargetBard => 0x050a,
        Ultima1Text.TargetJester => 0x0511,
        Ultima1Text.TargetPatronForMale => 0x051a,
        Ultima1Text.TargetPatronForFemale => 0x0522,
        Ultima1Text.TargetKilled => 0x052b,
        Ultima1Text.CastleKeyFound => 0x0533,
        Ultima1Text.BardStole => 0x0443,
        Ultima1Text.JesterStole => 0x0459,
        Ultima1Text.BardSongLine1 => 0x0476,
        Ultima1Text.BardSongLine2 => 0x048b,
        Ultima1Text.JesterSongLine1 => 0x049b,
        Ultima1Text.JesterSongLine2 => 0x04b3,
        Ultima1Text.ReadyCategoryPrompt => 0x26a3,
        Ultima1Text.ReadyNoSelection => 0x26be,
        Ultima1Text.ReadyHeading => 0x267e,
        Ultima1Text.ReadyWeaponPrompt => 0x2689,
        Ultima1Text.ReadyArmourPrompt => 0x2692,
        Ultima1Text.ReadySpellPrompt => 0x269b,
        Ultima1Text.ZtatsCopper => 0x399d,
        Ultima1Text.ZtatsSilver => 0x39ab,
        Ultima1Text.ZtatsGold => 0x39b9,
        Ultima1Text.ZtatsEnemyVessels => 0x39c7,
        Ultima1Text.ZtatsLevelPrefix => 0x3984,
        Ultima1Text.ZtatsMale => 0x398d,
        Ultima1Text.ZtatsFemale => 0x3994,
        Ultima1Text.ZtatsMore => 0x3962,
        Ultima1Text.ZtatsHeading => 0x396f,
        Ultima1Text.ZtatsPlayerPrefix => 0x397b,
        Ultima1Text.InformTownPrefix => 0x0c6b,
        Ultima1Text.InformWater => 0x0c78,
        Ultima1Text.InformWoods => 0x0c87,
        Ultima1Text.InformContinentPrefix => 0x0c9c,
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    private static ushort[] ReadTable(ReadOnlySpan<byte> data, int offset, int count)
    {
        var values = new ushort[count];
        for (var index = 0; index < count; index++)
            values[index] = ReadWord(data, offset + index * sizeof(ushort));
        return values;
    }

    private static ushort ReadWord(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(data[offset..]);
}
