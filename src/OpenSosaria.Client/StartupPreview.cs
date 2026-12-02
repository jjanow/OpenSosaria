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

    internal StartupPreview(AkalabethStartup startup, Apple2TitlePack pack)
    {
        session = startup.StartSession();
        Title = new(pack);
        text = startup.StartupText;
        foreach (var entry in WelcomeLines.Select(line => line.Entry).Append(ContinueEntry).Append(LoadingEntry))
        {
            if (!text.ContainsKey(entry))
                throw new InvalidDataException($"The imported startup table is missing '{entry}'.");
        }
    }

    internal TitlePlayback Title { get; }
    internal AkalabethCharacterCreation Creation => session.Creation;
    internal IReadOnlyList<IReadOnlyList<ModuleTextToken>> AttributeLabels => session.Startup.AttributeLabels;
    internal AkalabethOpeningShop? Shop { get; private set; }
    internal ShopPurchaseResult? PurchaseResult { get; private set; }
    internal int PurchaseAttempts { get; private set; }
    internal int ChoiceCount => Creation.Step switch
    {
        AkalabethCreationStep.ReviewRoll or AkalabethCreationStep.SelectClass => 2,
        _ when Shop is { IsOpen: true } => Shop.Offers.Count + 1,
        _ => 0
    };
    internal bool Editing => Title.Stage == TitleStage.Startup &&
        Creation.Step is AkalabethCreationStep.LuckyNumber or AkalabethCreationStep.Difficulty;
    internal string Field { get; private set; } = "";
    internal string LuckyField => Creation.Step == AkalabethCreationStep.LuckyNumber ? Field : luckyField;
    internal string DifficultyField => Creation.Step == AkalabethCreationStep.Difficulty ? Field : difficultyField;

    internal string Text(string entry) => PlainText(text[entry]);
    internal string ItemName(string key) => PlainText(session.Startup.ItemNames[key]).Trim();
    internal static string PlainText(IReadOnlyList<ModuleTextToken> tokens) =>
        string.Concat(tokens.OfType<ModuleTextToken.Text>().Select(token => token.Value));

    internal void Type(char character)
    {
        if (char.IsControl(character))
            return;
        if (Title.Continue())
            return;
        if (Editing && Field.Length < InputLength)
            Field += character;
    }

    internal void Erase()
    {
        if (Editing && Field.Length > 0)
            Field = Field[..^1];
    }

    internal void Accept()
    {
        if (Title.Continue() || !Editing)
            return;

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
                    break;
                }
                PurchaseResult = shop.Buy(shop.Offers[index].ItemKey);
                PurchaseAttempts++;
                break;
        }
    }
}
