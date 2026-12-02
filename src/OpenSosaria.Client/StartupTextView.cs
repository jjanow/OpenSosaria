using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSosaria.Core;
using SkiaSharp;

namespace OpenSosaria.Client;

internal sealed class StartupTextView : IDisposable
{
    internal const int CellHeight = 16;
    internal const int ScreenHeight = Apple2HighResolution.Height * 2;
    internal const int Height = ScreenHeight + 48;
    private const int Width = Apple2HighResolution.Width;
    private const int CellWidth = 14;
    private const int Columns = Width / CellWidth;
    private const int KeyPitch = 32;
    private const int Margin = 24;
    private const int ChoiceLeft = 222;

    internal static readonly string[] KeyLabels =
        ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0", ".", "-", "+", "E", "Del", "Enter"];

    private readonly SKBitmap bitmap = new(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
    private readonly SKTypeface typeface = SKTypeface.FromFamilyName("monospace");
    private readonly SKPaint paint = new() { IsAntialias = true };
    private readonly SKFont font;
    private readonly SKFont headingFont;
    private readonly Texture2D texture;
    private readonly SKCanvas canvas;

    internal StartupTextView(GraphicsDevice graphics)
    {
        font = new(typeface, 14);
        headingFont = new(typeface, 22);
        texture = new(graphics, Width, Height);
        canvas = new(bitmap);
    }

    internal static Rectangle KeyBounds(int index)
    {
        var x = 8 + index * KeyPitch;
        return KeyLabels[index] switch
        {
            "Del" => new(x, ScreenHeight + 8, 37, 32),
            "Enter" => new(x + 9, ScreenHeight + 8, 55, 32),
            _ => new(x, ScreenHeight + 8, KeyPitch - 3, 32)
        };
    }

    internal static Rectangle ChoiceBounds(int index) =>
        new(ChoiceLeft, 63 + index * 43, Width - ChoiceLeft - Margin, 39);

    internal void Update(StartupPreview preview, bool cursor, int padKey, int choiceIndex, string padConfirm)
    {
        canvas.Clear(SKColors.Black);

        if (preview.Title.Stage == TitleStage.Startup)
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
        for (var index = 0; index < KeyLabels.Length; index++)
        {
            var key = KeyBounds(index);
            var selected = index == padKey;
            Fill(new(key.Left, key.Top, key.Right, key.Bottom), selected ? new(62, 117, 162) : new(44, 50, 60));
            Label(KeyLabels[index], key.Center.X, key.Center.Y + 5, SKColors.White);
        }
    }

    private void DrawCharacter(StartupPreview preview, AkalabethRoll roll, int selected, string padConfirm)
    {
        canvas.Clear(new(17, 23, 31));
        var shop = preview.Shop;
        var heading = preview.Creation.Step switch
        {
            AkalabethCreationStep.ReviewRoll => "Review attributes",
            AkalabethCreationStep.SelectClass => "Choose a class",
            _ => shop!.IsOpen ? "Opening shop" : "Shop closed"
        };
        Label(heading, Margin, 42, SKColors.White, SKTextAlign.Left, headingFont);
        Fill(new(Margin, 63, ChoiceLeft - 16, 251), new(30, 40, 52));
        var attributes = shop?.Attributes ?? roll;
        double[] values = [attributes.HitPoints, attributes.Strength, attributes.Dexterity,
            attributes.Stamina, attributes.Wisdom, attributes.Gold];
        for (var i = 0; i < values.Length; i++)
        {
            var label = StartupPreview.PlainText(preview.AttributeLabels[i]).Trim().TrimEnd('.');
            var baseline = 88 + i * 29;
            Label(label, Margin + 12, baseline, new(179, 199, 214), SKTextAlign.Left);
            Label($"{values[i]}", ChoiceLeft - 28, baseline, SKColors.White, SKTextAlign.Right);
        }

        if (shop is null)
        {
            var reviewing = preview.Creation.Step == AkalabethCreationStep.ReviewRoll;
            DrawChoice(0, reviewing ? "Keep roll" : "Fighter", selected);
            DrawChoice(1, reviewing ? "Reroll" : "Mage", selected);
        }
        else
        {
            Label(shop.Class.ToString(), Margin + 12, 277, SKColors.White, SKTextAlign.Left);
            DrawShop(preview, shop, selected);
        }

        if (preview.ChoiceCount > 0)
        {
            Fill(new(0, ScreenHeight, Width, Height), new(24, 32, 43));
            Label($"Click an option  /  Arrows + Enter  /  D-pad + {padConfirm}",
                Width / 2, ScreenHeight + 29, SKColors.White);
        }
    }

    private void DrawShop(StartupPreview preview, AkalabethOpeningShop shop, int selected)
    {
        for (var i = 0; i < shop.Offers.Count; i++)
        {
            var offer = shop.Offers[i];
            var owned = shop.Inventory[offer.ItemKey];
            var detail = shop.IsOpen ? $"{offer.Price} gold for {offer.Quantity}  /  {owned} owned" : $"{owned} owned";
            DrawChoice(i, preview.ItemName(offer.ItemKey), shop.IsOpen ? selected : -1, detail);
        }
        if (!shop.IsOpen)
            return;

        DrawChoice(shop.Offers.Count, "Leave shop", selected);
        var status = preview.PurchaseResult switch
        {
            ShopPurchaseResult.Purchased => "Purchase complete.",
            ShopPurchaseResult.InsufficientGold => "You need more gold for that item.",
            ShopPurchaseResult.ClassRestricted => "Your class cannot buy that item.",
            ShopPurchaseResult.UnknownItem => "That item is unavailable.",
            _ => ""
        };
        Label(status, Margin, 376, new(179, 199, 214), SKTextAlign.Left);
    }

    private void DrawChoice(int index, string label, int selected, string? detail = null)
    {
        var bounds = ChoiceBounds(index);
        Fill(new(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom),
            index == selected ? new(49, 93, 127) : new(30, 40, 52));
        Label(label, bounds.Left + 12, detail is null ? bounds.Top + 24 : bounds.Top + 16,
            SKColors.White, SKTextAlign.Left);
        if (detail is not null)
            Label(detail, bounds.Left + 12, bounds.Top + 32, new(195, 214, 228), SKTextAlign.Left);
    }

    private int Write(int row, int column, string text, bool inverse = false, bool cursor = false)
    {
        var glyphs = System.Globalization.StringInfo.GetTextElementEnumerator(text);
        while (glyphs.MoveNext())
        {
            var x = (column - 1) * CellWidth;
            var y = (row - 1) * CellHeight;
            if (inverse)
                Fill(new(x, y, x + CellWidth, y + CellHeight), SKColors.White);
            Label(glyphs.GetTextElement(), x + CellWidth / 2, y + 13, inverse ? SKColors.Black : SKColors.White);
            AdvanceCell(ref row, ref column);
        }

        if (cursor)
        {
            var x = (column - 1) * CellWidth;
            var y = row * CellHeight;
            Fill(new(x + 2, y - 3, x + CellWidth - 2, y - 1), SKColors.White);
        }
        return row;
    }

    private static void AdvanceCell(ref int row, ref int column)
    {
        column++;
        if (column > Columns)
        {
            column = 1;
            row++;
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
        paint.Dispose();
        headingFont.Dispose();
        font.Dispose();
        typeface.Dispose();
    }
}
