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
    internal const int PurchaseHistoryRows = 4;
    private static readonly TimeSpan ShopFarewellDuration = TimeSpan.FromMilliseconds(750);

    private readonly IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> text;
    private readonly AkalabethStartupSession session;
    private readonly List<(string? ItemKey, ShopPurchaseResult Result)> purchaseHistory = [];
    private string luckyField = "";
    private string difficultyField = "";
    private string dismissedCastleName = "";
    private int displayedMonsterEvents;
    private TimeSpan shopFarewellRemaining;

    internal StartupPreview(AkalabethStartup startup, Apple2TitlePack pack)
    {
        session = startup.StartSession();
        Title = new(pack);
        DungeonArt = pack.Dungeon;
        OverworldArt = pack.Overworld;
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
    internal MixedModeHud Hud { get; }
    internal bool Restarting => Surface?.Step is AkalabethSurfaceStep.Starved or AkalabethSurfaceStep.Dead
        or AkalabethSurfaceStep.RestartRequired;
    internal bool InDungeonView => Surface?.Step is AkalabethSurfaceStep.DungeonCommand
        or AkalabethSurfaceStep.DungeonPause or AkalabethSurfaceStep.DungeonStalled
        or AkalabethSurfaceStep.DungeonWeapon or AkalabethSurfaceStep.DungeonAxeMode
        or AkalabethSurfaceStep.DungeonAmuletEffect or AkalabethSurfaceStep.DungeonAttackPause
        || (Restarting && DungeonScene is not null);
    internal AkalabethCharacterCreation Creation => session.Creation;
    internal IReadOnlyList<IReadOnlyList<ModuleTextToken>> AttributeLabels => session.Startup.AttributeLabels;
    internal AkalabethOpeningShop? Shop { get; private set; }
    internal AkalabethSurface? Surface { get; private set; }
    internal (int X, int Y)? SurfaceScenePosition { get; private set; }
    internal DungeonView.Scene? DungeonScene { get; private set; }
    internal byte[] DungeonRows { get; } = new byte[Apple2DungeonArt.LayerBytes];
    internal IReadOnlyList<(string? ItemKey, ShopPurchaseResult Result)> PurchaseHistory => purchaseHistory;
    internal int PurchaseHistoryStart { get; private set; }
    internal int LatestPurchaseHistoryStart => Math.Max(0, purchaseHistory.Count - PurchaseHistoryRows);
    internal int Revision { get; private set; }
    internal bool ChoosingCharacter =>
        Creation.Step is AkalabethCreationStep.ReviewRoll or AkalabethCreationStep.SelectClass;
    internal bool InShop => Shop is { IsOpen: true } || Surface?.Step == AkalabethSurfaceStep.TownShop;
    internal bool LeavingShop => shopFarewellRemaining > TimeSpan.Zero;
    internal int CombatChoiceCount => Surface?.Step switch
    {
        AkalabethSurfaceStep.DungeonWeapon => (int)AkalabethWeapon.Amulet + 1,
        AkalabethSurfaceStep.DungeonAxeMode => 2,
        AkalabethSurfaceStep.DungeonAmuletEffect => (int)AkalabethAmuletEffect.Transformation,
        _ => 0
    };
    internal int ChoiceCount => Creation.Step switch
    {
        _ when LeavingShop => 0,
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
    internal bool Editing => EditingCastleName || EditingStatistics || (Title.Stage == TitleStage.Startup &&
        Creation.Step is AkalabethCreationStep.LuckyNumber or AkalabethCreationStep.Difficulty);
    internal string Field { get; private set; } = "";
    internal string LuckyField => Creation.Step == AkalabethCreationStep.LuckyNumber ? Field : luckyField;
    internal string DifficultyField => Creation.Step == AkalabethCreationStep.Difficulty ? Field : difficultyField;

    internal string Text(string entry) => PlainText(text[entry]);
    internal string? ShopText(string entry) => session.Startup.ShopText.TryGetValue(entry, out var tokens)
        ? PlainText(tokens).Trim() : null;
    internal string ItemName(string key) => PlainText(session.Startup.ItemNames[key]).Trim();
    internal string? CreatureName(int type) =>
        session.Startup.CreatureNames.TryGetValue(type.ToString(CultureInfo.InvariantCulture), out var name)
            ? PlainText(name).Trim()
            : null;
    internal static string PlainText(IReadOnlyList<ModuleTextToken> tokens) =>
        string.Concat(tokens.OfType<ModuleTextToken.Text>().Select(token => token.Value));

    internal void Advance(TimeSpan elapsed)
    {
        Title.Advance(elapsed);
        if (!LeavingShop)
            return;

        shopFarewellRemaining -= elapsed;
        if (LeavingShop)
            return;

        purchaseHistory.Clear();
        PurchaseHistoryStart = 0;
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

    internal void Type(char character)
    {
        if (char.IsControl(character))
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

    internal void RejectShopKey()
    {
        RecordPurchase(null, ShopPurchaseResult.UnknownItem);
        Revision++;
    }

    private void RecordPurchase(string? itemKey, ShopPurchaseResult result)
    {
        purchaseHistory.Add((itemKey, result));
        PurchaseHistoryStart = LatestPurchaseHistoryStart;
    }

    internal void PagePurchaseHistory(int direction)
    {
        if (!InShop || LeavingShop)
            return;

        var start = Math.Clamp(PurchaseHistoryStart + direction * PurchaseHistoryRows, 0, LatestPurchaseHistoryStart);
        if (start != PurchaseHistoryStart)
        {
            PurchaseHistoryStart = start;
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
        if (Title.Continue() || !Editing)
            return;

        if (EditingStatistics)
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
                RecordPurchase(itemKey, shop.Buy(itemKey));
                break;
            case AkalabethCreationStep.Complete when Surface is { } surface:
                ChooseSurface(surface, index);
                break;
        }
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
                    Hud.Print(Hud.Text("mountain"));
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
                Hud.Print(Hud.Text("treasure"));
                Hud.Print(reward.Gold.ToString(CultureInfo.InvariantCulture) + Hud.Text("treasure-amount"));
                if (reward.ItemKey is { } key)
                    Hud.Print(Hud.Text("treasure-item") + ItemName(key));
                break;
            case AkalabethDungeonOutcome.Fell:
                Hud.Print(Hud.Text("trap"));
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

    private void FinishAttack(AkalabethSurface surface)
    {
        if (surface.LastAttack is { } attack)
            Hud.Print(AttackMessage(attack));
        if (surface.Step != AkalabethSurfaceStep.DungeonAttackPause)
            FinishDungeonInput(surface);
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
                RecordPurchase(itemKey, surface.Buy(itemKey));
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
                var result = surface.ChooseWeapon((AkalabethWeapon)index);
                if (result != AkalabethWeaponResult.Accepted)
                    Hud.Print(Hud.Text(result.ToString()));
                else if (surface.Step is not (AkalabethSurfaceStep.DungeonAxeMode or AkalabethSurfaceStep.DungeonAmuletEffect))
                    FinishAttack(surface);
                break;
            case AkalabethSurfaceStep.DungeonAxeMode:
                surface.ChooseAxeMode(throwAxe: index == 1);
                FinishAttack(surface);
                break;
            case AkalabethSurfaceStep.DungeonAmuletEffect:
                surface.ChooseAmuletEffect((AkalabethAmuletEffect)(index + 1));
                FinishAttack(surface);
                break;
            case AkalabethSurfaceStep.DungeonAttackPause:
            case AkalabethSurfaceStep.DungeonPause:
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
                PurchaseHistoryStart = 0;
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
