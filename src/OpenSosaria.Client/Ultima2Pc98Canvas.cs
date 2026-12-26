using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>Native-sized Pony Canyon raster presentation for the DOS rules view.</summary>
internal sealed partial class Ultima2Pc98Canvas(Ultima2Pc98Art art) : IDisposable
{
    private const int Tile = Ultima2Pc98Art.TileSize;
    private const int Margin = 16;
    private static readonly SKColor[] Palette = Enumerable.Range(0, 8).Select(index =>
        new SKColor((byte)((index & 2) != 0 ? 255 : 0), (byte)((index & 4) != 0 ? 255 : 0),
            (byte)((index & 1) != 0 ? 255 : 0))).ToArray();

    internal static SKColor PaletteColor(int index) => Palette[index];

    private readonly SKPaint fill = new() { IsAntialias = false };
    private SKImage? origin;
    private readonly SKImage?[] titleFrames = new SKImage?[art.TitleFrames.Length];
    private readonly SKImage?[] endingPictures = new SKImage?[art.EndingPictures.Length];
    private SKImage? skull;

    internal void Frame(SKCanvas canvas, bool commands)
    {
        if (commands)
        {
            PlayFrame(canvas);
            return;
        }
        const int height = Ultima2Pc98Art.ScreenHeight;
        Rect(canvas, 0, 0, 640, height, Palette[1]);
        Rect(canvas, 14, 14, 612, 2, Palette[7]);
        Rect(canvas, 14, 16, 2, height - 32, Palette[7]);
        Rect(canvas, 624, 16, 2, height - 32, Palette[7]);
        Rect(canvas, 14, height - 16, 612, 2, Palette[7]);
        Rect(canvas, 16, 16, 608, height - 32, Palette[0]);
        for (var y = 0; y < CornerInset.Length; y++)
        {
            var inset = CornerInset[y];
            Rect(canvas, 0, y, inset, 1, Palette[0]);
            Rect(canvas, 640 - inset, y, inset, 1, Palette[0]);
            Rect(canvas, 0, height - y - 1, inset, 1, Palette[0]);
            Rect(canvas, 640 - inset, height - y - 1, inset, 1, Palette[0]);
        }
    }

    internal void Origin(SKCanvas canvas)
    {
        origin ??= Image(art.Origin, Ultima2Pc98Art.OriginWidth, Ultima2Pc98Art.OriginHeight);
        canvas.DrawImage(origin, CompleteLogoX, LogoY);
    }

    internal void Title(SKCanvas canvas, int frame)
    {
        var image = titleFrames[frame] ??= Image(art.TitleFrames[frame], Ultima2Pc98Art.ScreenWidth,
            Ultima2Pc98Art.ScreenHeight);
        canvas.DrawImage(image, 0, 0);
    }

    internal void CreditsBars(SKCanvas canvas)
    {
        Rect(canvas, 224, 16, 208, 6, Palette[5]);
        Rect(canvas, 224, 56, 208, 6, Palette[5]);
    }

    internal void Death(SKCanvas canvas)
    {
        Frame(canvas, commands: true);
        skull ??= Image(art.DeathPicture, Ultima2Pc98Art.DeathWidth, Ultima2Pc98Art.DeathHeight);
        canvas.DrawImage(skull, 208, 34);
    }

    private void Rect(SKCanvas canvas, int x, int y, int width, int height, SKColor color)
    {
        fill.Color = color;
        canvas.DrawRect(x, y, width, height, fill);
    }

    private static SKImage Image(byte[] pixels, int width, int height)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        bitmap.Pixels = pixels.Select(index => Palette[index]).ToArray();
        return SKImage.FromBitmap(bitmap);
    }

    public void Dispose()
    {
        DisposeSurface();
        origin?.Dispose();
        foreach (var image in titleFrames)
            image?.Dispose();
        foreach (var image in endingPictures)
            image?.Dispose();
        skull?.Dispose();
        DisposeText();
        fill.Dispose();
    }
}
