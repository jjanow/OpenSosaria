using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>Native-sized Pony Canyon raster presentation for the DOS rules view.</summary>
internal sealed class Ultima2Pc98Canvas(Ultima2Pc98Art art) : IDisposable
{
    private const int VisibleColumns = 19;
    private const int VisibleRows = 9;
    private const int Tile = Ultima2Pc98Art.TileSize;
    private const int Margin = 16;
    private const int Water = 0;
    private static readonly SKColor[] Palette = Enumerable.Range(0, 8).Select(index =>
        new SKColor((byte)((index & 2) != 0 ? 255 : 0), (byte)((index & 4) != 0 ? 255 : 0),
            (byte)((index & 1) != 0 ? 255 : 0))).ToArray();

    // DOS tile meanings mapped to the corresponding Pony Canyon tile. The port uses two
    // ruler appearances, and its locked-door versus letter I placement still needs review.
    private static readonly int[] TileMapping =
    [
        0, 1, 2, 3, 4, 7, 8, 9, 10, 11, 12, 52, 54, 56, 58, 60,
        62, 46, 47, 48, 49, 45, 44, 5, 64, 66, 68, 72, 6, 13, 14, 15,
        16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31,
        43, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 74, 76, 78, 80
    ];

    // North, east, south, west bits. The original MAP.DAT stores these overlay IDs.
    private static readonly int[] CoastMapping = [0, 101, 103, 105, 100, 102, 104, 106,
        107, 109, 111, 113, 108, 110, 112, 114];

    private readonly Dictionary<(int Bank, int Ground, int Coast, int Actor, int Rotation), SKImage> surfaceImages = new();
    private readonly SKPaint fill = new() { IsAntialias = false };
    private SKImage? origin;
    private readonly SKImage?[] titleFrames = new SKImage?[art.TitleFrames.Length];
    private readonly SKImage?[] endingPictures = new SKImage?[art.EndingPictures.Length];
    private SKImage? skull;

    internal void DrawSurface(SKCanvas canvas, IReadOnlyList<byte> codes, int phase)
    {
        Frame(canvas, commands: true);
        var view = codes as Ultima2SurfaceView;
        var bank = view?.Planet switch { 1 or 2 => 1, > 2 => 2, _ => 0 };
        for (var row = 0; row < VisibleRows; row++)
        for (var column = 0; column < VisibleColumns; column++)
        {
            // DOS has one extra row above and one extra column to the right of this viewport.
            var sourceRow = row + 1;
            var display = TileMapping[codes[sourceRow * Ultima2EndingFrame.ViewWidth + column] / 2];
            var ground = view is null ? display : TileMapping[view.GroundAt(column, sourceRow) / 2];
            var coast = view is not null && ground == Water ? CoastTile(view, column, sourceRow) : 0;
            var actor = ground == display ? 0 : display;
            if (actor is >= 52 and <= 80)
                actor += phase / 2 % 2;
            var rotation = ground is Water or 5 ? phase / 2 % Tile : 0;
            var key = (bank, ground, coast, actor, rotation);
            if (!surfaceImages.TryGetValue(key, out var image))
            {
                image = MakeTile(bank, ground, coast, actor, rotation);
                surfaceImages.Add(key, image);
            }
            canvas.DrawImage(image, Margin + column * Tile, Margin + row * Tile);
        }
    }

    internal static int CoastTile(Ultima2SurfaceView view, int column, int row)
    {
        var mask = (view.GroundAt(column, row - 1) != Water ? 1 : 0) |
            (view.GroundAt(column + 1, row) != Water ? 2 : 0) |
            (view.GroundAt(column, row + 1) != Water ? 4 : 0) |
            (view.GroundAt(column - 1, row) != Water ? 8 : 0);
        return CoastMapping[mask];
    }

    private SKImage MakeTile(int bank, int ground, int coast, int actor, int rotation)
    {
        var pixels = RotateRows(art.Tile(ground, bank).Pixels, rotation);
        if (coast != 0)
            Composite(pixels, art.Tile(coast));
        if (actor != 0)
            Composite(pixels, art.Tile(actor));
        return Image(pixels, Tile, Tile);
    }

    internal static byte[] RotateRows(ReadOnlySpan<byte> pixels, int rows)
    {
        var offset = rows * Tile;
        var result = new byte[pixels.Length];
        pixels[(pixels.Length - offset)..].CopyTo(result);
        pixels[..(pixels.Length - offset)].CopyTo(result.AsSpan(offset));
        return result;
    }

    internal static void Composite(Span<byte> destination, Ultima2Pc98Tile source)
    {
        for (var index = 0; index < destination.Length; index++)
            destination[index] = source.PreserveMask[index] == 0 ? source.Pixels[index] :
                (byte)(destination[index] | source.Pixels[index]);
    }

    internal void Frame(SKCanvas canvas, bool commands)
    {
        var height = commands ? 320 : 400;
        Rect(canvas, 0, 0, 640, height, Palette[1]);
        Rect(canvas, 16, 14, 608, 2, Palette[7]);
        Rect(canvas, 14, 16, 2, height - 32, Palette[7]);
        Rect(canvas, 624, 16, 2, height - 32, Palette[7]);
        Rect(canvas, 16, height - 16, 608, 2, Palette[7]);
        Rect(canvas, 16, 16, 608, height - 32, Palette[0]);
        ReadOnlySpan<int> cornerInset = [12, 12, 8, 8, 6, 6, 4, 4, 2, 2, 2, 2];
        for (var y = 0; y < cornerInset.Length; y++)
        {
            var inset = cornerInset[y];
            Rect(canvas, 0, y, inset, 1, Palette[0]);
            Rect(canvas, 640 - inset, y, inset, 1, Palette[0]);
            if (!commands)
            {
                Rect(canvas, 0, height - y - 1, inset, 1, Palette[0]);
                Rect(canvas, 640 - inset, height - y - 1, inset, 1, Palette[0]);
            }
        }
        if (commands)
        {
            Rect(canvas, 482, 320, 10, 80, Palette[1]);
            Rect(canvas, 480, 320, 2, 80, Palette[7]);
            Rect(canvas, 492, 320, 2, 80, Palette[7]);
        }
    }

    internal void Origin(SKCanvas canvas)
    {
        origin ??= Image(art.Origin, Ultima2Pc98Art.OriginWidth, Ultima2Pc98Art.OriginHeight);
        canvas.DrawImage(origin, 100, 4);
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

    internal void Interior(SKCanvas canvas, Ultima2DosStart snapshot, Ultima2InteriorState state)
    {
        Frame(canvas, commands: true);
        using var image = Image(Ultima2Pc98InteriorPixels.Draw(art, snapshot.Map, snapshot.Position, state),
            Ultima2Pc98InteriorPixels.Width, Ultima2Pc98InteriorPixels.Height);
        canvas.DrawImage(image, Margin, Margin);
    }

    internal void Ending(SKCanvas canvas, int page)
    {
        var scene = art.EndingScenes[page];
        var picture = endingPictures[scene.PictureIndex] ??= Image(art.EndingPictures[scene.PictureIndex],
            Ultima2Pc98Art.ScreenWidth, Ultima2Pc98Art.ScreenHeight);
        canvas.DrawImage(picture, 0, 0);
        foreach (var caption in scene.Captions)
        {
            var x = Ultima2Pc98EndingScene.CaptionX;
            foreach (var character in caption.Text)
            {
                if (character != ' ' && !DrawGlyph(canvas, character, x, caption.Y, SKColors.White))
                {
                    using var typeface = SKFontManager.Default.MatchCharacter("sans-serif", ["ja"], character);
                    using var font = new SKFont(typeface ?? SKTypeface.Default, Ultima2Pc98Art.GlyphSize);
                    fill.Color = SKColors.White;
                    canvas.DrawText(character.ToString(), x, caption.Y + 14, SKTextAlign.Left, font, fill);
                }
                x += Ultima2Pc98Art.GlyphSize;
            }
        }
    }

    internal bool DrawGlyph(SKCanvas canvas, char character, int x, int y, SKColor color)
    {
        var glyph = art.Glyph(character);
        if (glyph is null)
            return false;
        fill.Color = color;
        for (var row = 0; row < Ultima2Pc98Art.GlyphSize; row++)
        for (var column = 0; column < Ultima2Pc98Art.GlyphSize; column++)
            if (glyph[row * Ultima2Pc98Art.GlyphSize + column] != 0)
                canvas.DrawRect(x + column, y + row, 1, 1, fill);
        return true;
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
        foreach (var image in surfaceImages.Values)
            image.Dispose();
        origin?.Dispose();
        foreach (var image in titleFrames)
            image?.Dispose();
        foreach (var image in endingPictures)
            image?.Dispose();
        skull?.Dispose();
        fill.Dispose();
    }
}
