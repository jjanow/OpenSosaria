namespace OpenSosaria.Core;

/// <summary>Single strings the rules read from the player's game files.</summary>
internal enum Ultima1Text
{
    // Death and resurrection.
    DeathNoticeSuffix, ResurrectionNotice, QuitCommand, QuitOutsideOnly,

    // Command echoes.
    QuestionMark, DropCommand, GetCommand, HyperJumpCommand, KlimbCommand, NoiseCommand, NoiseOn, NoiseOff,
    OpenCommand, StealCommand, TransactCommand, UnlockCommand, ViewChangeCommand, UnrecognizedCommand,

    // Settlement Drop.
    DropCategoryPrompt, DropAcknowledged, DropDonation, DropPencePrompt, DropNothing, DropCannotAfford,
    DropSpellReward, DropItemHeading, DropWeaponPrompt, DropArmourPrompt, DropCancelled, DropItemSeparator,

    // Magic.
    SpellExhausted, CastDirectionPromptPrefix, CastDirectionPromptSuffix, SpellDungeonOnly, CastInvalidDirection,
    MagicMissileCast, KillCast, SpellFailed, PrayerAnswered, PrayerRemovedMonster, PrayerNoEffect,
    CastRefused, DungeonContainerOpened, DungeonCoffin, DungeonChest, DungeonLadderCreated,
    DungeonBlinked, DungeonFieldCreated, DungeonFieldDestroyed,

    // Castle audiences and quests.
    AudienceTitle, AudienceNoThrone, AudienceGuardsAlerted, AudienceOfferLine1, AudienceOfferLine2,
    AudiencePaymentLine1, AudiencePaymentLine2, AudienceCancelled, AudiencePaymentCancelled, AudienceCannotAfford,
    AudienceHealed, AudienceHealedAmountPrefix, AudienceHealedAmountSuffix, QuestActiveLine1, QuestActiveLine2,
    QuestFindLandmark, QuestKillMonster, QuestAssignedLine1, QuestAssignedLine2, QuestRewardGreetingPrefix,
    QuestRewardGreetingSuffix, QuestRewardLine, QuestStrengthReward, QuestStrengthUnit, QuestStrengthSuffix,
    QuestGemReward, ContinuePrompt,

    // Dungeon ladders.
    KlimbNoLadder, KlimbWrongFacing, KlimbUp, KlimbDown, DungeonExitAwardPrefix, DungeonExitAwardUnit,
    DungeonExitAwardSuffix,

    // Dungeon encounter feedback.
    DungeonAttackPrefix, DungeonAttackSuffix, DungeonHitPrefix, DungeonArmourDestroyed, DungeonFoodStolen,
    DungeonMentalAttack, DungeonWeaponStolen, DungeonWeaponVowelArticleEnding, DungeonMimic,
    DungeonWeaponAttack, DungeonCreatureKilled, DungeonCreatureDestroyed, DungeonQuestCompleted,
    DungeonTreasure, DungeonCopper, DungeonSilver, DungeonGold,

    // Get and Steal.
    GetInTown, NothingHere, CacheRefusedLine1, CacheRefusedLine2, CaughtStealing, FoundPrefix, FoundFoodUnit,
    FoundFoodSuffix, FoundArmourArticle, FoundWeaponPrefix,

    // Town merchants.
    TransactTitle, TradeGuardsAlerted, TradeBuyOrSell, TradeNoCounter, TradeCancelled, FoodPricePrefix,
    FoodPriceSuffix, FoodQuantityPromptStart, FoodQuantityPromptEnd, ArmourSaleRefused, FoodSaleRefused,
    WeaponSaleRefused, SpellSaleRefused, TavernSaleRefusedLine1, TavernSaleRefusedLine2, TransportSaleRefusedLine1,
    TransportSaleRefusedLine2, TransportUnavailable, TradeEnded, TradeCannotAfford, TradeSold, TradePurchased,
    FoodPurchased, TavernAdviceIntroduction, TavernAdvice2EndingForMale, TavernAdvice2EndingForFemale,

    // Settlement combat and residents.
    GuardAttacks, AttackMissed, GuardHitPrefix, DamageSuffix, AttackHitPrefix, TargetKing, TargetGuard,
    TargetMerchant, TargetPrincess, TargetBard, TargetJester, TargetPatronForMale, TargetPatronForFemale,
    TargetKilled, CastleKeyFound, BardStole, JesterStole, BardSongLine1, BardSongLine2, JesterSongLine1,
    JesterSongLine2,

    // Ready and Ztats.
    ReadyCategoryPrompt, ReadyNoSelection, ReadyHeading, ReadyWeaponPrompt, ReadyArmourPrompt, ReadySpellPrompt,
    ZtatsCopper, ZtatsSilver, ZtatsGold, ZtatsEnemyVessels, ZtatsLevelPrefix, ZtatsMale, ZtatsFemale, ZtatsMore,
    ZtatsHeading, ZtatsPlayerPrefix,

    // Inform and search.
    InformTownPrefix, InformWater, InformWoods, InformContinentPrefix,

    DungeonSearchPrefix, DungeonSecretDoorFound, DungeonSearchNothing, DungeonOpenCoffin, DungeonUnlockChest,
    DungeonNoContainer, DungeonChestTrap
}

/// <summary>Indexed lists of names.</summary>
internal enum Ultima1NameList
{
    Weapons,
    AttackWeapons,
    Races,
    Classes,
    Attributes,
    Spells,
    Armour,
    Transports,
    Gems,

    /// <summary>Indexed by landmark id, so entry 0 is unused.</summary>
    Landmarks,
    Continents,

    /// <summary>Entry 0 is no direction, then west, east, north and south.</summary>
    Directions,

    /// <summary>Indexed by readied spell.</summary>
    Incantations,

    /// <summary>The monsters named by the even-numbered castles' quests, in castle order.</summary>
    CastleQuestMonsters,

    DungeonCreatures
}

/// <summary>Indexed groups of lines that are shown together.</summary>
internal enum Ultima1TextBlock
{
    /// <summary>Indexed by signpost.</summary>
    SignpostInscription,

    /// <summary>Indexed by continent.</summary>
    CastleGemClues,

    /// <summary>Indexed by <see cref="Ultima1TextCatalogue.MerchantHeadingIndex"/>.</summary>
    MerchantHeading,
    TavernNoCoin,
    AleServed,
    TavernRobbed,

    /// <summary>Indexed by advice number, starting at 0. The second entry lacks its sex-dependent ending.</summary>
    TavernAdvice,
    TavernAdviceSecondPage
}

/// <summary>Reads the game's text by name. The module's platform layout supplies the lookups.</summary>
internal sealed class Ultima1TextCatalogue(
    Func<Ultima1Text, string> read,
    Func<Ultima1NameList, int, string> readName,
    Func<Ultima1TextBlock, int, IReadOnlyList<string>> readBlock)
{
    internal const int TownCount = 8;

    internal string Read(Ultima1Text id) => read(id);

    internal string ReadName(Ultima1NameList list, int index) => readName(list, index);

    internal IReadOnlyList<string> ReadBlock(Ultima1TextBlock block, int index = 0) => readBlock(block, index);

    internal static int MerchantHeadingIndex(Ultima1Merchant merchant, int town) => (int)merchant * TownCount + town;
}
