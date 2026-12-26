using System.Globalization;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal sealed class StartupPreview
{
    internal static readonly (int Row, int Column, string Entry, bool Inverse)[] WelcomeLines =
    [
        (5, 9, "welcome-1-0", false),
        (7, 14, "welcome-1-1", false),
        (9, 16, "welcome-1-2", true),
        (11, 7, "welcome-2-0", false),
        (13, 16, "welcome-2-1", true),
        (16, 1, "welcome-3-0", false),
        (18, 1, "welcome-3-1", false)
    ];

    internal const string ContinueEntry = "welcome-4-0";
    internal const string LoadingEntry = "welcome-8020-0";
    internal const int InputLength = 239;
    internal const int AutomapOption = 3, FirstSharedOption = AutomapOption + 1;
    /// <summary>The rules, the map, what holds for every game, and the way back.</summary>
    internal static int OptionsMenuChoices => FirstSharedOption + SharedOption.All.Count + 1;
    // Durations measured from the complete message to its erasure in the Apple II Plus ROM replay.
    private static readonly TimeSpan ShopFarewellDuration = TimeSpan.FromMilliseconds(934);
    private static readonly TimeSpan StarvationWarningDuration = TimeSpan.FromMilliseconds(43);

    private readonly IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> text;
    private AkalabethStartupSession session;
    private readonly List<(int? Slot, char? RejectedKey, ShopPurchaseResult Result)> purchaseHistory = [];
    private string luckyField = "";
    private string difficultyField = "";
    private string dismissedCastleName = "";
    private int displayedMonsterEvents;
    private TimeSpan shopFarewellRemaining;
    private TimeSpan starvationWarningRemaining;

    internal StartupPreview(AkalabethStartup startup, Apple2TitlePack pack, Apple2TextRom? characterRom = null,
        AkalabethOptions options = default)
    {
        session = startup.StartSession(options: options);
        Title = new(pack);
        DungeonArt = pack.Dungeon;
        OverworldArt = pack.Overworld;
        CharacterRom = characterRom;
        Hud = new(startup.CommandText);
        text = startup.StartupText;
        foreach (var entry in WelcomeLines.Select(line => line.Entry).Append(ContinueEntry).Append(LoadingEntry))
        {
            if (!text.ContainsKey(entry))
                throw new InvalidDataException($"The imported startup table is missing '{entry}'.");
        }
    }

    internal TitlePlayback Title { get; }
    internal Apple2DungeonArt? DungeonArt { get; }
    internal Apple2OverworldArt? OverworldArt { get; }
    internal Apple2TextRom? CharacterRom { get; }
    internal MixedModeHud Hud { get; }
    internal bool Restarting => Surface?.Step is AkalabethSurfaceStep.Starved or AkalabethSurfaceStep.Dead
        or AkalabethSurfaceStep.RestartRequired;
    internal bool InDungeonView => Surface?.Step is AkalabethSurfaceStep.DungeonCommand
        or AkalabethSurfaceStep.DungeonPause or AkalabethSurfaceStep.DungeonStalled
        or AkalabethSurfaceStep.DungeonWeapon or AkalabethSurfaceStep.DungeonAxeMode
        or AkalabethSurfaceStep.DungeonAmuletEffect or AkalabethSurfaceStep.DungeonAttackPause
        || (Restarting && DungeonScene is not null);
    internal AkalabethCharacterCreation Creation => session.Creation;
    internal bool ShowingOptions { get; private set; }
    internal bool AutomapIsOn { get; set; }
    internal Action SwitchAutomap { get; set; } = () => { };
    internal IReadOnlyList<IReadOnlyList<ModuleTextToken>> AttributeLabels => session.Startup.AttributeLabels;
    internal AkalabethOpeningShop? Shop { get; private set; }
    internal AkalabethSurface? Surface { get; private set; }
    internal (int X, int Y)? SurfaceScenePosition { get; private set; }
    internal DungeonView.Scene? DungeonScene { get; private set; }
    internal byte[] DungeonRows { get; } = new byte[Apple2DungeonArt.LayerBytes];
    internal IReadOnlyList<(int? Slot, char? RejectedKey, ShopPurchaseResult Result)> PurchaseHistory => purchaseHistory;
    internal int PurchaseHistoryIndex { get; private set; }
    internal int LivePurchaseHistoryIndex => purchaseHistory.Count;
    internal int Revision { get; private set; }
    internal bool ChoosingCharacter =>
        Creation.Step is AkalabethCreationStep.ReviewRoll or AkalabethCreationStep.SelectClass;
    internal bool HasRetailCombat => session.Startup.CombatText.Count > 0;
    internal bool HasRetailCastle => session.Startup.CastleText.Count > 0;
    internal bool HasRetailMemorial => session.Startup.MemorialText.Count > 0;
    internal bool ShowingStarvationWarning => starvationWarningRemaining > TimeSpan.Zero;
    internal bool EditingCombatPause => HasRetailCombat &&
        Surface?.Step is AkalabethSurfaceStep.DungeonPause or AkalabethSurfaceStep.DungeonAttackPause;
    internal bool ShowsCursor => Editing || ChoosingCharacter || InShop && !LeavingShop || InCastle ||
        HasRetailCombat && CombatChoiceCount > 0 || Title.Stage == TitleStage.Welcome;
    internal bool InShop => Shop is { IsOpen: true } || Surface?.Step == AkalabethSurfaceStep.TownShop;
    internal bool LeavingShop => shopFarewellRemaining > TimeSpan.Zero;
    internal int CombatChoiceCount => Surface?.Step switch
    {
        AkalabethSurfaceStep.DungeonWeapon => (int)AkalabethWeapon.Amulet + 1,
        AkalabethSurfaceStep.DungeonAxeMode => 2,
        AkalabethSurfaceStep.DungeonAmuletEffect => (int)AkalabethAmuletEffect.Transformation,
        _ => 0
    };
    internal string? RetailCombatPrompt => Surface?.Step switch
    {
        AkalabethSurfaceStep.DungeonWeapon when HasRetailCombat => CombatText("weapon"),
        AkalabethSurfaceStep.DungeonAxeMode when HasRetailCombat => CombatText("axe-mode"),
        AkalabethSurfaceStep.DungeonAmuletEffect when HasRetailCombat => CombatText("choice"),
        _ when EditingCombatPause => CombatText("acknowledge") + "?" + Field,
        _ => null
    };
    internal int ChoiceCount => Creation.Step switch
    {
        _ when ShowingOptions => OptionsMenuChoices,
        _ when LeavingShop || ShowingStarvationWarning => 0,
        AkalabethCreationStep.ReviewRoll or AkalabethCreationStep.SelectClass => 2,
        _ when Shop is { IsOpen: true } => Shop.Offers.Count + 1,
        _ when Surface is { Step: AkalabethSurfaceStep.TownShop } surface => surface.Offers.Count + 1,
        _ when AnsweringCastleOffer => 2,
        _ when AcknowledgingCastle => 1,
        _ when Restarting || Surface?.Step is AkalabethSurfaceStep.Statistics or AkalabethSurfaceStep.DungeonPause
            or AkalabethSurfaceStep.DungeonAttackPause => 1,
        _ => CombatChoiceCount
    };
    internal bool EditingCastleName => Surface?.Step == AkalabethSurfaceStep.CastleName;
    internal bool EditingStatistics => Surface?.Step == AkalabethSurfaceStep.Statistics;
    internal bool AnsweringCastleOffer => Surface?.Step == AkalabethSurfaceStep.CastleOffer;
    internal bool AcknowledgingCastle => Surface?.Step is AkalabethSurfaceStep.CastleDismissal
        or AkalabethSurfaceStep.CastleFirstQuest or AkalabethSurfaceStep.CastleReminder
        or AkalabethSurfaceStep.CastleNextQuest or AkalabethSurfaceStep.CastleKnighthood;
    internal bool InCastle => EditingCastleName || AnsweringCastleOffer || AcknowledgingCastle;
    internal string CastleDisplayName => Surface?.Step == AkalabethSurfaceStep.CastleDismissal
        ? dismissedCastleName : Surface!.PlayerName;
    internal bool Editing => EditingCastleName || EditingStatistics || EditingCombatPause || (Title.Stage == TitleStage.Startup &&
        Creation.Step is AkalabethCreationStep.LuckyNumber or AkalabethCreationStep.Difficulty);
    internal string Field { get; private set; } = "";
    internal string LuckyField => Creation.Step == AkalabethCreationStep.LuckyNumber ? Field : luckyField;
    internal string DifficultyField => Creation.Step == AkalabethCreationStep.Difficulty ? Field : difficultyField;

    internal string Text(string entry) => PlainText(text[entry]);
    internal string CombatText(string entry) => PlainText(session.Startup.CombatText[entry]);
    internal string CastleText(string entry) => PlainText(session.Startup.CastleText[entry]);
    internal string MemorialText(string entry) => PlainText(session.Startup.MemorialText[entry]);
    internal string? RawShopText(string entry) => session.Startup.ShopText.TryGetValue(entry, out var tokens)
        ? PlainText(tokens) : null;
    internal string? ShopText(string entry) => RawShopText(entry)?.Trim();
    internal string ItemName(string key) => PlainText(session.Startup.ItemNames[key]).Trim();
    internal string? CreatureName(int type) =>
        session.Startup.CreatureNames.TryGetValue(type.ToString(CultureInfo.InvariantCulture), out var name)
            ? PlainText(name).Trim()
            : null;
    internal static string PlainText(IReadOnlyList<ModuleTextToken> tokens) =>
        string.Concat(tokens.OfType<ModuleTextToken.Text>().Select(token => token.Value));

    /// <summary>Whether a key is waited for, and not the title, the merchant's farewell or the notice of hunger.</summary>
    internal bool KeepsTime => Title.Stage is TitleStage.Welcome or TitleStage.Startup && !LeavingShop && !ShowingStarvationWarning;

    internal void Advance(TimeSpan elapsed)
    {
        Title.Advance(elapsed);
        if (ShowingStarvationWarning)
        {
            starvationWarningRemaining -= elapsed;
            if (!ShowingStarvationWarning)
                Revision++;
        }
        if (!LeavingShop)
            return;

        shopFarewellRemaining -= elapsed;
        if (LeavingShop)
            return;

        purchaseHistory.Clear();
        PurchaseHistoryIndex = 0;
        if (Shop is { IsOpen: true } shop)
        {
            shop.Leave();
            Surface = session.StartSurface();
            if (Surface.Step == AkalabethSurfaceStep.Command)
                ShowSurfacePrompt(Surface);
        }
        else
        {
            FinishSurfaceInteraction(Surface!);
        }
        Revision++;
    }

    /// <summary>Goes on with a saved game, without the title.</summary>
    /// <exception cref="InvalidDataException">The saved game is damaged or belongs to another module.</exception>
    internal void Resume(AkalabethSave save)
    {
        session = session.Startup.Resume(save);
        Surface = session.StartSurface();
        Title.Skip();
        displayedMonsterEvents = 0;
        FinishDungeonInput(Surface);
        Revision++;
    }

    internal void Type(char character)
    {
        if (ShowingOptions || char.IsControl(character))
            return;
        if (Title.Continue())
            return;
        if (Editing && Field.Length < InputLength &&
            (!char.IsHighSurrogate(character) || Field.Length < InputLength - 1))
            Field += character;
    }

    internal void Erase()
    {
        if (Editing && Field.Length > 0)
            Field = Field[..StringInfo.ParseCombiningCharacters(Field)[^1]];
    }

    internal void RejectShopKey(char? key)
    {
        RecordPurchase(null, ShopPurchaseResult.UnknownItem, key);
        Revision++;
    }

    private void RecordPurchase(int? slot, ShopPurchaseResult result, char? rejectedKey = null)
    {
        purchaseHistory.Add((slot, rejectedKey, result));
        PurchaseHistoryIndex = LivePurchaseHistoryIndex;
    }

    internal void PagePurchaseHistory(int direction)
    {
        if (!InShop || LeavingShop)
            return;

        var start = Math.Clamp(PurchaseHistoryIndex + direction, 0, LivePurchaseHistoryIndex);
        if (start != PurchaseHistoryIndex)
        {
            PurchaseHistoryIndex = start;
            Revision++;
        }
    }

    private void ShowSurfacePrompt(AkalabethSurface surface)
    {
        SurfaceScenePosition = surface.Position;
        Hud.Prompt();
    }

    internal void Accept()
    {
        if (ShowingOptions || Title.Continue() || !Editing)
            return;

        if (EditingStatistics || EditingCombatPause)
        {
            Choose(0);
            return;
        }

        if (EditingCastleName)
        {
            Surface!.SubmitCastleName(Field);
            Field = "";
            Revision++;
            return;
        }

        var step = Creation.Step;
        if (Creation.SubmitNumber(Field))
        {
            if (step == AkalabethCreationStep.LuckyNumber)
                luckyField = Field;
            else
                difficultyField = Field;
        }
        Field = "";
    }

    internal void Choose(int index)
    {
        if (index < 0 || index >= ChoiceCount)
            return;

        if (ShowingOptions)
        {
            ChooseOption(index);
            return;
        }

        Revision++;
        switch (Creation.Step)
        {
            case AkalabethCreationStep.ReviewRoll:
                Creation.ReviewRoll(accept: index == 0);
                break;
            case AkalabethCreationStep.SelectClass:
                Creation.SelectClass(index == 0 ? AkalabethClass.Fighter : AkalabethClass.Mage);
                Shop = session.OpenShop();
                break;
            case AkalabethCreationStep.Complete when Shop is { IsOpen: true } shop:
                if (index == shop.Offers.Count)
                {
                    shopFarewellRemaining = ShopFarewellDuration;
                    break;
                }
                var itemKey = shop.Offers[index].ItemKey;
                RecordPurchase(index, shop.Buy(itemKey));
                break;
            case AkalabethCreationStep.Complete when Surface is { } surface:
                ChooseSurface(surface, index);
                break;
        }
    }

    internal void ToggleOptions()
    {
        if (Title.Stage != TitleStage.Welcome)
            return;

        ShowingOptions = !ShowingOptions;
        Revision++;
    }

    private void ChooseOption(int index)
    {
        if (index == OptionsMenuChoices - 1)
        {
            ToggleOptions();
            return;
        }
        if (index >= FirstSharedOption)
        {
            SharedOption.All[index - FirstSharedOption].Next();
            Revision++;
            return;
        }

        if (index == AutomapOption)
        {
            SwitchAutomap();
            Revision++;
            return;
        }

        var options = Creation.Options;
        options = index switch
        {
            0 => options with { PlaybookDifficultyScaling = !options.PlaybookDifficultyScaling },
            1 => options with { KillOnlyExitHitPoints = !options.KillOnlyExitHitPoints },
            2 => options with { RepeatableLuckyNumberZero = !options.RepeatableLuckyNumberZero },
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
        session = session.Startup.StartSession(options: options);
        Revision++;
    }

    internal void TakeSurfaceCommand(AkalabethSurfaceAction action)
    {
        if (Surface is not { Step: AkalabethSurfaceStep.Command } surface)
            return;

        var outcome = surface.TakeCommand(action);
        switch (outcome)
        {
            case AkalabethSurfaceOutcome.Moved:
            case AkalabethSurfaceOutcome.BlockedByMountain:
                Hud.Print(Hud.Text(action.ToString().ToLowerInvariant()));
                if (outcome == AkalabethSurfaceOutcome.BlockedByMountain)
                    Hud.PrintEntry("mountain");
                break;
            case AkalabethSurfaceOutcome.DungeonEntrance:
                Hud.Print(Hud.Text("enter-dungeon"));
                Hud.Print(Hud.Text("wait"));
                displayedMonsterEvents = 0;
                FinishDungeonInput(surface);
                break;
            case AkalabethSurfaceOutcome.Passed:
                Hud.Print(Hud.Text("pass"));
                break;
            case AkalabethSurfaceOutcome.PauseChanged:
                Hud.Print(Hud.Text(surface.PauseEnabled ? "pause-on" : "pause-off"));
                break;
            case AkalabethSurfaceOutcome.Unrecognized:
                Hud.Print(Hud.Text("unknown"));
                break;
            case AkalabethSurfaceOutcome.Unavailable:
                Hud.Print(Hud.Text("unavailable"));
                break;
        }
        if (surface.Step == AkalabethSurfaceStep.Command)
            ShowSurfacePrompt(surface);
        else if (surface.Step == AkalabethSurfaceStep.Starved && outcome != AkalabethSurfaceOutcome.DungeonEntrance)
            RecordStarvation();
        Revision++;
    }

    internal void TakeDungeonCommand(AkalabethDungeonAction action)
    {
        if (Surface is not { Step: AkalabethSurfaceStep.DungeonCommand } surface)
            return;

        var dungeon = surface.Dungeon!;
        var exitAward = dungeon.PendingHitPoints;
        var outcome = surface.TakeDungeonCommand(action);
        displayedMonsterEvents = 0;
        RecordDungeonCommand(action, outcome, surface, exitAward);
        if (outcome == AkalabethDungeonOutcome.PauseChanged ||
            (action == AkalabethDungeonAction.Unknown && outcome == AkalabethDungeonOutcome.Unrecognized))
        {
            Hud.Prompt();
        }
        else if (outcome is not (AkalabethDungeonOutcome.Attack or AkalabethDungeonOutcome.Statistics))
        {
            FinishDungeonInput(surface);
        }
        Revision++;
    }

    private void RecordDungeonCommand(AkalabethDungeonAction action, AkalabethDungeonOutcome outcome,
        AkalabethSurface surface, int exitAward)
    {
        var dungeon = surface.Dungeon!;
        if (action == AkalabethDungeonAction.Forward)
            Hud.Print(Hud.Text("forward"));
        switch (outcome)
        {
            case AkalabethDungeonOutcome.Turned:
                Hud.Print(Hud.Text(action switch
                {
                    AkalabethDungeonAction.TurnLeft => "left",
                    AkalabethDungeonAction.TurnRight => "right",
                    _ => "around"
                }));
                break;
            case AkalabethDungeonOutcome.Unrecognized:
                Hud.Print(Hud.Text("unknown"));
                break;
            case AkalabethDungeonOutcome.Passed:
                Hud.Print(Hud.Text("pass"));
                break;
            case AkalabethDungeonOutcome.PauseChanged:
                Hud.Print(Hud.Text(surface.PauseEnabled ? "pause-on" : "pause-off"));
                break;
            case AkalabethDungeonOutcome.OpenedChest when dungeon.LastChestReward is { } reward:
                Hud.PrintEntry("treasure");
                Hud.Print(reward.Gold.ToString(CultureInfo.InvariantCulture) + Hud.Text("treasure-amount"));
                if (reward.ItemKey is { } key)
                    Hud.Print(Hud.Text("treasure-item") + ItemName(key));
                break;
            case AkalabethDungeonOutcome.Fell:
                Hud.PrintEntry("trap");
                Hud.Print(Hud.Text("falling") + dungeon.Depth.ToString(CultureInfo.InvariantCulture));
                break;
            case AkalabethDungeonOutcome.Descended:
            case AkalabethDungeonOutcome.Ascended:
                var entry = outcome == AkalabethDungeonOutcome.Descended ? "descend" : "ascend";
                Hud.Print(Hud.Text(entry) + dungeon.Depth.ToString(CultureInfo.InvariantCulture));
                break;
            case AkalabethDungeonOutcome.Exited:
                Hud.Print(Hud.Text("leave-dungeon"));
                Hud.Print(Hud.Text("gain"));
                Hud.Print(exitAward.ToString(CultureInfo.InvariantCulture) + Hud.Text("gain-hp"));
                break;
            case AkalabethDungeonOutcome.Attack:
                Hud.Print(Hud.Text("attack"));
                break;
        }
    }

    private void FinishDungeonInput(AkalabethSurface surface)
    {
        for (; displayedMonsterEvents < surface.MonsterEvents.Count; displayedMonsterEvents++)
        {
            var monster = surface.MonsterEvents[displayedMonsterEvents];
            if (HasRetailCombat)
            {
                RecordRetailMonsterEvent(surface, monster);
                continue;
            }
            var name = CreatureName(monster.Type) ?? Hud.Text("creature");
            Hud.Print(monster.Action switch
            {
                AkalabethMonsterAction.Missed => Hud.Text("monster-missed", name),
                AkalabethMonsterAction.Hit => Hud.Text("monster-hit", name, monster.Amount),
                AkalabethMonsterAction.StoleFood => Hud.Text("monster-food", name),
                AkalabethMonsterAction.StoleItem => Hud.Text("monster-item", name),
                _ => Hud.Text("stalled")
            });
        }

        if (surface.Step == AkalabethSurfaceStep.Starved)
            RecordStarvation();
        if (Restarting)
            return;

        DungeonScene = DungeonView.AfterInput(surface, DungeonScene);
        if (surface.Step == AkalabethSurfaceStep.DungeonCommand && DungeonArt is { } art &&
            DungeonView.Compose(art, DungeonScene, DungeonRows) is { } encounter)
        {
            var label = encounter.Creature is { } creature ? CreatureName(creature) : Hud.Text("chest");
            if (label is not null)
                Hud.Print(label, inverse: true);
        }
        if (surface.Step == AkalabethSurfaceStep.Command)
            ShowSurfacePrompt(surface);
        else if (surface.Step == AkalabethSurfaceStep.DungeonCommand)
            Hud.Prompt();
    }

    private void RecordStarvation()
    {
        Hud.Print("");
        Hud.SetPending(Hud.Text("starvation"));
        if (HasRetailMemorial)
            starvationWarningRemaining = StarvationWarningDuration;
    }

    private void RecordRetailMonsterEvent(AkalabethSurface surface, AkalabethMonsterEvent monster)
    {
        switch (monster.Action)
        {
            case AkalabethMonsterAction.Missed:
            case AkalabethMonsterAction.Hit:
                Hud.Print(CombatText("being-attacked"));
                Hud.Print(CombatText("by-creature") + CreatureName(monster.Type));
                PrintCombat(monster.Action == AkalabethMonsterAction.Hit ? "monster-hit" : "monster-miss");
                break;
            case AkalabethMonsterAction.StoleFood:
                Hud.Print(CombatText("food-stolen"));
                break;
            case AkalabethMonsterAction.StoleItem:
                Hud.Print(CombatText("item-stolen") + ItemName(surface.Offers[monster.Slot!.Value].ItemKey));
                break;
            case AkalabethMonsterAction.TheftStalled:
                Hud.Print(Hud.Text("stalled"));
                break;
        }
    }

    private string AttackMessage(AkalabethAttackResult attack)
    {
        var target = attack.TargetType is { } type ? CreatureName(type) : null;
        return attack.Outcome switch
        {
            AkalabethAttackOutcome.Hit => Hud.Text("Hit", target ?? Hud.Text("target"), attack.TargetHitPoints!.Value),
            AkalabethAttackOutcome.Killed => Hud.Text("Killed", target ?? Hud.Text("target"), attack.GoldAward),
            _ => Hud.Text(attack.Outcome.ToString())
        };
    }

    private void FinishAttack(AkalabethSurface surface, bool magic = false)
    {
        if (surface.LastAttack is { } attack)
        {
            if (HasRetailCombat)
            {
                if (surface.LastAmuletChargeSpent)
                    PrintCombat("last-charge");
                RecordRetailAttack(attack, magic);
            }
            else
                Hud.Print(AttackMessage(attack));
        }
        if (surface.Step != AkalabethSurfaceStep.DungeonAttackPause)
            FinishDungeonInput(surface);
    }

    private void RecordRetailAttack(AkalabethAttackResult attack, bool magic)
    {
        if (magic && attack.Outcome is AkalabethAttackOutcome.Missed or AkalabethAttackOutcome.Hit or AkalabethAttackOutcome.Killed)
            Hud.Print(CombatText("magic-attack"));
        switch (attack.Outcome)
        {
            case AkalabethAttackOutcome.Missed:
                Hud.Print(CombatText("missed"));
                break;
            case AkalabethAttackOutcome.Hit:
            case AkalabethAttackOutcome.Killed:
                var target = CreatureName(attack.TargetType!.Value);
                PrintCombat("hit");
                Hud.Print(target + CombatText("target-hp") + attack.TargetHitPoints!.Value.ToString(CultureInfo.InvariantCulture));
                if (attack.Outcome == AkalabethAttackOutcome.Killed)
                {
                    Hud.Print(CombatText("killed") + target);
                    Hud.Print(CombatText("reward"));
                    Hud.Print(attack.GoldAward.ToString(CultureInfo.InvariantCulture) + CombatText("gold-award"));
                }
                break;
            case AkalabethAttackOutcome.UpLadder:
                Hud.Print(CombatText("up-ladder"));
                break;
            case AkalabethAttackOutcome.DownLadder:
                Hud.Print(CombatText("down-ladder"));
                break;
            case AkalabethAttackOutcome.Toad:
            case AkalabethAttackOutcome.Lizard:
                Hud.Print(CombatText("transformed"));
                Hud.Print(CombatText(attack.Outcome == AkalabethAttackOutcome.Toad ? "toad" : "lizard"));
                break;
            case AkalabethAttackOutcome.Backfire:
                PrintCombat("backfire");
                break;
        }
    }

    private void PrintCombat(string entry) => Hud.Print(session.Startup.CombatText[entry]);

    internal void RetryAmuletChoice(int number)
    {
        if (!HasRetailCombat || Surface?.Step != AkalabethSurfaceStep.DungeonAmuletEffect)
            return;
        Hud.Print(CombatText("choice") + number.ToString(CultureInfo.InvariantCulture));
        PrintAmuletOptions();
        Revision++;
    }

    private void PrintAmuletOptions()
    {
        Hud.Print(CombatText("option-up").PadRight(16) + CombatText("option-down"));
        Hud.Print(CombatText("option-kill").PadRight(16) + CombatText("option-transform"));
    }

    private void ChooseWeapon(AkalabethSurface surface, AkalabethWeapon weapon)
    {
        var result = surface.ChooseWeapon(weapon);
        if (HasRetailCombat)
        {
            Hud.Print(CombatText("weapon") + CombatText(weapon.ToString().ToLowerInvariant()));
            if (result == AkalabethWeaponResult.NotOwned)
                Hud.Print(CombatText(weapon == AkalabethWeapon.Amulet ? "no-amulet" : "not-owned"));
            else if (result == AkalabethWeaponResult.ClassRestricted)
                Hud.Print(CombatText(weapon == AkalabethWeapon.Bow ? "mage-bow" : "mage-rapier"));
            else if (surface.Step == AkalabethSurfaceStep.DungeonAmuletEffect)
                PrintAmuletOptions();

            if (result != AkalabethWeaponResult.Accepted)
                Hud.Print(Hud.Text("attack"));
        }
        else if (result != AkalabethWeaponResult.Accepted)
        {
            Hud.Print(Hud.Text(result.ToString()));
        }

        if (result == AkalabethWeaponResult.Accepted &&
            surface.Step is not (AkalabethSurfaceStep.DungeonAxeMode or AkalabethSurfaceStep.DungeonAmuletEffect))
            FinishAttack(surface, magic: weapon == AkalabethWeapon.Amulet);
    }

    private void ChooseSurface(AkalabethSurface surface, int index)
    {
        switch (surface.Step)
        {
            case AkalabethSurfaceStep.CastleOffer:
                if (index == 1)
                    dismissedCastleName = surface.PlayerName;
                surface.AnswerCastleOffer(accept: index == 0);
                break;
            case AkalabethSurfaceStep.TownShop when index < surface.Offers.Count:
                var itemKey = surface.Offers[index].ItemKey;
                RecordPurchase(index, surface.Buy(itemKey));
                break;
            case AkalabethSurfaceStep.TownShop:
                shopFarewellRemaining = ShopFarewellDuration;
                break;
            case AkalabethSurfaceStep.Statistics:
                Field = "";
                FinishSurfaceInteraction(surface);
                break;
            case AkalabethSurfaceStep.CastleDismissal:
            case AkalabethSurfaceStep.CastleFirstQuest:
            case AkalabethSurfaceStep.CastleReminder:
            case AkalabethSurfaceStep.CastleNextQuest:
            case AkalabethSurfaceStep.CastleKnighthood:
                dismissedCastleName = "";
                FinishSurfaceInteraction(surface);
                break;
            case AkalabethSurfaceStep.DungeonWeapon:
                ChooseWeapon(surface, (AkalabethWeapon)index);
                break;
            case AkalabethSurfaceStep.DungeonAxeMode:
                surface.ChooseAxeMode(throwAxe: index == 1);
                if (HasRetailCombat)
                    Hud.Print(CombatText("axe-mode") + CombatText(index == 1 ? "throw" : "swing"));
                FinishAttack(surface);
                break;
            case AkalabethSurfaceStep.DungeonAmuletEffect:
                surface.ChooseAmuletEffect((AkalabethAmuletEffect)(index + 1));
                if (HasRetailCombat)
                    Hud.Print(CombatText("choice") + (index + 1).ToString(CultureInfo.InvariantCulture));
                FinishAttack(surface, magic: true);
                break;
            case AkalabethSurfaceStep.DungeonAttackPause:
            case AkalabethSurfaceStep.DungeonPause:
                if (EditingCombatPause)
                    Hud.Print(RetailCombatPrompt!);
                Field = "";
                surface.CompleteInteraction();
                FinishDungeonInput(surface);
                break;
            case AkalabethSurfaceStep.Starved:
            case AkalabethSurfaceStep.Dead:
            case AkalabethSurfaceStep.RestartRequired:
                session.Restart();
                Shop = null;
                Surface = null;
                SurfaceScenePosition = null;
                DungeonScene = null;
                Hud.Clear();
                purchaseHistory.Clear();
                PurchaseHistoryIndex = 0;
                Field = luckyField = difficultyField = "";
                break;
        }
    }

    private void FinishSurfaceInteraction(AkalabethSurface surface)
    {
        Hud.Clear();
        displayedMonsterEvents = 0;
        surface.CompleteInteraction();
        FinishDungeonInput(surface);
    }
}
