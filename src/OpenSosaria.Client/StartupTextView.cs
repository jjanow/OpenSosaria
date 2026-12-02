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

    internal static readonly string[] KeyLabels =
        ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0", ".", "-", "+", "E", "Del", "Enter"];

    private readonly SKBitmap bitmap = new(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
    private readonly SKTypeface typeface = SKTypeface.FromFamilyName("monospace");
    private readonly SKPaint paint = new() { IsAntialias = true };
    private readonly SKFont font;
    private readonly Texture2D texture;
    private readonly SKCanvas canvas;

    internal StartupTextView(GraphicsDevice graphics)
    {
        font = new(typeface, 14);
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

    internal void Update(StartupPreview preview, bool cursor, int padKey, string padPrompt)
    {
        canvas.Clear(SKColors.Black);

        if (preview.Title.Stage == TitleStage.Startup)
            DrawStartup(preview, cursor, padKey);
        else
            DrawWelcome(preview, cursor, padPrompt);

        canvas.Flush();
        texture.SetData(bitmap.GetPixelSpan().ToArray());
    }

    internal void Draw(SpriteBatch sprites) => sprites.Draw(texture, Vector2.Zero, Color.White);

    private void DrawWelcome(StartupPreview preview, bool cursor, string padPrompt)
    {
        foreach (var (row, column, entry, inverse) in StartupPreview.WelcomeLines)
            Write(row, column, preview.Text(entry), inverse);

        var stage = preview.Title.Stage;
        var prompt = stage == TitleStage.Loading ? StartupPreview.LoadingEntry : StartupPreview.ContinueEntry;
        Write(23, 8, preview.Text(prompt), cursor: stage == TitleStage.Welcome && cursor);
        if (stage == TitleStage.Welcome)
        {
            Fill(new(0, ScreenHeight, Width, Height), new(24, 28, 35));
            Label($"Click to continue   /   {padPrompt}", Width / 2, ScreenHeight + 29, SKColors.White);
        }
    }

    private void DrawStartup(StartupPreview preview, bool cursor, int padKey)
    {
        var step = preview.Creation.Step;
        if (preview.Creation.Roll is { } roll)
        {
            double[] values = [roll.HitPoints, roll.Strength, roll.Dexterity, roll.Stamina, roll.Wisdom, roll.Gold];
            for (var i = 0; i < values.Length; i++)
                Write(5 + i, 1, $"{StartupPreview.PlainText(preview.AttributeLabels[i])} {values[i]}");
            return;
        }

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

    private void Label(string text, int x, int baseline, SKColor color)
    {
        paint.Color = color;
        canvas.DrawText(text, x, baseline, SKTextAlign.Center, font, paint);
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
        font.Dispose();
        typeface.Dispose();
    }
}
