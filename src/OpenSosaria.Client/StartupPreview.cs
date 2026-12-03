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
    private const int InputLength = 239;

    private readonly IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> text;
    private readonly AkalabethStartupSession session;
    private string luckyField = "";
    private string difficultyField = "";
    private string dismissedCastleName = "";

    internal StartupPreview(AkalabethStartup startup, Apple2TitlePack pack)
    {
        session = startup.StartSession();
        Title = new(pack);
        DungeonArt = pack.Dungeon;
        text = startup.StartupText;
        foreach (var entry in WelcomeLines.Select(line => line.Entry).Append(ContinueEntry).Append(LoadingEntry))
        {
            if (!text.ContainsKey(entry))
                throw new InvalidDataException($"The imported startup table is missing '{entry}'.");
        }
    }

    internal TitlePlayback Title { get; }
    internal Apple2DungeonArt? DungeonArt { get; }
    internal bool InDungeonView => Surface?.Step is AkalabethSurfaceStep.DungeonCommand
        or AkalabethSurfaceStep.DungeonPause or AkalabethSurfaceStep.DungeonStalled
        or AkalabethSurfaceStep.DungeonWeapon or AkalabethSurfaceStep.DungeonAxeMode
        or AkalabethSurfaceStep.DungeonAmuletEffect or AkalabethSurfaceStep.DungeonAttackPause;
    internal AkalabethCharacterCreation Creation => session.Creation;
    internal IReadOnlyList<IReadOnlyList<ModuleTextToken>> AttributeLabels => session.Startup.AttributeLabels;
    internal AkalabethOpeningShop? Shop { get; private set; }
    internal AkalabethSurface? Surface { get; private set; }
    internal (AkalabethSurfaceAction Action, AkalabethSurfaceOutcome Outcome)? SurfaceCommand { get; private set; }
    internal (AkalabethDungeonAction Action, AkalabethDungeonOutcome Outcome)? DungeonCommand { get; private set; }
    internal DungeonView.Scene? DungeonScene { get; private set; }
    internal AkalabethWeaponResult? WeaponResult { get; private set; }
    internal ShopPurchaseResult? PurchaseResult { get; private set; }
    internal int Revision { get; private set; }
    internal bool ChoosingCharacter =>
        Creation.Step is AkalabethCreationStep.ReviewRoll or AkalabethCreationStep.SelectClass;
    internal bool InShop => Shop is { IsOpen: true } || Surface?.Step == AkalabethSurfaceStep.TownShop;
    internal int CombatChoiceCount => Surface?.Step switch
    {
        AkalabethSurfaceStep.DungeonWeapon => (int)AkalabethWeapon.Amulet + 1,
        AkalabethSurfaceStep.DungeonAxeMode => 2,
        AkalabethSurfaceStep.DungeonAmuletEffect => (int)AkalabethAmuletEffect.Transformation,
        _ => 0
    };
    internal int ChoiceCount => Creation.Step switch
    {
        AkalabethCreationStep.ReviewRoll or AkalabethCreationStep.SelectClass => 2,
        _ when Shop is { IsOpen: true } => Shop.Offers.Count + 1,
        _ when Surface is { Step: AkalabethSurfaceStep.TownShop } surface => surface.Offers.Count + 1,
        _ when AnsweringCastleOffer => 2,
        _ when AcknowledgingCastle => 1,
        _ when Surface?.Step is AkalabethSurfaceStep.Statistics or AkalabethSurfaceStep.DungeonPause
            or AkalabethSurfaceStep.DungeonAttackPause or AkalabethSurfaceStep.Starved or AkalabethSurfaceStep.Dead
            or AkalabethSurfaceStep.RestartRequired => 1,
        _ => CombatChoiceCount
    };
    internal bool EditingCastleName => Surface?.Step == AkalabethSurfaceStep.CastleName;
    internal bool AnsweringCastleOffer => Surface?.Step == AkalabethSurfaceStep.CastleOffer;
    internal bool AcknowledgingCastle => Surface?.Step is AkalabethSurfaceStep.CastleDismissal
        or AkalabethSurfaceStep.CastleFirstQuest or AkalabethSurfaceStep.CastleReminder
        or AkalabethSurfaceStep.CastleNextQuest or AkalabethSurfaceStep.CastleKnighthood;
    internal bool InCastle => EditingCastleName || AnsweringCastleOffer || AcknowledgingCastle;
    internal string CastleDisplayName => Surface?.Step == AkalabethSurfaceStep.CastleDismissal
        ? dismissedCastleName : Surface!.PlayerName;
    internal bool Editing => EditingCastleName || (Title.Stage == TitleStage.Startup &&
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
        PurchaseResult = ShopPurchaseResult.UnknownItem;
        Revision++;
    }

    internal void Accept()
    {
        if (Title.Continue() || !Editing)
            return;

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
                    shop.Leave();
                    PurchaseResult = null;
                    Surface = session.StartSurface();
                    break;
                }
                PurchaseResult = shop.Buy(shop.Offers[index].ItemKey);
                break;
            case AkalabethCreationStep.Complete when Surface is { } surface:
                ChooseSurface(surface, index);
                DungeonScene = DungeonView.AfterInput(Surface, DungeonScene);
                break;
        }
    }

    internal void TakeSurfaceCommand(AkalabethSurfaceAction action)
    {
        if (Surface is not { Step: AkalabethSurfaceStep.Command } surface)
            return;

        SurfaceCommand = (action, surface.TakeCommand(action));
        DungeonCommand = null;
        DungeonScene = DungeonView.AfterInput(surface, DungeonScene);
        Revision++;
    }

    internal void TakeDungeonCommand(AkalabethDungeonAction action)
    {
        if (Surface is not { Step: AkalabethSurfaceStep.DungeonCommand } surface)
            return;

        SurfaceCommand = null;
        WeaponResult = null;
        DungeonCommand = (action, surface.TakeDungeonCommand(action));
        DungeonScene = DungeonView.AfterInput(surface, DungeonScene);
        Revision++;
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
                PurchaseResult = surface.Buy(surface.Offers[index].ItemKey);
                break;
            case AkalabethSurfaceStep.TownShop:
            case AkalabethSurfaceStep.Statistics:
            case AkalabethSurfaceStep.CastleDismissal:
            case AkalabethSurfaceStep.CastleFirstQuest:
            case AkalabethSurfaceStep.CastleReminder:
            case AkalabethSurfaceStep.CastleNextQuest:
            case AkalabethSurfaceStep.CastleKnighthood:
                dismissedCastleName = "";
                PurchaseResult = null;
                SurfaceCommand = null;
                DungeonCommand = null;
                surface.CompleteInteraction();
                break;
            case AkalabethSurfaceStep.DungeonWeapon:
                WeaponResult = surface.ChooseWeapon((AkalabethWeapon)index);
                break;
            case AkalabethSurfaceStep.DungeonAxeMode:
                surface.ChooseAxeMode(throwAxe: index == 1);
                break;
            case AkalabethSurfaceStep.DungeonAmuletEffect:
                surface.ChooseAmuletEffect((AkalabethAmuletEffect)(index + 1));
                break;
            case AkalabethSurfaceStep.DungeonAttackPause:
            case AkalabethSurfaceStep.DungeonPause:
                surface.CompleteInteraction();
                break;
            case AkalabethSurfaceStep.Starved:
            case AkalabethSurfaceStep.Dead:
            case AkalabethSurfaceStep.RestartRequired:
                session.Restart();
                Shop = null;
                Surface = null;
                SurfaceCommand = null;
                DungeonCommand = null;
                WeaponResult = null;
                PurchaseResult = null;
                Field = luckyField = difficultyField = "";
                break;
        }
    }
}
