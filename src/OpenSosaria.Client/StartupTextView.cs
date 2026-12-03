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
    internal const int ShopHeight = 456;
    internal const int StatisticsHeight = 548;
    internal const int SurfaceHeight = ScreenHeight + 72;
    internal const int DungeonHeight = 624;
    private const int Width = Apple2HighResolution.Width;
    private const int CellWidth = 14;
    private const int Columns = Width / CellWidth;
    private const int KeyPitch = 32;
    private const int Margin = 24;
    private const int ChoiceLeft = 222;
    private const int MapLeft = 130;
    private const int TileSize = 100;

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
    private const int StatisticsReplyTop = 363;
    private const int RestartFooterHeight = 68;
    private const int MaximumHeight = DungeonHeight;
    private static readonly SKRect DungeonBounds = new(0, DungeonImageTop, Width, DungeonImageTop + DungeonImageHeight);
    private static readonly Rectangle CharacterAttributesBounds = new(110, 50, 340, 188);
    private static readonly Rectangle SideAttributesBounds = new(Margin, 63, ChoiceLeft - 16 - Margin, 188);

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

    internal StartupTextView(GraphicsDevice graphics)
    {
        font = new(typeface, 14);
        headingFont = new(typeface, 22);
        texture = new(graphics, Width, MaximumHeight);
        canvas = new(bitmap);
    }

    internal static ReadOnlySpan<string> KeysFor(bool name) => name ? NameKeys : NumberKeys;

    internal static Rectangle KeyBounds(int index, bool name)
    {
        if (name)
            return new(6 + index % NameKeyColumns * 50, 236 + index / NameKeyColumns * 36, 48, 33);

        var x = 8 + index * KeyPitch;
        return NumberKeys[index] switch
        {
            "Del" => new(x, ScreenHeight + 8, 37, 32),
            "Enter" => new(x + 9, ScreenHeight + 8, 55, 32),
            _ => new(x, ScreenHeight + 8, KeyPitch - 3, 32)
        };
    }

    internal static Rectangle CastleChoiceBounds(int index, bool offer)
    {
        const int gap = 8;
        const int panelWidth = Width - Margin * 2;
        var width = offer ? (panelWidth - gap) / 2 : panelWidth;
        return new(Margin + index * (width + gap), 337, width, 39);
    }

    internal static Rectangle StatisticsReturnBounds => new(ChoiceLeft, 483, Width - ChoiceLeft - Margin, 36);

    internal static Rectangle ShopChoiceBounds(int index) =>
        new(ChoiceLeft, 72 + index * 35, Width - ChoiceLeft - Margin, 32);

    internal static Rectangle ShopHistoryButtonBounds(bool older) =>
        new(older ? Margin : Width / 2 + 4, 388, (Width - Margin * 2 - 8) / 2, 29);

    internal static Rectangle CharacterChoiceBounds(int index)
    {
        const int gap = 8;
        var width = (CharacterAttributesBounds.Width - gap) / 2;
        return new(CharacterAttributesBounds.Left + index * (width + gap), 295, width, 39);
    }

    private static Rectangle TileBounds(int column, int row) =>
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

        if (preview.InCastle)
            DrawCastle(preview, cursor, padKey, choiceIndex, controls, padConfirm);
        else if (preview.Restarting)
            DrawRestart(preview, padConfirm);
        else if (preview.InShop)
            DrawShopScreen(preview, choiceIndex, controls, padConfirm);
        else if (preview.Surface is { } surface)
            DrawSurface(preview, surface, choiceIndex, cursor, controls, padConfirm);
        else if (preview.Title.Stage == TitleStage.Startup)
        {
            if (preview.ChoosingCharacter && preview.Creation.Roll is { } roll)
                DrawCharacter(preview, roll, choiceIndex, padConfirm);
            else
                DrawStartup(preview, cursor, padKey);
        }
        else
            DrawWelcome(preview, cursor, padConfirm);

        canvas.Flush();
        texture.SetData(bitmap.GetPixelSpan().ToArray());
    }

    internal void Draw(SpriteBatch sprites) => sprites.Draw(texture, Vector2.Zero, Color.White);

    private void DrawWelcome(StartupPreview preview, bool cursor, string padConfirm)
    {
        foreach (var (row, column, entry, inverse) in StartupPreview.WelcomeLines)
            Write(row, column, preview.Text(entry), inverse);

        var stage = preview.Title.Stage;
        var prompt = stage == TitleStage.Loading ? StartupPreview.LoadingEntry : StartupPreview.ContinueEntry;
        Write(23, 8, preview.Text(prompt), cursor: stage == TitleStage.Welcome && cursor);
        if (stage == TitleStage.Welcome)
        {
            Fill(new(0, ScreenHeight, Width, Height), new(24, 28, 35));
            Label($"Click to continue   /   Pad {padConfirm} to continue", Width / 2, ScreenHeight + 29, SKColors.White);
        }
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

    private void DrawKeys(bool name, int padKey)
    {
        var labels = KeysFor(name);
        for (var index = 0; index < labels.Length; index++)
        {
            var key = KeyBounds(index, name);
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
            DrawCastleContinue(selected, padConfirm);
            return;
        }

        if (preview.AnsweringCastleOffer)
        {
            DrawCastleLines(row, CastleText("Offer"));
            DrawChoice(CastleChoiceBounds(0, offer: true), CastleText("Accept"), selected == 0);
            DrawChoice(CastleChoiceBounds(1, offer: true), CastleText("Decline"), selected == 1);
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

        DrawCastleContinue(selected, padConfirm);
    }

    private void DrawCastleContinue(int selected, string padConfirm)
    {
        DrawChoice(CastleChoiceBounds(0, offer: false), CastleText("Continue"), selected == 0);
        Label(CastleText("ContinueHelp", padConfirm), Width / 2, ScreenHeight + 29, SKColors.White);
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

    private void DrawCharacter(StartupPreview preview, AkalabethRoll roll, int selected, string padConfirm)
    {
        canvas.Clear(new(17, 23, 31));
        var reviewing = preview.Creation.Step == AkalabethCreationStep.ReviewRoll;
        DrawAttributes(preview, roll, CharacterAttributesBounds);
        if (!reviewing)
            Label(CharacterText("AcceptedAnswer", CharacterText("ReviewRoll")), Width / 2, 251, SurfaceMuted);
        Label(CharacterText(reviewing ? "ReviewRoll" : "ChooseClass"), Width / 2, 274, SKColors.White,
            style: headingFont);
        var first = CharacterText(reviewing ? "KeepRoll" : "Fighter");
        var second = CharacterText(reviewing ? "Reroll" : "Mage");
        DrawChoice(CharacterChoiceBounds(0), CharacterText("Shortcut", first, reviewing ? "Y" : "F"), selected == 0);
        DrawChoice(CharacterChoiceBounds(1), CharacterText("Shortcut", second, reviewing ? "N" : "M"), selected == 1);
        Fill(new(0, ScreenHeight, Width, Height), new(24, 32, 43));
        Label(CharacterText("ChoiceHelp", padConfirm), Width / 2, ScreenHeight + 29, SKColors.White);
    }

    private static string CharacterText(string entry, params object[] values) =>
        PreviewText(CharacterStrings, entry, values);

    private void DrawAttributes(StartupPreview preview, AkalabethRoll attributes, Rectangle bounds, int rowHeight = 29)
    {
        Fill(new(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom), new(30, 40, 52));
        double[] values = [attributes.HitPoints, attributes.Strength, attributes.Dexterity,
            attributes.Stamina, attributes.Wisdom, attributes.Gold];
        for (var i = 0; i < values.Length; i++)
        {
            var label = StartupPreview.PlainText(preview.AttributeLabels[i]).Trim().TrimEnd('.');
            var baseline = bounds.Top + 25 + i * rowHeight;
            Label(label, bounds.Left + 12, baseline, new(179, 199, 214), SKTextAlign.Left);
            Label($"{values[i]}", bounds.Right - 12, baseline, SKColors.White, SKTextAlign.Right);
        }
    }

    private void DrawShopScreen(StartupPreview preview, int selected, StartupControls controls, string padConfirm)
    {
        canvas.Clear(new(17, 23, 31));

        if (preview.Shop is { IsOpen: true } shop)
        {
            Label(ShopPreviewText("Opening"), Margin, 42, SKColors.White, SKTextAlign.Left, headingFont);
            DrawAttributes(preview, shop.Attributes, SideAttributesBounds);
            Label(CharacterText(shop.Class.ToString()), Margin + 12, 277, SKColors.White, SKTextAlign.Left);
            DrawShop(preview, shop.Offers, shop.Inventory, selected, controls, padConfirm);
        }
        else
        {
            var surface = preview.Surface!;
            Label(ShopPreviewText("Town"), Margin, 42, SKColors.White, SKTextAlign.Left, headingFont);
            DrawAttributes(preview, surface.Attributes, SideAttributesBounds);
            DrawShop(preview, surface.Offers, surface.Inventory, selected, controls, padConfirm);
        }
    }

    private void DrawShop(StartupPreview preview, IReadOnlyList<AkalabethShopOffer> offers,
        IReadOnlyDictionary<string, double> inventory, int selected, StartupControls controls, string padConfirm)
    {
        const int keyX = ChoiceLeft + 12;
        const int itemX = keyX + 20;
        const int goldX = 394;
        const int lotX = 427;
        const int damageX = 483;
        const int ownedX = Width - Margin - 7;
        Label(ShopPreviewText("Item"), itemX, 58, SurfaceMuted, SKTextAlign.Left);
        Label(ShopPreviewText("Gold"), goldX, 58, SurfaceMuted, SKTextAlign.Right);
        Label(ShopPreviewText("Lot"), lotX, 58, SurfaceMuted, SKTextAlign.Right);
        Label(ShopPreviewText("Damage"), damageX, 58, SurfaceMuted, SKTextAlign.Right);
        Label(ShopPreviewText("Owned"), ownedX, 58, SurfaceMuted, SKTextAlign.Right);

        for (var i = 0; i < offers.Count; i++)
        {
            var offer = offers[i];
            var bounds = ShopChoiceBounds(i);
            var slot = i.ToString(CultureInfo.InvariantCulture);
            var baseline = bounds.Center.Y + 5;
            DrawChoiceBackground(bounds, !preview.LeavingShop && selected == i);
            Label(StartupControls.ShopKeys[i].ToString(), keyX, baseline, SurfaceMuted, SKTextAlign.Left);
            Label(preview.ItemName(offer.ItemKey), itemX, baseline, SKColors.White, SKTextAlign.Left);
            Label(offer.Price.ToString(CultureInfo.CurrentCulture), goldX, baseline, SKColors.White, SKTextAlign.Right);
            Label(offer.Quantity.ToString(CultureInfo.CurrentCulture), lotX, baseline, SKColors.White, SKTextAlign.Right);
            Label(preview.ShopText($"damage-{slot}") ?? "", damageX, baseline, SKColors.White, SKTextAlign.Right);
            Label(inventory[offer.ItemKey].ToString("0.#", CultureInfo.CurrentCulture), ownedX,
                baseline, SKColors.White, SKTextAlign.Right);
        }

        if (!preview.LeavingShop)
            DrawChoice(ShopChoiceBounds(offers.Count),
                CharacterText("Shortcut", ShopPreviewText("Leave"), StartupControls.ShopKeys[offers.Count]),
                selected == offers.Count);
        var start = preview.PurchaseHistoryStart;
        var end = Math.Min(start + StartupPreview.PurchaseHistoryRows, preview.PurchaseHistory.Count);
        for (var i = start; i < end; i++)
        {
            var (item, result) = preview.PurchaseHistory[i];
            var message = ShopPreviewText(result.ToString());
            if (item is not null)
                message = ShopPreviewText("ItemResult", preview.ItemName(item), message);
            Label(message, Margin, 334 + (i - start) * CellHeight, SurfaceMuted, SKTextAlign.Left);
        }
        if (preview.LatestPurchaseHistoryStart > 0 && !preview.LeavingShop)
        {
            DrawShopHistoryButton(older: true, start > 0, controls);
            DrawShopHistoryButton(older: false, start < preview.LatestPurchaseHistoryStart, controls);
        }
        Fill(new(0, 424, Width, ShopHeight), SurfacePanel);
        var footer = preview.LeavingShop ? ShopPreviewText("Farewell") : CharacterText("ChoiceHelp", padConfirm);
        Label(footer, Width / 2, 445, SKColors.White);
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
            AkalabethSurfaceStep.Statistics => SurfaceText("Statistics"),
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
                DrawDungeon(preview, surface, selected, controls, padConfirm);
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
        var memorialTop = sceneTop + Apple2OverworldArt.Rows * 2;
        Fill(new(0, memorialTop, Width, sceneTop + ScreenHeight), SKColors.Black);
        var cause = SurfaceText(surface.Step.ToString());
        if (surface.Step == AkalabethSurfaceStep.RestartRequired)
            Label(cause, Width / 2, memorialTop + 30, SKColors.White);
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
        const int panelTop = 55;
        const int panelHeight = 142;
        const int rowHeight = 21;
        const int priceX = Margin + 12;
        const int damageX = 169;
        const int itemX = 283;
        var right = Width - Margin;

        DrawAttributes(preview, surface.Attributes, new(Margin, panelTop, ChoiceLeft - Margin - 16, panelHeight),
            rowHeight);
        Label(SurfaceText("Inventory"), ChoiceLeft, 42, SKColors.White, SKTextAlign.Left, headingFont);
        Fill(new(ChoiceLeft, panelTop, right, panelTop + panelHeight), new(30, 40, 52));
        Fill(new(Margin, 208, right, 333), SurfacePanel);
        Label(preview.ShopText("price-column") ?? SurfaceText("Price"), priceX, 227, SurfaceMuted, SKTextAlign.Left);
        Label(preview.ShopText("damage-column") ?? SurfaceText("Damage"), damageX, 227, SurfaceMuted, SKTextAlign.Left);
        Label(preview.ShopText("item-column") ?? SurfaceText("Item"), itemX, 227, SurfaceMuted, SKTextAlign.Left);

        for (var i = 0; i < surface.Offers.Count; i++)
        {
            var offer = surface.Offers[i];
            var item = preview.ItemName(offer.ItemKey);
            var owned = surface.Inventory[offer.ItemKey].ToString("0.#", CultureInfo.CurrentCulture);
            var inventoryBaseline = panelTop + 25 + i * rowHeight;
            Label(item, ChoiceLeft + 12, inventoryBaseline, SurfaceMuted, SKTextAlign.Left);
            Label(owned, right - 12, inventoryBaseline, SKColors.White, SKTextAlign.Right);

            var slot = i.ToString(CultureInfo.InvariantCulture);
            var price = preview.ShopText($"price-{slot}") ?? (offer.Quantity == 1
                ? offer.Price.ToString(CultureInfo.CurrentCulture)
                : SurfaceText("PriceForQuantity", offer.Price, offer.Quantity));
            var referenceBaseline = 246 + i * 16;
            Label(price, priceX, referenceBaseline, SKColors.White, SKTextAlign.Left);
            Label(preview.ShopText($"damage-{slot}") ?? "", damageX, referenceBaseline, SKColors.White, SKTextAlign.Left);
            Label(item, itemX, referenceBaseline, SKColors.White, SKTextAlign.Left);
        }

        Label(SurfaceText("StatisticsReply"), Margin, 356, SurfaceMuted, SKTextAlign.Left);
        Fill(new(Margin, StatisticsReplyTop, right, StatisticsReturnBounds.Top - 5), SurfacePanel);
        Write(1, 3, preview.Field, cursor: cursor, marginColumns: 2, topOffset: StatisticsReplyTop);
        DrawChoice(StatisticsReturnBounds, SurfaceText("Return"), selected == 0);
        Label(SurfaceText("StatisticsHelp", keyboardConfirm, padConfirm), Width / 2, 536, SKColors.White);
    }

    private void DrawDungeon(StartupPreview preview, AkalabethSurface surface, int selected, StartupControls controls,
        string padConfirm)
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
        var prompt = preview.CombatChoiceCount > 0 ? DungeonText(surface.Step.ToString()) : null;
        DrawHud(preview.Hud, surface.Status, DungeonImageTop, prompt);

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

    private void DrawHud(MixedModeHud hud, AkalabethSurfaceStatus? status, int top, string? prompt = null)
    {
        Fill(new(0, top + Apple2OverworldArt.Rows * 2, Width, top + ScreenHeight), SKColors.Black);
        const int firstRow = Apple2OverworldArt.Rows * 2 / CellHeight + 1;
        var row = firstRow;
        foreach (var (text, inverse) in prompt is null ? hud.Lines : hud.WithPrompt(prompt))
            Write(row++, 1, text, inverse, topOffset: top);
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
            if (inverse)
                Fill(new(x, y, x + CellWidth, y + CellHeight), SKColors.White);
            Label(glyphs.GetTextElement(), x + CellWidth / 2, y + 13, inverse ? SKColors.Black : SKColors.White);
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
