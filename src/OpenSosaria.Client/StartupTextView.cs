using System.Globalization;
using System.Resources;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

internal sealed class StartupTextView : IDisposable
{
    internal const int CellHeight = 16;
    internal const int ScreenHeight = Apple2HighResolution.Height * 2;
    internal const int Height = ScreenHeight + 48;
    internal const int CharacterHeight = ScreenHeight + 72;
    internal static int OptionsHeight => OptionBounds(StartupPreview.OptionsMenuChoices).Bottom;
    internal const int ShopHeight = 608;
    internal const int StatisticsHeight = 528;
    internal const int SurfaceHeight = ScreenHeight + 72;
    internal const int DungeonHeight = 624;
    private const int Width = Apple2HighResolution.Width;
    private const int CellWidth = Apple2TextRom.GlyphWidth * 2;
    private const int Columns = Width / CellWidth;
    private const int KeyPitch = 32;
    private const int Margin = 24;
    private const int MapLeft = 130;
    internal const int TileSize = 100;

    private static readonly AkalabethSurfaceAction[] SurfaceButtons =
    [
        AkalabethSurfaceAction.Enter, AkalabethSurfaceAction.Pass,
        AkalabethSurfaceAction.Statistics, AkalabethSurfaceAction.TogglePause
    ];

    private static readonly AkalabethDungeonAction[] DungeonButtons =
    [
        AkalabethDungeonAction.Forward, AkalabethDungeonAction.TurnAround,
        AkalabethDungeonAction.TurnLeft, AkalabethDungeonAction.TurnRight,
        AkalabethDungeonAction.Climb, AkalabethDungeonAction.Pass,
        AkalabethDungeonAction.Statistics, AkalabethDungeonAction.TogglePause,
        AkalabethDungeonAction.Attack
    ];

    private static readonly ResourceManager DungeonStrings = new("OpenSosaria.Client.DungeonPreviewText",
        typeof(StartupTextView).Assembly);
    private static readonly ResourceManager CastleStrings = new("OpenSosaria.Client.CastlePreviewText",
        typeof(StartupTextView).Assembly);
    private static readonly ResourceManager SurfaceStrings = new("OpenSosaria.Client.SurfacePreviewText",
        typeof(StartupTextView).Assembly);
    private static readonly ResourceManager CharacterStrings = new("OpenSosaria.Client.CharacterPreviewText",
        typeof(StartupTextView).Assembly);
    private static readonly ResourceManager ShopStrings = new("OpenSosaria.Client.ShopPreviewText",
        typeof(StartupTextView).Assembly);
    private static readonly SKColor SurfacePanel = new(24, 34, 43);
    private static readonly SKColor SurfaceMuted = new(186, 204, 215);
    private const int DungeonImageTop = 72;
    private const int DungeonImageHeight = Apple2DungeonArt.Rows * 2;
    private const int DungeonControlsTop = DungeonImageTop + ScreenHeight + 8;
    private const int DungeonHelpTop = 572;
    private const int RestartFooterHeight = 68;
    private const int MaximumHeight = 704;
    private static readonly SKRect DungeonBounds = new(0, DungeonImageTop, Width, DungeonImageTop + DungeonImageHeight);

    private static readonly string[] NumberKeys =
        ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0", ".", "-", "+", "E", "Del", "Enter"];

    internal const int NameKeyColumns = 11;
    private static readonly string[] NameKeys =
    [
        "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K",
        "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V",
        "W", "X", "Y", "Z", "0", "1", "2", "3", "4", "5", "6",
        "7", "8", "9", "-", "'", ".", ",", "/", "Space", "Del", "Enter"
    ];

    private readonly SKBitmap bitmap = new(new SKImageInfo(Width, MaximumHeight, SKColorType.Rgba8888, SKAlphaType.Opaque));
    private readonly SKBitmap mixedImage = new(new SKImageInfo(Width, Apple2OverworldArt.Rows,
        SKColorType.Rgba8888, SKAlphaType.Opaque));
    private DungeonView.Scene? drawnDungeonScene;
    private readonly SKTypeface typeface = SKTypeface.FromFamilyName("monospace");
    private readonly SKPaint paint = new() { IsAntialias = true };
    private readonly SKPaint stroke = new() { IsAntialias = true, StrokeWidth = 2, StrokeCap = SKStrokeCap.Round };
    private readonly SKFont font;
    private readonly SKFont headingFont;
    private readonly Texture2D texture;
    private readonly SKCanvas canvas;
    private readonly Apple2TextRom? characterRom;

    internal StartupTextView(GraphicsDevice graphics, Apple2TextRom? characterRom)
    {
        this.characterRom = characterRom;
        font = new(typeface, 14);
        headingFont = new(typeface, 22);
        texture = new(graphics, Width, MaximumHeight);
        canvas = new(bitmap);
    }

    internal static ReadOnlySpan<string> KeysFor(bool name) => name ? NameKeys : NumberKeys;

    internal static Rectangle KeyBounds(int index, bool name, int nameTop = 236)
    {
        if (name)
            return new(6 + index % NameKeyColumns * 50, nameTop + index / NameKeyColumns * 36, 48, 33);

        var x = 8 + index * KeyPitch;
        return NumberKeys[index] switch
        {
            "Del" => new(x, ScreenHeight + 8, 37, 32),
            "Enter" => new(x + 9, ScreenHeight + 8, 55, 32),
            _ => new(x, ScreenHeight + 8, KeyPitch - 3, 32)
        };
    }

    private static int CastleTextHeight(StartupPreview preview)
    {
        if (!preview.HasRetailCastle)
            return 329;
        var name = preview.EditingCastleName ? preview.Field : preview.CastleDisplayName;
        return new StringInfo(name).LengthInTextElements > 15 ? ScreenHeight + 6 * CellHeight : ScreenHeight;
    }

    internal static int NameKeyboardTop(StartupPreview preview) =>
        preview.HasRetailCastle && preview.InCastle ? CastleTextHeight(preview) + 8 : 236;

    internal static int RetailCastleHeight(StartupPreview preview) =>
        CastleTextHeight(preview) + (preview.EditingCastleName ? 184 : 76);

    internal static Rectangle CastleChoiceBounds(int index, StartupPreview preview)
    {
        const int gap = 8;
        const int panelWidth = Width - Margin * 2;
        var width = preview.AnsweringCastleOffer ? (panelWidth - gap) / 2 : panelWidth;
        return new(Margin + index * (width + gap), CastleTextHeight(preview) + 8, width, 39);
    }

    internal static Rectangle StatisticsReturnBounds => new(Margin, 466, Width - 2 * Margin, 34);

    internal static Rectangle ShopChoiceBounds(int index)
    {
        const int pitch = (Width - 2 * Margin) / 2;
        return new(Margin + index % 2 * pitch, ScreenHeight + 8 + index / 2 * 38, pitch - 4, 35);
    }

    internal static Rectangle ShopHistoryButtonBounds(bool older) =>
        new(older ? Margin : Width / 2 + 4, 549, (Width - Margin * 2 - 8) / 2, 29);

    internal static Rectangle CharacterChoiceBounds(int index)
    {
        const int gap = 8;
        var width = (Width - 2 * Margin - gap) / 2;
        return new(Margin + index * (width + gap), ScreenHeight + 8, width, 34);
    }

    internal static Rectangle WelcomeOptionsBounds => new(296, ScreenHeight + 6, 248, 34);

    internal static Rectangle OptionBounds(int index) => new(Margin, 72 + index * 52, Width - 2 * Margin, 46);

    internal static Rectangle TileBounds(int column, int row) =>
        new(MapLeft + column * TileSize, row * TileSize, TileSize, TileSize);

    private static Rectangle SurfaceButtonBounds(int index)
    {
        const int pitch = (Width - Margin * 2) / 4;
        return new(Margin + index * pitch, ScreenHeight + 4, pitch - 4, 28);
    }

    private static Rectangle DungeonButtonBounds(int index)
    {
        const int pitch = (Width - Margin * 2) / 3;
        return new(Margin + index % 3 * pitch, DungeonControlsTop + index / 3 * 28, pitch - 4, 26);
    }

    internal static Rectangle DungeonChoiceBounds(int index)
    {
        const int pitch = (Width - Margin * 2) / 2;
        return new(Margin + index % 2 * pitch, DungeonControlsTop + index / 2 * 35, pitch - 4, 33);
    }

    internal static Rectangle RestartBounds(StartupPreview preview)
    {
        var top = preview.InDungeonView ? DungeonControlsTop : ScreenHeight;
        return new(Margin, top + 4, Width - Margin * 2, 34);
    }

    internal static int RestartHeight(StartupPreview preview) => RestartBounds(preview).Top + RestartFooterHeight;

    internal static AkalabethSurfaceAction? SurfaceActionAt(Point point)
    {
        for (var i = 0; i < SurfaceButtons.Length; i++)
        {
            if (SurfaceButtonBounds(i).Contains(point))
                return SurfaceButtons[i];
        }

        if (TileBounds(1, 0).Contains(point)) return AkalabethSurfaceAction.North;
        if (TileBounds(1, 2).Contains(point)) return AkalabethSurfaceAction.South;
        if (TileBounds(0, 1).Contains(point)) return AkalabethSurfaceAction.West;
        if (TileBounds(2, 1).Contains(point)) return AkalabethSurfaceAction.East;
        if (TileBounds(1, 1).Contains(point)) return AkalabethSurfaceAction.Enter;
        return null;
    }

    internal static AkalabethDungeonAction? DungeonActionAt(Point point)
    {
        for (var i = 0; i < DungeonButtons.Length; i++)
        {
            if (DungeonButtonBounds(i).Contains(point))
                return DungeonButtons[i];
        }
        return null;
    }

    internal void Update(StartupPreview preview, bool cursor, int padKey, int choiceIndex, StartupControls controls)
    {
        canvas.Clear(SKColors.Black);
        var padConfirm = controls.PadLabel(StartupAction.Confirm);

        if (preview.ShowingOptions)
            DrawOptions(preview.Creation.Options, preview.AutomapIsOn, choiceIndex, padConfirm);
        else if (preview.InCastle)
            {
            if (preview.HasRetailCastle)
                DrawRetailCastle(preview, cursor, padKey, choiceIndex, controls, padConfirm);
            else
                DrawCastle(preview, cursor, padKey, choiceIndex, controls, padConfirm);
        }
        else if (preview.Restarting)
            DrawRestart(preview, padConfirm);
        else if (preview.InShop)
            DrawShopScreen(preview, choiceIndex, controls, padConfirm, cursor);
        else if (preview.Surface is { } surface)
            DrawSurface(preview, surface, choiceIndex, cursor, controls, padConfirm);
        else if (preview.Title.Stage == TitleStage.Startup)
        {
            if (preview.ChoosingCharacter && preview.Creation.Roll is { } roll)
                DrawCharacter(preview, roll, choiceIndex, padConfirm, cursor);
            else
                DrawStartup(preview, cursor, padKey);
        }
        else
            DrawWelcome(preview, cursor, controls, padConfirm);

        canvas.Flush();
        texture.SetData(bitmap.GetPixelSpan().ToArray());
    }

    internal void Draw(SpriteBatch sprites) => sprites.Draw(texture, Vector2.Zero, Color.White);

    private void DrawWelcome(StartupPreview preview, bool cursor, StartupControls controls, string padConfirm)
    {
        foreach (var (row, column, entry, inverse) in StartupPreview.WelcomeLines)
            Write(row, column, preview.Text(entry), inverse);

        var stage = preview.Title.Stage;
        var prompt = stage == TitleStage.Loading ? StartupPreview.LoadingEntry : StartupPreview.ContinueEntry;
        Write(23, 8, preview.Text(prompt), cursor: stage == TitleStage.Welcome && cursor);
        if (stage == TitleStage.Welcome)
        {
            Fill(new(0, ScreenHeight, Width, Height), new(24, 28, 35));
            Label(CharacterText("WelcomeContinue", padConfirm), 161, ScreenHeight + 29, SKColors.White);
            DrawChoice(WelcomeOptionsBounds, CharacterText("WelcomeOptions", controls.KeyboardLabel(StartupAction.Options),
                controls.PadLabel(StartupAction.Options)), selected: false);
        }
    }

    private void DrawOptions(AkalabethOptions options, bool automap, int selected, string padConfirm)
    {
        Label(CharacterText("OptionsTitle"), Margin, 48, SKColors.White, SKTextAlign.Left, headingFont);
        DrawOption(0, "PlaybookDifficulty", options.PlaybookDifficultyScaling, selected);
        DrawOption(1, "KillOnlyExitHp", options.KillOnlyExitHitPoints, selected);
        DrawOption(2, "RepeatableZero", options.RepeatableLuckyNumberZero, selected);
        DrawOption(StartupPreview.AutomapOption, "Automap", automap, selected);
        for (var index = 0; index < SharedOption.All.Count; index++)
            DrawOption(StartupPreview.FirstSharedOption + index, SharedOption.All[index].Name, null, SharedOption.All[index].Value, selected);
        var back = StartupPreview.OptionsMenuChoices - 1;
        DrawChoice(OptionBounds(back), CharacterText("Back"), selected == back);
        Label(CharacterText("ChoiceHelp", padConfirm), Width / 2, OptionBounds(back).Bottom + 28, SurfaceMuted);
    }

    private void DrawOption(int index, string entry, bool enabled, int selected) =>
        DrawOption(index, CharacterText(entry), CharacterText(entry + "Detail"), CharacterText(enabled ? "On" : "Off"), selected);

    private void DrawOption(int index, string label, string? detail, string value, int selected)
    {
        var bounds = OptionBounds(index);
        DrawChoice(bounds, label, selected == index, detail);
        Label(value, bounds.Right - 12, bounds.Top + (detail is null ? 24 : 16),
            SKColors.White, SKTextAlign.Right);
    }

    private void DrawStartup(StartupPreview preview, bool cursor, int padKey)
    {
        var step = preview.Creation.Step;
        var lastRow = Write(5, 1, preview.Text("lucky-number") + preview.LuckyField,
            cursor: step == AkalabethCreationStep.LuckyNumber && cursor);
        if (step == AkalabethCreationStep.Difficulty)
            Write(Math.Max(lastRow + 1, 7), 1, preview.Text("difficulty") + preview.DifficultyField, cursor: cursor);

        Fill(new(0, ScreenHeight, Width, Height), new(24, 28, 35));
        DrawKeys(name: false, padKey);
    }

    private void DrawKeys(bool name, int padKey, int nameTop = 236)
    {
        var labels = KeysFor(name);
        for (var index = 0; index < labels.Length; index++)
        {
            var key = KeyBounds(index, name, nameTop);
            var selected = index == padKey;
            Fill(new(key.Left, key.Top, key.Right, key.Bottom), selected ? new(62, 117, 162) : new(44, 50, 60));
            var label = name && labels[index] is ("Space" or "Del" or "Enter")
                ? CastleText(labels[index]) : labels[index];
            Label(label, key.Center.X, key.Center.Y + 5, SKColors.White);
        }
    }

    private void DrawCastle(StartupPreview preview, bool cursor, int padKey, int selected, StartupControls controls,
        string padConfirm)
    {
        var surface = preview.Surface!;
        var step = surface.Step;
        var firstVisit = step is AkalabethSurfaceStep.CastleName or AkalabethSurfaceStep.CastleOffer
            or AkalabethSurfaceStep.CastleDismissal or AkalabethSurfaceStep.CastleFirstQuest;
        canvas.Clear(new(17, 23, 31));
        Label(CastleText(step == AkalabethSurfaceStep.CastleKnighthood ? "Knighthood" : "Heading"),
            Margin, 42, SKColors.White, SKTextAlign.Left, headingFont);
        Fill(new(0, ScreenHeight, Width, Height), SurfacePanel);
        var row = firstVisit ? DrawCastleLines(4, CastleText("Welcome")) : 4;

        if (preview.EditingCastleName)
        {
            row = DrawCastleLines(row, CastleText("NamePrompt"));
            Fill(new(Margin, (row - 1) * CellHeight, Width - Margin, 224), SurfacePanel);
            Write(row, 3, preview.Field, cursor: cursor, marginColumns: 2);
            DrawKeys(name: true, Math.Max(padKey, 0));
            Label(CastleText("NameHelp", padConfirm, controls.PadLabel(StartupAction.Erase)), Width / 2,
                ScreenHeight + 29, SKColors.White);
            return;
        }

        var name = preview.CastleDisplayName;
        if (!string.IsNullOrWhiteSpace(name))
            row = DrawCastleLines(row, name, atWords: false) + 1;

        if (step == AkalabethSurfaceStep.CastleKnighthood)
        {
            row = DrawCastleLines(row, CastleText("Knight"));
            DrawCastleLines(row, CastleText("Ending", surface.SuggestedDifficulty!.Value));
            DrawCastleContinue(preview, selected, padConfirm);
            return;
        }

        if (preview.AnsweringCastleOffer)
        {
            DrawCastleLines(row, CastleText("Offer"));
            DrawChoice(CastleChoiceBounds(0, preview), CastleText("Accept"), selected == 0);
            DrawChoice(CastleChoiceBounds(1, preview), CastleText("Decline"), selected == 1);
            Label(CastleText("OfferHelp", controls.KeyboardLabel(StartupAction.Confirm), padConfirm), Width / 2,
                ScreenHeight + 29, SKColors.White);
            return;
        }

        DrawCastleLines(row, step switch
        {
            AkalabethSurfaceStep.CastleDismissal => CastleText("Dismissal"),
            _ => CastleQuestText(step, preview.CreatureName(surface.QuestTask))
        });
        if (step is AkalabethSurfaceStep.CastleFirstQuest or AkalabethSurfaceStep.CastleNextQuest)
        {
            Fill(new(Margin, 282, Width - Margin, 329), SurfacePanel);
            Label(CastleText("Reward"), Margin + 12, 301, SurfaceMuted, SKTextAlign.Left);
            Label(CastleText("RewardValues"), Margin + 12, 319, SKColors.White, SKTextAlign.Left);
        }

        DrawCastleContinue(preview, selected, padConfirm);
    }

    private void DrawCastleContinue(StartupPreview preview, int selected, string padConfirm)
    {
        DrawChoice(CastleChoiceBounds(0, preview), CastleText("Continue"), selected == 0);
        Label(CastleText("ContinueHelp", padConfirm), Width / 2,
            preview.HasRetailCastle ? CastleTextHeight(preview) + 66 : ScreenHeight + 29, SKColors.White);
    }

    private static string CastleQuestText(AkalabethSurfaceStep step, string? target)
    {
        var prompt = step switch
        {
            AkalabethSurfaceStep.CastleFirstQuest => "FirstQuest",
            AkalabethSurfaceStep.CastleReminder => "Reminder",
            _ => "NextQuest"
        };
        var objective = string.IsNullOrEmpty(target)
            ? CastleText("UnspecifiedQuest") : CastleText("Assignment", target);
        return CastleText(prompt) + "\n" + objective;
    }

    private int DrawCastleLines(int row, string text, bool atWords = true)
    {
        const int marginColumns = 2;
        foreach (var line in PreviewTextGrid.Wrap(text, Columns - 2 * marginColumns, atWords))
            Write(row++, marginColumns + 1, line, marginColumns: marginColumns);
        return row;
    }

    private static string CastleText(string entry, params object[] values) =>
        PreviewText(CastleStrings, entry, values);

    private void DrawRetailCastle(StartupPreview preview, bool cursor, int padKey, int selected,
        StartupControls controls, string padConfirm)
    {
        var top = CastleTextHeight(preview);
        Fill(new(0, top, Width, RetailCastleHeight(preview)), SurfacePanel);
        var surface = preview.Surface!;
        var step = surface.Step;
        var name = preview.CastleDisplayName;
        var target = preview.CreatureName(surface.QuestTask) ?? "";
        var row = 3;
        if (step is AkalabethSurfaceStep.CastleName or AkalabethSurfaceStep.CastleOffer
            or AkalabethSurfaceStep.CastleDismissal or AkalabethSurfaceStep.CastleFirstQuest)
        {
            Print("welcome", "halls", "creatures", "reward");
            row++;
            var prompt = preview.CastleText("name") + "?";
            if (preview.EditingCastleName)
            {
                Write(row, 1, prompt + preview.Field, cursor: cursor);
                DrawKeys(name: true, Math.Max(padKey, 0), NameKeyboardTop(preview));
                Label(CastleText("NameHelp", padConfirm, controls.PadLabel(StartupAction.Erase)), Width / 2,
                    top + 171, SKColors.White);
                return;
            }

            Line(prompt + name);
            if (preview.AnsweringCastleOffer)
            {
                Write(row, 1, preview.CastleText("offer"), cursor: cursor);
                DrawChoice(CastleChoiceBounds(0, preview), CastleText("Accept"), selected == 0);
                DrawChoice(CastleChoiceBounds(1, preview), CastleText("Decline"), selected == 1);
                Label(CastleText("OfferHelp", controls.KeyboardLabel(StartupAction.Confirm), padConfirm),
                    Width / 2, top + 66, SKColors.White);
                return;
            }
            Print("offer");
        }

        switch (step)
        {
            case AkalabethSurfaceStep.CastleDismissal:
                Print("dismissal");
                break;
            case AkalabethSurfaceStep.CastleFirstQuest:
                row++;
                Print("good", "knight");
                row++;
                Print("first-task", "return-after");
                Line(preview.CastleText("first-target") + target);
                Reward();
                break;
            case AkalabethSurfaceStep.CastleReminder:
                Line(name + preview.CastleText("why-return"));
                Line(preview.CastleText("must-kill") + target);
                Print("complete");
                break;
            case AkalabethSurfaceStep.CastleNextQuest:
                row++;
                Line(preview.CastleText("greeting") + name);
                row++;
                Print("accomplished", "not-enough", "become-knight");
                row++;
                Line(preview.CastleText("next-target") + target);
                Reward();
                break;
            case AkalabethSurfaceStep.CastleKnighthood:
                row++;
                Line(preview.CastleText("lord") + name + preview.CastleText("comma"));
                Print("worthy", "knighthood", "continue-play", "objective");
                row++;
                Print("next-level");
                Line(preview.CastleText("difficulty") +
                    surface.SuggestedDifficulty!.Value.ToString(CultureInfo.InvariantCulture));
                break;
        }
        Write(row + 1, 1, preview.CastleText("acknowledge"), cursor: cursor);
        DrawCastleContinue(preview, selected, padConfirm);

        void Line(string line) => row = Write(row, 1, line) + 1;

        void Print(params string[] entries)
        {
            foreach (var entry in entries)
                Line(preview.CastleText(entry));
        }

        void Reward()
        {
            row++;
            Print("go-now", "luck", "increase", "attributes");
        }
    }

    private void DrawCharacter(StartupPreview preview, AkalabethRoll roll, int selected, string padConfirm, bool cursor)
    {
        var reviewing = preview.Creation.Step == AkalabethCreationStep.ReviewRoll;
        DrawAttributes(preview, roll, 8, 17);
        Write(15, 1, preview.Text("accept-roll"));
        if (!reviewing)
            Write(16, 1, preview.Text("choose-class"));
        Write(reviewing ? 16 : 17, 20, "", cursor: cursor);
        Fill(new(0, ScreenHeight, Width, CharacterHeight), SurfacePanel);
        var first = CharacterText(reviewing ? "KeepRoll" : "Fighter");
        var second = CharacterText(reviewing ? "Reroll" : "Mage");
        DrawChoice(CharacterChoiceBounds(0), CharacterText("Shortcut", first, reviewing ? "Y" : "F"), selected == 0);
        DrawChoice(CharacterChoiceBounds(1), CharacterText("Shortcut", second, reviewing ? "N" : "M"), selected == 1);
        Label(CharacterText("ChoiceHelp", padConfirm), Width / 2, ScreenHeight + 62, SKColors.White);
    }

    private static string CharacterText(string entry, params object[] values) =>
        PreviewText(CharacterStrings, entry, values);

    private void DrawAttributes(StartupPreview preview, AkalabethRoll attributes, int row, int valueColumn)
    {
        double[] values = [attributes.HitPoints, attributes.Strength, attributes.Dexterity,
            attributes.Stamina, attributes.Wisdom, attributes.Gold];
        for (var i = 0; i < values.Length; i++)
        {
            Write(row + i, 1, StartupPreview.PlainText(preview.AttributeLabels[i]));
            Write(row + i, valueColumn, MixedModeHud.Format(values[i], "G9"));
        }
    }

    private void DrawShopScreen(StartupPreview preview, int selected, StartupControls controls, string padConfirm,
        bool cursor)
    {
        var opening = preview.Shop is { IsOpen: true };
        var offers = opening ? preview.Shop!.Offers : preview.Surface!.Offers;
        var inventory = opening ? preview.Shop!.Inventory : preview.Surface!.Inventory;
        var attributes = opening ? preview.Shop!.Attributes : preview.Surface!.Attributes;
        DrawShopPage(preview, offers, inventory, attributes);
        DrawShopTranscript(preview, cursor);

        Fill(new(0, ScreenHeight, Width, ShopHeight), SurfacePanel);
        if (preview.LeavingShop)
            return;

        for (var i = 0; i <= offers.Count; i++)
        {
            var label = i == offers.Count ? ShopPreviewText("Leave") : preview.ItemName(offers[i].ItemKey);
            DrawChoice(ShopChoiceBounds(i), CharacterText("Shortcut", label, StartupControls.ShopKeys[i]), selected == i);
        }

        if (preview.LivePurchaseHistoryIndex > 0)
        {
            DrawShopHistoryButton(older: true, preview.PurchaseHistoryIndex > 0, controls);
            DrawShopHistoryButton(older: false, preview.PurchaseHistoryIndex < preview.LivePurchaseHistoryIndex, controls);
        }
        Label(CharacterText("ChoiceHelp", padConfirm), Width / 2, 598, SKColors.White);
    }

    private void DrawShopPage(StartupPreview preview, IReadOnlyList<AkalabethShopOffer> offers,
        IReadOnlyDictionary<string, double> inventory, AkalabethRoll attributes)
    {
        Write(3, 1, preview.RawShopText("heading") ?? ShopPreviewText("Item"));
        DrawAttributes(preview, attributes, 5, 16);
        Write(11, 18, preview.ShopText("quit-label") ?? ShopPreviewText("Leave"));
        Write(17, 5, preview.ShopText("price-column") ?? SurfaceText("Price"));
        Write(17, 15, preview.ShopText("damage-column") ?? SurfaceText("Damage"));
        Write(17, 25, preview.ShopText("item-column") ?? SurfaceText("Item"));

        for (var i = 0; i < offers.Count; i++)
        {
            var offer = offers[i];
            var item = preview.ItemName(offer.ItemKey);
            var count = MixedModeHud.Format(inventory[offer.ItemKey], "G9");
            Write(i + 5, 25 - count.Length, count);
            Write(i + 5, 25, "-" + item);
            var slot = i.ToString(CultureInfo.InvariantCulture);
            Write(i + 19, 5, preview.ShopText($"price-{slot}") ?? offer.Price.ToString(CultureInfo.InvariantCulture));
            Write(i + 19, 15, preview.ShopText($"damage-{slot}") ?? "");
            Write(i + 19, 25, item);
        }
    }

    private void DrawShopTranscript(StartupPreview preview, bool cursor)
    {
        var prompt = preview.RawShopText("buy-prompt") ?? "";
        var latest = preview.PurchaseHistoryIndex == preview.LivePurchaseHistoryIndex;
        var end = latest ? preview.PurchaseHistory.Count : preview.PurchaseHistoryIndex + 1;
        var start = latest ? Math.Max(0, end - 3) : end - 1;
        var history = new Queue<string>(3);
        if (latest && start == 0)
            Append(preview.ShopText("greeting") ?? "");

        for (var i = start; i < end; i++)
        {
            var (slot, rejectedKey, result) = preview.PurchaseHistory[i];
            Append(prompt + (slot is { } number ? preview.ShopText($"chosen-{number}") : rejectedKey?.ToString()));
            switch (result)
            {
                case ShopPurchaseResult.UnknownItem:
                    Append(preview.ShopText("unknown-item") ?? "");
                    break;
                case ShopPurchaseResult.InsufficientGold:
                    Append(preview.ShopText("insufficient-gold") ?? "");
                    break;
                case ShopPurchaseResult.ClassRestricted:
                    Append(preview.ShopText($"class-restricted-{slot}-0") ?? "");
                    Append(preview.ShopText($"class-restricted-{slot}-1") ?? "");
                    break;
            }
        }

        if (preview.LeavingShop)
        {
            Append(prompt);
            Append(preview.ShopText("farewell") ?? ShopPreviewText("Farewell"));
            Append("");
        }
        else if (latest)
        {
            Append(prompt);
        }

        var row = 13;
        foreach (var line in history)
        {
            Write(row, 1, line, cursor: cursor && latest && !preview.LeavingShop && row == 12 + history.Count);
            row++;
        }

        void Append(string text)
        {
            foreach (var line in PreviewTextGrid.Wrap(text, Columns))
            {
                if (history.Count == 3)
                    history.Dequeue();
                history.Enqueue(line);
            }
        }
    }

    private void DrawShopHistoryButton(bool older, bool available, StartupControls controls)
    {
        var bounds = ShopHistoryButtonBounds(older);
        DrawChoiceBackground(bounds, selected: false);
        var keyboardAction = older ? StartupAction.ShopHistoryOlder : StartupAction.ShopHistoryNewer;
        var padAction = older ? StartupAction.ShopHistoryOlder : StartupAction.Attack;
        var label = ShopPreviewText(older ? "Older" : "Newer", controls.KeyboardLabel(keyboardAction), controls.PadLabel(padAction));
        Label(label, bounds.Center.X, bounds.Center.Y + 5, available ? SKColors.White : SurfaceMuted);
    }

    private static string ShopPreviewText(string entry, params object[] values) => PreviewText(ShopStrings, entry, values);

    private void DrawSurface(StartupPreview preview, AkalabethSurface surface, int selected, bool cursor,
        StartupControls controls, string padConfirm)
    {
        canvas.Clear(new(17, 23, 31));
        var heading = surface.Step switch
        {
            AkalabethSurfaceStep.Command => "",
            AkalabethSurfaceStep.DungeonCommand or AkalabethSurfaceStep.DungeonPause or AkalabethSurfaceStep.DungeonStalled or
            AkalabethSurfaceStep.DungeonWeapon or AkalabethSurfaceStep.DungeonAxeMode or AkalabethSurfaceStep.DungeonAmuletEffect or
            AkalabethSurfaceStep.DungeonAttackPause
                => DungeonText("Heading", preview.DungeonScene?.Depth ?? surface.Dungeon!.Depth),
            _ => ""
        };
        if (heading.Length > 0)
            Label(heading, Margin, 42, SKColors.White, SKTextAlign.Left, headingFont);

        switch (surface.Step)
        {
            case AkalabethSurfaceStep.Command:
                DrawMap(preview, surface, padConfirm);
                break;
            case AkalabethSurfaceStep.DungeonCommand:
            case AkalabethSurfaceStep.DungeonPause:
            case AkalabethSurfaceStep.DungeonStalled:
            case AkalabethSurfaceStep.DungeonWeapon:
            case AkalabethSurfaceStep.DungeonAxeMode:
            case AkalabethSurfaceStep.DungeonAmuletEffect:
            case AkalabethSurfaceStep.DungeonAttackPause:
                DrawDungeon(preview, surface, selected, controls, padConfirm, cursor);
                break;
            case AkalabethSurfaceStep.Statistics:
                DrawStatistics(preview, surface, selected, cursor, controls.KeyboardLabel(StartupAction.Confirm),
                    padConfirm);
                break;
        }
    }

    private void DrawRestart(StartupPreview preview, string padConfirm)
    {
        var surface = preview.Surface!;
        var dungeon = preview.InDungeonView;
        if (dungeon)
            DrawDungeonImage(preview);
        else if (preview.SurfaceScenePosition is { } position)
            DrawMapImage(preview, surface.World, position);

        var sceneTop = dungeon ? DungeonImageTop : 0;
        if (preview.ShowingStarvationWarning)
        {
            DrawHud(preview.Hud, surface.Status, sceneTop);
            return;
        }

        var memorialTop = sceneTop + Apple2OverworldArt.Rows * 2;
        Fill(new(0, memorialTop, Width, sceneTop + ScreenHeight), SKColors.Black);
        var cause = SurfaceText(surface.Step.ToString());
        if (surface.Step == AkalabethSurfaceStep.RestartRequired)
            Label(cause, Width / 2, memorialTop + 30, SKColors.White);
        else if (preview.HasRetailMemorial)
        {
            var name = surface.PlayerName;
            if (name.Length == 0 || new StringInfo(name).LengthInTextElements > 22)
                name = preview.MemorialText("fallback-name");
            var decoratedName = name + preview.MemorialText("name-suffix");
            Write(21, 1, preview.MemorialText("heading"), topOffset: sceneTop);
            Write(22, 20 - new StringInfo(decoratedName).LengthInTextElements / 2, decoratedName, topOffset: sceneTop);
            Write(23, 1, preview.MemorialText("resurrection"), topOffset: sceneTop);
            Write(24, 1, preview.MemorialText("escape"), topOffset: sceneTop);
        }
        else
        {
            var name = surface.PlayerName;
            if (string.IsNullOrWhiteSpace(name) || new StringInfo(name).LengthInTextElements > 22)
                name = SurfaceText("UnnamedAdventurer");
            Label(name, Width / 2, memorialTop + 26, SKColors.White, style: headingFont);
            Label(cause, Width / 2, memorialTop + 48, SurfaceMuted);
        }

        var top = dungeon ? DungeonControlsTop : ScreenHeight;
        var bounds = RestartBounds(preview);
        Fill(new(0, top, Width, RestartHeight(preview)), SurfacePanel);
        DrawChoice(bounds, SurfaceText("Restart"), selected: true);
        Label(SurfaceText("RestartHelp", padConfirm), Width / 2, bounds.Bottom + 22, SurfaceMuted);
    }

    private void DrawStatistics(StartupPreview preview, AkalabethSurface surface, int selected, bool cursor,
        string keyboardConfirm, string padConfirm)
    {
        canvas.Clear(SKColors.Black);
        DrawShopPage(preview, surface.Offers, surface.Inventory, surface.Attributes);
        Fill(new(0, ScreenHeight, Width, StatisticsHeight), SurfacePanel);
        var prompt = preview.RawShopText("statistics-prompt");
        var input = prompt is null ? SurfaceText("StatisticsReply") + " " : prompt + "?";
        var lines = PreviewTextGrid.Wrap(input + preview.Field, Columns).ToArray();
        for (var i = 0; i < lines.Length; i++)
        {
            var row = i < 3 ? 13 + i : 25 + i - 3;
            Write(row, 1, lines[i], cursor: cursor && i == lines.Length - 1);
        }
        DrawChoice(StatisticsReturnBounds, SurfaceText("Return"), selected == 0);
        Label(SurfaceText("StatisticsHelp", keyboardConfirm, padConfirm), Width / 2, 518, SKColors.White);
    }

    private void DrawDungeon(StartupPreview preview, AkalabethSurface surface, int selected, StartupControls controls,
        string padConfirm, bool cursor)
    {
        var dungeon = surface.Dungeon!;
        var scene = preview.DungeonScene;
        var (x, y) = scene?.Position ?? dungeon.Position;
        var direction = DungeonText((scene?.Facing ?? dungeon.Facing) switch
        {
            (0, -1) => "North",
            (1, 0) => "East",
            (0, 1) => "South",
            _ => "West"
        });

        Label(DungeonText("Position", x, y, direction), Width - Margin, 41, SurfaceMuted, SKTextAlign.Right);
        if (DrawDungeonImage(preview) is { } encounter)
        {
            var name = encounter.Creature is { } creature
                ? preview.CreatureName(creature) ?? DungeonText("Creature")
                : DungeonText("Chest");
            Label(DungeonText("InView", name), Margin, 64, SurfaceMuted, SKTextAlign.Left);
        }
        var prompt = preview.RetailCombatPrompt ??
            (preview.CombatChoiceCount > 0 ? DungeonText(surface.Step.ToString()) : null);
        DrawHud(preview.Hud, surface.Status, DungeonImageTop, prompt, cursor && preview.HasRetailCombat);

        Fill(new(0, DungeonHelpTop, Width, DungeonHeight), new(24, 32, 43));
        if (surface.Step == AkalabethSurfaceStep.DungeonCommand)
        {
            for (var i = 0; i < DungeonButtons.Length; i++)
            {
                var action = DungeonButtons[i];
                var label = DungeonText(action switch
                {
                    AkalabethDungeonAction.Climb => DungeonView.TerrainAtPlayer(dungeon) switch
                    {
                        DungeonView.Terrain.UpLadder => dungeon.Depth == 1 ? "ExitUp" : "Ascend",
                        DungeonView.Terrain.DownLadder or DungeonView.Terrain.Hole => "Descend",
                        _ => nameof(AkalabethDungeonAction.Climb)
                    },
                    AkalabethDungeonAction.TogglePause when surface.PauseEnabled => "PauseOn",
                    _ => action.ToString()
                });
                var bounds = DungeonButtonBounds(i);
                Fill(new(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom), new(30, 40, 52));
                Label(label, bounds.Center.X, bounds.Center.Y + 5, SKColors.White);
            }
            Label(DungeonText("MovementHelp", controls.PadLabel(StartupAction.Attack)), Width / 2,
                DungeonHelpTop + 18, SKColors.White);
            Label(DungeonText("ActionHelp", padConfirm), Width / 2, DungeonHelpTop + 36, SKColors.White);
        }
        else if (preview.CombatChoiceCount > 0)
        {
            DrawCombatChoices(preview, surface, selected, controls.KeyboardLabel(StartupAction.Confirm), padConfirm);
        }
        else if (surface.Step is AkalabethSurfaceStep.DungeonPause or AkalabethSurfaceStep.DungeonAttackPause)
        {
            DrawChoice(DungeonChoiceBounds(0), DungeonText(surface.Step == AkalabethSurfaceStep.DungeonAttackPause
                ? "ContinueAfterAttack" : "ContinueAfterCreature"), selected == 0);
            Label(DungeonText("AcknowledgeHelp", controls.KeyboardLabel(StartupAction.Confirm), padConfirm), Width / 2,
                DungeonHelpTop + 29, SKColors.White);
        }

    }

    private DungeonView.Encounter? DrawDungeonImage(StartupPreview preview)
    {
        var scene = preview.DungeonScene;
        if (preview.DungeonArt is null)
            return DungeonView.DrawLegacy(canvas, DungeonBounds, scene, paint, stroke);
        if (scene is null)
        {
            Fill(DungeonBounds, SKColors.Black);
            return null;
        }
        if (drawnDungeonScene != scene)
        {
            UpdateMixedImage(preview.DungeonRows);
            drawnDungeonScene = scene;
        }
        canvas.DrawBitmap(mixedImage, DungeonBounds);
        return null;
    }

    private void UpdateMixedImage(ReadOnlySpan<byte> rows)
    {
        using var pixels = mixedImage.PeekPixels();
        Apple2HighResolution.Decode(rows, pixels.GetPixelSpan<Color>());
        mixedImage.NotifyPixelsChanged();
    }

    private void DrawCombatChoices(StartupPreview preview, AkalabethSurface surface, int selected,
        string keyboardConfirm, string padConfirm)
    {
        for (var index = 0; index < preview.CombatChoiceCount; index++)
        {
            var bounds = DungeonChoiceBounds(index);
            switch (surface.Step)
            {
                case AkalabethSurfaceStep.DungeonWeapon when index > 0:
                    var item = surface.Offers[index].ItemKey;
                    DrawChoice(bounds, DungeonText("Shortcut", StartupControls.WeaponKeys[index], preview.ItemName(item)),
                        index == selected, DungeonText("Owned", surface.Inventory[item]));
                    break;
                case AkalabethSurfaceStep.DungeonWeapon:
                    DrawChoice(bounds, DungeonText("Shortcut", StartupControls.WeaponKeys[index], DungeonText("Hands")),
                        index == selected);
                    break;
                case AkalabethSurfaceStep.DungeonAxeMode:
                    var mode = DungeonText(index == 0 ? "SwingAxe" : "ThrowAxe");
                    DrawChoice(bounds, DungeonText("Shortcut", StartupControls.AxeModeKeys[index], mode), index == selected);
                    break;
                case AkalabethSurfaceStep.DungeonAmuletEffect:
                    var effect = (AkalabethAmuletEffect)(index + 1);
                    DrawChoice(bounds, DungeonText("Shortcut", index + 1, DungeonText(effect.ToString())), index == selected);
                    break;
            }
        }
        Label(DungeonText("CombatChoiceHelp", keyboardConfirm, padConfirm), Width / 2, DungeonHelpTop + 29,
            SKColors.White);
    }

    private static string DungeonText(string entry, params object[] values) =>
        PreviewText(DungeonStrings, entry, values);

    private static string PreviewText(ResourceManager strings, string entry, object[] values)
    {
        var text = strings.GetString(entry) ?? throw new InvalidOperationException($"Missing preview text '{entry}'.");
        return values.Length == 0 ? text : string.Format(CultureInfo.CurrentCulture, text, values);
    }

    private void DrawMap(StartupPreview preview, AkalabethSurface surface, string padConfirm)
    {
        canvas.Clear(SKColors.Black);
        DrawMapImage(preview, surface.World, surface.Position);
        DrawHud(preview.Hud, surface.Status, 0);

        Fill(new(0, ScreenHeight, Width, SurfaceHeight), new(24, 32, 43));
        for (var i = 0; i < SurfaceButtons.Length; i++)
        {
            var bounds = SurfaceButtonBounds(i);
            Fill(new(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom), new(30, 40, 52));
            var action = SurfaceButtons[i];
            var label = action == AkalabethSurfaceAction.TogglePause && surface.PauseEnabled
                ? "PauseOn" : action.ToString();
            Label(SurfaceText(label), bounds.Center.X, bounds.Center.Y + 5, SKColors.White);
        }

        Label(SurfaceText("MovementHelp"), Width / 2, ScreenHeight + 48, SurfaceMuted);
        Label(SurfaceText("EnterHelp", padConfirm), Width / 2, ScreenHeight + 64, SurfaceMuted);
    }

    private void DrawMapImage(StartupPreview preview, AkalabethOverworld world, (int X, int Y) position)
    {
        var (x, y) = position;
        Span<AkalabethOverworldTile> tiles = stackalloc AkalabethOverworldTile[9];
        for (var tile = 0; tile < tiles.Length; tile++)
            tiles[tile] = world[x + tile % 3 - 1, y + tile / 3 - 1];

        if (preview.OverworldArt is { } art)
        {
            Span<byte> rows = stackalloc byte[Apple2OverworldArt.LayerBytes];
            OverworldView.Compose(art, tiles, rows);
            UpdateMixedImage(rows);
            drawnDungeonScene = null;
            canvas.DrawBitmap(mixedImage, new SKRect(0, 0, Width, Apple2OverworldArt.Rows * 2));
        }
        else
        {
            for (var tile = 0; tile < tiles.Length; tile++)
                DrawMapTile(tiles[tile], TileBounds(tile % 3, tile / 3), tile == 4);
        }
    }

    private void DrawMapTile(AkalabethOverworldTile tile, Rectangle bounds, bool current)
    {
        var background = tile switch
        {
            AkalabethOverworldTile.OpenGround => new SKColor(32, 54, 49),
            AkalabethOverworldTile.Mountain => new(59, 52, 49),
            AkalabethOverworldTile.Dungeon => new(46, 43, 63),
            _ => new(35, 54, 66)
        };
        var rect = new SKRect(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
        Fill(rect, current ? new(224, 193, 119) : background);
        if (current)
        {
            rect.Inflate(-2, -2);
            Fill(rect, background);
            paint.Color = new(224, 193, 119);
            canvas.DrawCircle(bounds.Right - 10, bounds.Top + 10, 3, paint);
        }

        var (symbol, color) = tile switch
        {
            AkalabethOverworldTile.OpenGround => ("~", new SKColor(148, 190, 167)),
            AkalabethOverworldTile.Mountain => ("▲", new(219, 177, 147)),
            AkalabethOverworldTile.Square => ("●", new(163, 206, 217)),
            AkalabethOverworldTile.Town => ("⌂", new(163, 206, 217)),
            AkalabethOverworldTile.Dungeon => ("▼", new(196, 177, 222)),
            AkalabethOverworldTile.Castle => ("⚑", new(163, 206, 217)),
            _ => ("?", SKColors.White)
        };
        Label(symbol, bounds.Center.X, bounds.Top + 37, color, style: headingFont);
        Label(SurfaceText(tile.ToString()), bounds.Center.X, bounds.Bottom - 14, SKColors.White);
    }

    private void DrawHud(MixedModeHud hud, AkalabethSurfaceStatus? status, int top, string? prompt = null, bool cursor = false)
    {
        Fill(new(0, top + Apple2OverworldArt.Rows * 2, Width, top + ScreenHeight), SKColors.Black);
        const int firstRow = Apple2OverworldArt.Rows * 2 / CellHeight + 1;
        var row = firstRow;
        foreach (var (text, inverse) in prompt is null ? hud.Lines : hud.WithPrompt(prompt))
        {
            Write(row, 1, text, inverse, cursor: cursor && row == firstRow + MixedModeHud.Rows - 1 &&
                new StringInfo(text).LengthInTextElements < MixedModeHud.CommandColumns, topOffset: top);
            row++;
        }
        if (status is not { } snapshot)
            return;
        var (food, hp, gold) = hud.Status(snapshot);
        DrawStatusValue(firstRow + 1, food, top);
        DrawStatusValue(firstRow + 2, hp, top);
        DrawStatusValue(firstRow + 3, gold, top);
    }

    private void DrawStatusValue(int row, string text, int topOffset)
    {
        const int start = MixedModeHud.CommandColumns + 1;
        if (text.Length <= Columns - MixedModeHud.CommandColumns)
            Write(row, start, text, topOffset: topOffset);
        else
            Label(text, (start - 1) * CellWidth, (row - 1) * CellHeight + topOffset + 13,
                SKColors.White, SKTextAlign.Left);
    }

    private static string SurfaceText(string entry, params object[] values) => PreviewText(SurfaceStrings, entry, values);

    private void DrawChoice(Rectangle bounds, string label, bool selected, string? detail = null)
    {
        DrawChoiceBackground(bounds, selected);
        Label(label, bounds.Left + 12, detail is null ? bounds.Top + 24 : bounds.Top + 16,
            SKColors.White, SKTextAlign.Left);
        if (detail is not null)
            Label(detail, bounds.Left + 12, bounds.Top + 29, new(195, 214, 228), SKTextAlign.Left);
    }

    private void DrawChoiceBackground(Rectangle bounds, bool selected) =>
        Fill(new(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom),
            selected ? new(49, 93, 127) : new(30, 40, 52));

    private int Write(int row, int column, string text, bool inverse = false, bool cursor = false,
        int marginColumns = 0, int topOffset = 0)
    {
        var glyphs = System.Globalization.StringInfo.GetTextElementEnumerator(text);
        while (glyphs.MoveNext())
        {
            var x = (column - 1) * CellWidth;
            var y = (row - 1) * CellHeight + topOffset;
            DrawCell(glyphs.GetTextElement(), x, y, inverse);
            if (++column > Columns - marginColumns)
            {
                column = 1 + marginColumns;
                row++;
            }
        }

        if (cursor)
        {
            var x = (column - 1) * CellWidth;
            var y = (row - 1) * CellHeight + topOffset;
            Fill(new(x, y, x + CellWidth, y + CellHeight), SKColors.White);
        }
        return row;
    }

    private void DrawCell(string cell, int x, int y, bool inverse)
    {
        if (inverse)
            Fill(new(x, y, x + CellWidth, y + CellHeight), SKColors.White);
        var ink = inverse ? SKColors.Black : SKColors.White;
        if (characterRom is not { } rom || !Apple2TextRom.Supports(cell))
        {
            Label(cell, x + CellWidth / 2, y + 13, ink);
            return;
        }

        for (var row = 0; row < Apple2TextRom.GlyphHeight; row++)
        {
            var bits = rom.Scanline(cell[0], row);
            for (var column = 0; column < Apple2TextRom.GlyphWidth; column++)
            {
                if ((bits & (0x40 >> column)) == 0)
                    continue;
                var left = x + column * 2;
                var top = y + row * 2;
                Fill(new(left, top, left + 2, top + 2), ink);
            }
        }
    }

    private void Label(string text, int x, int baseline, SKColor color, SKTextAlign align = SKTextAlign.Center,
        SKFont? style = null)
    {
        paint.Color = color;
        canvas.DrawText(text, x, baseline, align, style ?? font, paint);
    }

    private void Fill(SKRect area, SKColor color)
    {
        paint.Color = color;
        canvas.DrawRect(area, paint);
    }

    public void Dispose()
    {
        texture.Dispose();
        canvas.Dispose();
        bitmap.Dispose();
        mixedImage.Dispose();
        paint.Dispose();
        stroke.Dispose();
        headingFont.Dispose();
        font.Dispose();
        typeface.Dispose();
    }
}
