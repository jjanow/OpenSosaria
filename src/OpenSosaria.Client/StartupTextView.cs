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
    internal const int DungeonHeight = 608;
    private const int Width = Apple2HighResolution.Width;
    private const int CellWidth = 14;
    private const int Columns = Width / CellWidth;
    private const int KeyPitch = 32;
    private const int Margin = 24;
    private const int ChoiceLeft = 222;
    private const int MapTop = 63;
    private const int TileSize = 80;
    private const int SurfaceControlsLeft = 286;
    private const int SurfaceStatusLeft = 342;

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
    private const int DungeonControlsTop = DungeonImageTop + DungeonImageHeight + 8;
    private const int DungeonFeedbackTop = 486;
    private const int DungeonHelpTop = 560;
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

    private readonly SKBitmap bitmap = new(new SKImageInfo(Width, DungeonHeight, SKColorType.Rgba8888, SKAlphaType.Opaque));
    private readonly SKBitmap dungeonImage = new(new SKImageInfo(Width, Apple2DungeonArt.Rows,
        SKColorType.Rgba8888, SKAlphaType.Opaque));
    private readonly byte[] dungeonRows = new byte[Apple2DungeonArt.LayerBytes];
    private DungeonView.Scene? drawnDungeonScene;
    private DungeonView.Encounter? dungeonEncounter;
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
        texture = new(graphics, Width, DungeonHeight);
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

    internal static Rectangle ChoiceBounds(int index) =>
        new(ChoiceLeft, 63 + index * 43, Width - ChoiceLeft - Margin, 39);

    internal static Rectangle CastleChoiceBounds(int index, bool offer)
    {
        const int gap = 8;
        const int panelWidth = Width - Margin * 2;
        var width = offer ? (panelWidth - gap) / 2 : panelWidth;
        return new(Margin + index * (width + gap), 337, width, 39);
    }

    internal static Rectangle StatisticsReturnBounds => new(ChoiceLeft, 343, Width - ChoiceLeft - Margin, 36);

    internal static Rectangle ShopChoiceBounds(int index) =>
        new(ChoiceLeft, 72 + index * 35, Width - ChoiceLeft - Margin, 32);

    internal static Rectangle CharacterChoiceBounds(int index)
    {
        const int gap = 8;
        var width = (CharacterAttributesBounds.Width - gap) / 2;
        return new(CharacterAttributesBounds.Left + index * (width + gap), 295, width, 39);
    }

    private static Rectangle TileBounds(int column, int row) =>
        new(Margin + column * TileSize, MapTop + row * TileSize, TileSize - 3, TileSize - 3);

    private static Rectangle SurfaceButtonBounds(int index) =>
        new(SurfaceControlsLeft, MapTop + index * 48, Width - SurfaceControlsLeft - Margin, 40);

    private static Rectangle DungeonButtonBounds(int index)
    {
        const int pitch = (Width - Margin * 2) / 3;
        return new(Margin + index % 3 * pitch, DungeonControlsTop + index / 3 * 28, pitch - 4, 26);
    }

    internal static Rectangle DungeonChoiceBounds(int index)
    {
        const int pitch = (Width - Margin * 2) / 2;
        return new(Margin + index % 2 * pitch, DungeonControlsTop + index / 2 * 28, pitch - 4, 26);
    }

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

    internal void Update(StartupPreview preview, bool cursor, int padKey, int choiceIndex,
        string padConfirm, string padAttack, string padErase)
    {
        canvas.Clear(SKColors.Black);

        if (preview.InCastle)
            DrawCastle(preview, cursor, padKey, choiceIndex, padConfirm, padErase);
        else if (preview.Surface is { } surface)
            DrawSurface(preview, surface, choiceIndex, padConfirm, padAttack);
        else if (preview.Title.Stage == TitleStage.Startup)
        {
            if (preview.Creation.Roll is { } roll)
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

    private void DrawCastle(StartupPreview preview, bool cursor, int padKey, int selected, string padConfirm,
        string padErase)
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
            Label(CastleText("NameHelp", padConfirm, padErase), Width / 2, ScreenHeight + 29, SKColors.White);
            return;
        }

        var name = preview.CastleDisplayName;
        if (name.Length != 0)
            row = DrawCastleLines(row, name) + 1;

        if (preview.AnsweringCastleOffer)
        {
            DrawCastleLines(row, CastleText("Offer"));
            DrawChoice(CastleChoiceBounds(0, offer: true), CastleText("Accept"), selected == 0);
            DrawChoice(CastleChoiceBounds(1, offer: true), CastleText("Decline"), selected == 1);
            Label(CastleText("OfferHelp", padConfirm), Width / 2, ScreenHeight + 29, SKColors.White);
            return;
        }

        DrawCastleLines(row, step switch
        {
            AkalabethSurfaceStep.CastleDismissal => CastleText("Dismissal"),
            AkalabethSurfaceStep.CastleKnighthood => CastleText("Ending", surface.SuggestedDifficulty!.Value),
            _ => CastleQuestText(step, preview.CreatureName(surface.QuestTask))
        });
        if (step is AkalabethSurfaceStep.CastleFirstQuest or AkalabethSurfaceStep.CastleNextQuest)
        {
            Fill(new(Margin, 282, Width - Margin, 329), SurfacePanel);
            Label(CastleText("Reward"), Margin + 12, 301, SurfaceMuted, SKTextAlign.Left);
            Label(CastleText("RewardValues"), Margin + 12, 319, SKColors.White, SKTextAlign.Left);
        }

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

    private int DrawCastleLines(int row, string text)
    {
        foreach (var line in text.Split('\n'))
            row = Write(row, 3, line, marginColumns: 2) + 1;
        return row;
    }

    private static string CastleText(string entry, params object[] values) =>
        PreviewText(CastleStrings, entry, values);

    private void DrawCharacter(StartupPreview preview, AkalabethRoll roll, int selected, string padConfirm)
    {
        canvas.Clear(new(17, 23, 31));
        if (preview.Shop is { } shop)
        {
            Label(ShopPreviewText("Opening"), Margin, 42, SKColors.White, SKTextAlign.Left, headingFont);
            DrawAttributes(preview, shop.Attributes, SideAttributesBounds);
            Label(CharacterText(shop.Class.ToString()), Margin + 12, 277, SKColors.White, SKTextAlign.Left);
            DrawShop(preview, shop.Offers, shop.Inventory, selected, padConfirm);
            return;
        }

        var reviewing = preview.Creation.Step == AkalabethCreationStep.ReviewRoll;
        DrawAttributes(preview, roll, CharacterAttributesBounds);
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

    private void DrawChoiceHelp(string padConfirm)
    {
        Fill(new(0, ScreenHeight, Width, Height), new(24, 32, 43));
        Label($"Click an option  /  Arrows + Enter  /  D-pad + {padConfirm}",
            Width / 2, ScreenHeight + 29, SKColors.White);
    }

    private void DrawShop(StartupPreview preview, IReadOnlyList<AkalabethShopOffer> offers,
        IReadOnlyDictionary<string, double> inventory, int selected, string padConfirm)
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
            DrawChoiceBackground(bounds, selected == i);
            Label(StartupControls.ShopKeys[i].ToString(), keyX, baseline, SurfaceMuted, SKTextAlign.Left);
            Label(preview.ItemName(offer.ItemKey), itemX, baseline, SKColors.White, SKTextAlign.Left);
            Label(offer.Price.ToString(CultureInfo.CurrentCulture), goldX, baseline, SKColors.White, SKTextAlign.Right);
            Label(offer.Quantity.ToString(CultureInfo.CurrentCulture), lotX, baseline, SKColors.White, SKTextAlign.Right);
            Label(preview.ShopText($"damage-{slot}") ?? "", damageX, baseline, SKColors.White, SKTextAlign.Right);
            Label(inventory[offer.ItemKey].ToString("0.#", CultureInfo.CurrentCulture), ownedX,
                baseline, SKColors.White, SKTextAlign.Right);
        }

        DrawChoice(ShopChoiceBounds(offers.Count),
            CharacterText("Shortcut", ShopPreviewText("Leave"), StartupControls.ShopKeys[offers.Count]),
            selected == offers.Count);
        if (preview.PurchaseResult is { } result)
            Label(ShopPreviewText(result.ToString()), ChoiceLeft, 348, SurfaceMuted, SKTextAlign.Left);
        DrawChoiceHelp(padConfirm);
    }

    private static string ShopPreviewText(string entry) => PreviewText(ShopStrings, entry, []);

    private void DrawSurface(StartupPreview preview, AkalabethSurface surface, int selected, string padConfirm, string padAttack)
    {
        canvas.Clear(new(17, 23, 31));
        var heading = surface.Step switch
        {
            AkalabethSurfaceStep.Command => SurfaceText("Heading"),
            AkalabethSurfaceStep.DungeonCommand or AkalabethSurfaceStep.DungeonPause or AkalabethSurfaceStep.DungeonStalled or
            AkalabethSurfaceStep.DungeonWeapon or AkalabethSurfaceStep.DungeonAxeMode or AkalabethSurfaceStep.DungeonAmuletEffect or
            AkalabethSurfaceStep.DungeonAttackPause
                => DungeonText("Heading", preview.DungeonScene?.Depth ?? surface.Dungeon!.Depth),
            AkalabethSurfaceStep.TownShop => ShopPreviewText("Town"),
            AkalabethSurfaceStep.Statistics => SurfaceText("Statistics"),
            AkalabethSurfaceStep.Starved => "Out of food",
            AkalabethSurfaceStep.Dead => "Your character has died",
            AkalabethSurfaceStep.RestartRequired => "The world could not be drawn",
            _ => ""
        };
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
                DrawDungeon(preview, surface, selected, padConfirm, padAttack);
                break;
            case AkalabethSurfaceStep.TownShop:
                DrawAttributes(preview, surface.Attributes, SideAttributesBounds);
                DrawShop(preview, surface.Offers, surface.Inventory, selected, padConfirm);
                break;
            case AkalabethSurfaceStep.Statistics:
                DrawStatistics(preview, surface, selected, padConfirm);
                break;
            case AkalabethSurfaceStep.Starved:
            case AkalabethSurfaceStep.Dead:
            case AkalabethSurfaceStep.RestartRequired:
                DrawChoice(0, "Create a new character", selected);
                Label(AttackMessage(preview, surface), Margin, 125, SKColors.White, SKTextAlign.Left);
                DrawChoiceHelp(padConfirm);
                break;
        }
    }

    private void DrawStatistics(StartupPreview preview, AkalabethSurface surface, int selected, string padConfirm)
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

        DrawChoice(StatisticsReturnBounds, SurfaceText("Return"), selected == 0);
        Fill(new(0, ScreenHeight, Width, Height), new(24, 32, 43));
        Label(SurfaceText("StatisticsHelp", padConfirm), Width / 2, ScreenHeight + 29, SKColors.White);
    }

    private void DrawDungeon(StartupPreview preview, AkalabethSurface surface, int selected, string padConfirm, string padAttack)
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
        if (DrawDungeonImage(preview.DungeonArt, scene) is { } encounter)
        {
            var name = encounter.Creature is { } creature
                ? preview.CreatureName(creature) ?? DungeonText("Creature")
                : DungeonText("Chest");
            Label(DungeonText("InView", name), Margin, 64, SurfaceMuted, SKTextAlign.Left);
        }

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
            Label(DungeonText("MovementHelp", padAttack), Width / 2, DungeonHelpTop + 18, SKColors.White);
            Label(DungeonText("ActionHelp", padConfirm), Width / 2, DungeonHelpTop + 36, SKColors.White);
        }
        else if (preview.CombatChoiceCount > 0)
        {
            DrawCombatChoices(preview, surface, selected, padConfirm);
        }
        else if (surface.Step is AkalabethSurfaceStep.DungeonPause or AkalabethSurfaceStep.DungeonAttackPause)
        {
            DrawChoice(DungeonChoiceBounds(0), DungeonText("Continue"), selected == 0);
            Label(DungeonText("CombatChoiceHelp", padConfirm), Width / 2, DungeonHelpTop + 29, SKColors.White);
        }

        Fill(new(Margin, DungeonFeedbackTop, Width - Margin, DungeonHelpTop - 5), SurfacePanel);
        Label(DungeonFeedback(preview, surface), Margin + 12, DungeonFeedbackTop + 18, SKColors.White, SKTextAlign.Left);
        if (surface.Step == AkalabethSurfaceStep.DungeonStalled)
        {
            Label(AttackMessage(preview, surface), Margin + 12, DungeonFeedbackTop + 37, SurfaceMuted, SKTextAlign.Left);
        }
        else if (surface.Step is (AkalabethSurfaceStep.DungeonCommand or AkalabethSurfaceStep.DungeonPause)
            && surface.MonsterEvents.Count > 0)
        {
            var monster = surface.MonsterEvents[^1];
            var name = preview.CreatureName(monster.Type) ?? DungeonText("Creature");
            Label(MonsterMessage(monster, name), Margin + 12, DungeonFeedbackTop + 37, SurfaceMuted, SKTextAlign.Left);
        }

        var displayedStatus = surface.Status;
        if (surface.Step != AkalabethSurfaceStep.DungeonCommand)
        {
            var food = surface.Inventory[surface.FoodItemKey];
            displayedStatus = new(food > 100 ? Math.Floor(food) : food, surface.Attributes.HitPoints, surface.Attributes.Gold);
        }
        if (displayedStatus is { } status)
        {
            Fill(new(Margin + 12, DungeonFeedbackTop + 45, Width - Margin - 12, DungeonFeedbackTop + 46), new(59, 77, 91));
            Label(DungeonText("Food", status.Food), Margin + 12, DungeonFeedbackTop + 62, SKColors.White, SKTextAlign.Left);
            Label(DungeonText("HitPoints", status.HitPoints), Width / 2, DungeonFeedbackTop + 62, SKColors.White);
            Label(DungeonText("Gold", status.Gold), Width - Margin - 12, DungeonFeedbackTop + 62, SKColors.White, SKTextAlign.Right);
        }
    }

    private DungeonView.Encounter? DrawDungeonImage(Apple2DungeonArt? art, DungeonView.Scene? scene)
    {
        if (art is null)
            return DungeonView.DrawLegacy(canvas, DungeonBounds, scene, paint, stroke);
        if (scene is null)
        {
            Fill(DungeonBounds, SKColors.Black);
            return null;
        }
        if (drawnDungeonScene != scene)
        {
            dungeonEncounter = DungeonView.Compose(art, scene, dungeonRows);
            using var pixels = dungeonImage.PeekPixels();
            Apple2HighResolution.Decode(dungeonRows, pixels.GetPixelSpan<Color>());
            dungeonImage.NotifyPixelsChanged();
            drawnDungeonScene = scene;
        }
        canvas.DrawBitmap(dungeonImage, DungeonBounds);
        return dungeonEncounter;
    }

    private static string DungeonFeedback(StartupPreview preview, AkalabethSurface surface)
    {
        if (surface.Step == AkalabethSurfaceStep.DungeonStalled)
            return DungeonText("Stalled");
        if (preview.DungeonCommand is not { } command)
            return preview.SurfaceCommand?.Outcome == AkalabethSurfaceOutcome.DungeonEntrance
                ? DungeonText("Entered") : "";

        return command.Outcome switch
        {
            AkalabethDungeonOutcome.Blocked or AkalabethDungeonOutcome.Unrecognized or
            AkalabethDungeonOutcome.Descended or AkalabethDungeonOutcome.Ascended or
            AkalabethDungeonOutcome.Fell or
            AkalabethDungeonOutcome.Moved or AkalabethDungeonOutcome.Passed => DungeonText(command.Outcome.ToString()),
            AkalabethDungeonOutcome.Turned => DungeonText("Did" + command.Action),
            AkalabethDungeonOutcome.OpenedChest when surface.Dungeon?.LastChestReward is { } reward =>
                reward.ItemKey is { } key ? DungeonText("ChestReward", reward.Gold, preview.ItemName(key))
                    : DungeonText("ChestGold", reward.Gold),
            AkalabethDungeonOutcome.PauseChanged => DungeonText(surface.PauseEnabled ? "PauseOn" : "PauseOff"),
            AkalabethDungeonOutcome.Attack => surface.Step switch
            {
                AkalabethSurfaceStep.DungeonWeapon when preview.WeaponResult is AkalabethWeaponResult.NotOwned
                    or AkalabethWeaponResult.ClassRestricted => DungeonText(preview.WeaponResult.Value.ToString()),
                _ => AttackMessage(preview, surface)
            },
            _ => ""
        };
    }

    private void DrawCombatChoices(StartupPreview preview, AkalabethSurface surface, int selected, string padConfirm)
    {
        Label(DungeonText(surface.Step.ToString()), Width - Margin, 64, SKColors.White, SKTextAlign.Right);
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
        Label(DungeonText("CombatChoiceHelp", padConfirm), Width / 2, DungeonHelpTop + 29, SKColors.White);
    }

    private static string AttackMessage(StartupPreview preview, AkalabethSurface surface)
    {
        if (preview.DungeonCommand?.Outcome != AkalabethDungeonOutcome.Attack || surface.LastAttack is not { } attack)
            return "";

        var target = attack.TargetType is { } type ? preview.CreatureName(type) : null;
        return attack.Outcome switch
        {
            AkalabethAttackOutcome.Hit => DungeonText("AttackHit", target ?? DungeonText("Target"), attack.TargetHitPoints!.Value),
            AkalabethAttackOutcome.Killed => DungeonText("AttackKilled", target ?? DungeonText("Target"), attack.GoldAward),
            _ => DungeonText("Attack" + attack.Outcome)
        };
    }

    private static string DungeonText(string entry, params object[] values) =>
        PreviewText(DungeonStrings, entry, values);

    private static string PreviewText(ResourceManager strings, string entry, object[] values)
    {
        var text = strings.GetString(entry) ?? throw new InvalidOperationException($"Missing preview text '{entry}'.");
        return values.Length == 0 ? text : string.Format(CultureInfo.CurrentCulture, text, values);
    }

    private static string MonsterMessage(AkalabethMonsterEvent monster, string name) => monster.Action switch
    {
        AkalabethMonsterAction.Missed => DungeonText("MonsterMissed", name),
        AkalabethMonsterAction.Hit => DungeonText("MonsterHit", name, monster.Amount),
        AkalabethMonsterAction.StoleFood => DungeonText("MonsterStoleFood", name),
        AkalabethMonsterAction.StoleItem => DungeonText("MonsterStoleItem", name),
        _ => ""
    };

    private void DrawMap(StartupPreview preview, AkalabethSurface surface, string padConfirm)
    {
        var (x, y) = surface.Position;
        Label(SurfaceText("Position", x, y), Width - Margin, 41, SurfaceMuted, SKTextAlign.Right);
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var tile = surface.World[x + column - 1, y + row - 1];
                DrawMapTile(tile, TileBounds(column, row), column == 1 && row == 1);
            }
        }

        for (var i = 0; i < SurfaceButtons.Length; i++)
        {
            var bounds = SurfaceButtonBounds(i);
            Fill(new(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom), new(30, 40, 52));
            var action = SurfaceButtons[i];
            var label = action == AkalabethSurfaceAction.TogglePause && surface.PauseEnabled
                ? "PauseOn" : action.ToString();
            Label(SurfaceText(label), bounds.Left + 12, bounds.Top + 25, SKColors.White, SKTextAlign.Left);
        }

        Fill(new(Margin, 314, Width - Margin, ScreenHeight), SurfacePanel);
        Fill(new(SurfaceStatusLeft, 324, SurfaceStatusLeft + 1, 374), new(59, 77, 91));
        DrawSurfaceFeedback(preview, surface);
        if (surface.Status is { } status)
            DrawSurfaceStatus(status);

        Label(SurfaceText("MovementHelp"), Width / 2, ScreenHeight + 18, SurfaceMuted);
        Label(SurfaceText("EnterHelp", padConfirm), Width / 2, ScreenHeight + 36, SurfaceMuted);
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

    private void DrawSurfaceFeedback(StartupPreview preview, AkalabethSurface surface)
    {
        if (preview.DungeonCommand?.Outcome == AkalabethDungeonOutcome.Exited)
        {
            Label(DungeonText("Exited"), Margin + 12, 342, SKColors.White, SKTextAlign.Left);
            return;
        }
        if (preview.SurfaceCommand is not { } command)
            return;

        var message = command.Outcome switch
        {
            AkalabethSurfaceOutcome.Moved => SurfaceText("Moved", SurfaceText(command.Action.ToString())),
            AkalabethSurfaceOutcome.BlockedByMountain => SurfaceText("Attempted", SurfaceText(command.Action.ToString())),
            AkalabethSurfaceOutcome.PauseChanged => SurfaceText(surface.PauseEnabled ? "PauseEnabled" : "PauseDisabled"),
            AkalabethSurfaceOutcome.Unrecognized when command.Action == AkalabethSurfaceAction.Enter => SurfaceText("NoEntrance"),
            AkalabethSurfaceOutcome.Unrecognized or AkalabethSurfaceOutcome.Passed or AkalabethSurfaceOutcome.Unavailable
                => SurfaceText(command.Outcome.ToString()),
            _ => ""
        };
        Label(message, Margin + 12, 342, SKColors.White, SKTextAlign.Left);
        if (command.Outcome == AkalabethSurfaceOutcome.BlockedByMountain)
            Label(SurfaceText("BlockedByMountain"), Margin + 12, 364, new(244, 204, 152), SKTextAlign.Left);
    }

    private void DrawSurfaceStatus(AkalabethSurfaceStatus status)
    {
        DrawStatusValue("Food", status.Food.ToString("0.#", CultureInfo.CurrentCulture), 334);
        DrawStatusValue("HitPoints", status.HitPoints.ToString("G9", CultureInfo.CurrentCulture), 353);
        DrawStatusValue("Gold", status.Gold.ToString(CultureInfo.CurrentCulture), 372);
    }

    private void DrawStatusValue(string entry, string value, int baseline)
    {
        Label(SurfaceText(entry), SurfaceStatusLeft + 12, baseline, SurfaceMuted, SKTextAlign.Left);
        Label(value, Width - Margin - 12, baseline, SKColors.White, SKTextAlign.Right);
    }

    private static string SurfaceText(string entry, params object[] values) => PreviewText(SurfaceStrings, entry, values);

    private void DrawChoice(int index, string label, int selected, string? detail = null) =>
        DrawChoice(ChoiceBounds(index), label, index == selected, detail);

    private void DrawChoice(Rectangle bounds, string label, bool selected, string? detail = null)
    {
        DrawChoiceBackground(bounds, selected);
        Label(label, bounds.Left + 12, detail is null ? bounds.Top + 24 : bounds.Top + 16,
            SKColors.White, SKTextAlign.Left);
        if (detail is not null)
            Label(detail, bounds.Left + 12, bounds.Top + 32, new(195, 214, 228), SKTextAlign.Left);
    }

    private void DrawChoiceBackground(Rectangle bounds, bool selected) =>
        Fill(new(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom),
            selected ? new(49, 93, 127) : new(30, 40, 52));

    private int Write(int row, int column, string text, bool inverse = false, bool cursor = false,
        int marginColumns = 0)
    {
        var glyphs = System.Globalization.StringInfo.GetTextElementEnumerator(text);
        while (glyphs.MoveNext())
        {
            var x = (column - 1) * CellWidth;
            var y = (row - 1) * CellHeight;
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
            var y = row * CellHeight;
            Fill(new(x + 2, y - 3, x + CellWidth - 2, y - 1), SKColors.White);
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
        dungeonImage.Dispose();
        paint.Dispose();
        stroke.Dispose();
        headingFont.Dispose();
        font.Dispose();
        typeface.Dispose();
    }
}
