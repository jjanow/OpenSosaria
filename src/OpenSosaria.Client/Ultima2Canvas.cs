using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

internal sealed partial class Ultima2Canvas : IDisposable
{
    internal const int Width = 1088;
    internal const int Height = 704;
    internal const int ViewWidth = 640;
    internal const int ViewHeight = 320;
    internal const int RowHeight = 18;
    internal const int AnimationPhases = Ultima2DosModule.SurfaceTileSize;
    internal const byte WaterDisplayCode = 0;
    internal const byte FieldDisplayCode = 0x2E;
    private const int WaterTileIndex = WaterDisplayCode / 2;
    private const int FieldTileIndex = FieldDisplayCode / 2;
    private static readonly SKColor[] Palette =
        [SKColors.Black, new(0, 170, 170), new(170, 0, 170), new(170, 170, 170)];
    internal static SKColor PaletteColor(int index) => Palette[index];
    private static readonly uint[] PalettePixels =
        [.. Palette.Select(color => MemoryMarshal.Read<uint>(new byte[] { color.Red, color.Green, color.Blue, color.Alpha }))];
    private readonly SKBitmap bitmap = new(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
    private readonly SKCanvas canvas;
    private readonly SKPaint paint = new() { IsAntialias = false };
    private readonly SKTypeface typeface = SKTypeface.FromFamilyName("monospace");
    private readonly SKFont font;
    private readonly Texture2D texture;
    private readonly SKImage[] tiles;
    private readonly SKImage[] waterFrames;
    private readonly SKImage[] fieldFrames;
    private readonly Dictionary<string, SKImage> pictures = new(StringComparer.Ordinal);
    private readonly Ultima2DosMonsterArt monsters;
    private readonly Ultima2DosInteriorGeometry? interiorGeometry;
    private readonly byte[]? hitMark;
    private readonly Ultima2Pc98Canvas? pc98;
    internal DosAdapterFont? AdapterFont { get; init; }

    internal Ultima2Canvas(GraphicsDevice device, Ultima2DosModule module, Ultima2Pc98Art? pc98Art = null,
        Pc98FontRom? pc98Font = null)
    {
        texture = new(device, Width, Height);
        canvas = new(bitmap);
        font = new(typeface, 16);
        var tilePixels = module.SurfaceTiles();
        tiles = tilePixels.Select(tile => Image(tile, Ultima2DosModule.SurfaceTileSize,
            Ultima2DosModule.SurfaceTileSize)).ToArray();
        waterFrames = AnimatedFrames(tilePixels[WaterTileIndex], 4);
        fieldFrames = AnimatedFrames(tilePixels[FieldTileIndex], 1);
        foreach (var name in new[] { "PICDRA", "PICOUT", "PICTWN", "PICDNG", "PICSPA", "PICMIN" })
        {
            var picture = module.Picture(name);
            pictures.Add(name, Image(picture.Pixels.Span, picture.Width, picture.Height));
        }
        monsters = module.DungeonMonsters();
        interiorGeometry = module.InteriorGeometry();
        hitMark = module.HitMark();
        pc98 = pc98Art is null ? null : new Ultima2Pc98Canvas(pc98Art) { FontRom = pc98Font };
    }

    internal void Clear() => canvas.Clear(SKColors.Black);
    internal void Commit() => texture.SetData(bitmap.Bytes);
    internal void Draw(SpriteBatch batch) => batch.Draw(texture, Vector2.Zero, Color.White);

    internal void Text(string text, int x, int y, SKColor? color = null)
    {
        paint.Color = color ?? SKColors.White;
        paint.Style = SKPaintStyle.Fill;
        canvas.DrawText(text, x, y + 15, SKTextAlign.Left, font, paint);
    }

    internal void TextCells(string text, int column, int row, bool textMode = false)
    {
        const int scale = 2;
        const int cell = DosAdapterFont.GlyphSize * scale;
        paint.Style = SKPaintStyle.Fill;
        for (var index = 0; index < text.Length; index++)
        {
            var x = (column + index) * cell;
            var y = row * cell;
            paint.Color = Palette[0];
            canvas.DrawRect(x, y, cell, cell, paint);
            if (pc98 is not null && pc98.DrawGlyph(canvas, text[index], x, y, SKColors.White,
                    systemFont: AdapterFont is null || DosAdapterFont.Code(text[index]) is null))
                continue;
            if (AdapterFont is { } adapter && DosAdapterFont.Code(text[index]) is { } code)
            {
                paint.Color = textMode || pc98 is not null ? SKColors.White : Palette[3];
                for (var glyphY = 0; glyphY < DosAdapterFont.GlyphSize; glyphY++)
                for (var glyphX = 0; glyphX < DosAdapterFont.GlyphSize; glyphX++)
                    if (adapter.Pixel(code, glyphY, glyphX))
                        canvas.DrawRect(x + glyphX * scale, y + glyphY * scale, scale, scale, paint);
            }
            else
                Text(text[index].ToString(), x, y, textMode || pc98 is not null ? SKColors.White : Palette[3]);
        }
    }

    internal void Button(string text, Rectangle rect, bool focused)
    {
        paint.Style = SKPaintStyle.Fill;
        paint.Color = focused ? new SKColor(40, 100, 100) : new SKColor(32, 32, 32);
        canvas.DrawRect(rect.X, rect.Y, rect.Width, rect.Height, paint);
        Text(text, rect.X + 6, rect.Y + 4);
    }

    internal void Picture(string name)
    {
        if (pc98 is not null && name == "PICDRA")
        {
            pc98.Title(canvas, 0);
            return;
        }
        if (pictures.TryGetValue(name, out var picture))
            canvas.DrawImage(picture, new SKRect(0, 0, ViewWidth, 400), new SKSamplingOptions(SKFilterMode.Nearest));
    }

    internal void Surface(IReadOnlyList<byte> codes, int animationPhase)
    {
        if (pc98 is not null)
        {
            pc98.DrawSurface(canvas, codes, pc98.SurfaceAnimation, Pc98Mark, Pc98MarkOffset);
            return;
        }
        for (var row = 0; row < Ultima2EndingFrame.ViewHeight; row++)
        for (var col = 0; col < Ultima2EndingFrame.ViewWidth; col++)
        {
            var x = col * 32;
            var y = row * 32;
            var index = (codes[row * Ultima2EndingFrame.ViewWidth + col] & 0x7E) / 2;
            var tile = index switch
            {
                WaterTileIndex => waterFrames[animationPhase % waterFrames.Length],
                FieldTileIndex => fieldFrames[animationPhase % fieldFrames.Length],
                _ => tiles[index]
            };
            canvas.DrawImage(tile,
                new SKRect(x, y, x + 32, y + 32), new SKSamplingOptions(SKFilterMode.Nearest));
        }
    }

    /// <summary>Changes the DOS view that has just been drawn as an effect of the original does.</summary>
    internal void ApplyEffect(Ultima2EffectPicture picture, (int X, int Y) offset)
    {
        const int markWidth = Ultima2DosModule.SurfaceTileSize * 2;
        switch (picture)
        {
            case Ultima2EffectPicture.Inverted:
                Invert(0, 0, ViewWidth, ViewHeight, (_, _) => 3);
                break;
            case Ultima2EffectPicture.Cleared:
                paint.Style = SKPaintStyle.Fill;
                paint.Color = Palette[0];
                canvas.DrawRect(0, 0, ViewWidth, ViewHeight, paint);
                break;
            case Ultima2EffectPicture.HitMark when hitMark is not null:
                Invert((Ultima2SurfaceView.CenterColumn + offset.X) * markWidth,
                    (Ultima2SurfaceView.CenterRow + offset.Y) * markWidth, markWidth, markWidth,
                    (x, y) => hitMark[y / 2 * Ultima2DosModule.SurfaceTileSize + x / 2]);
                break;
        }
    }

    // The original combines the palette indices in screen memory by exclusive or.
    private void Invert(int left, int top, int width, int height, Func<int, int, int> mask)
    {
        canvas.Flush();
        var pixels = MemoryMarshal.Cast<byte, uint>(bitmap.GetPixelSpan());
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            ref var pixel = ref pixels[(top + y) * Width + left + x];
            var index = Array.IndexOf(PalettePixels, pixel);
            if (index >= 0)
                pixel = PalettePixels[index ^ mask(x, y)];
        }
        bitmap.NotifyPixelsChanged();
    }

    internal Ultima2Pc98SurfaceAnimation? Pc98SurfaceAnimation => pc98?.SurfaceAnimation;
    internal Ultima2Pc98Mark Pc98Mark { get; set; }
    internal (int X, int Y) Pc98MarkOffset { get; set; }
    internal void Pc98Frame(bool commands = false) => pc98?.Frame(canvas, commands);
    internal void Pc98Invert() => Ultima2Pc98Canvas.InvertGraphics(canvas);
    /// <summary>Whether the text cells and small pictures drawn next go onto an inverted screen.</summary>
    internal bool Pc98Inverted
    {
        set
        {
            if (pc98 is not null)
                pc98.Inverted = value;
        }
    }
    internal void Pc98Origin() => pc98?.Origin(canvas);
    internal void Pc98Death() => pc98?.Death(canvas);
    internal void Pc98Title(int frame) => pc98?.Title(canvas, frame);
    internal void Pc98CreditsBars() => pc98?.CreditsBars(canvas);
    internal void Pc98Ending(int page) => pc98?.Ending(canvas, page);
    internal void Pc98EndingReveal(Ultima2Pc98EndingSequence ending) =>
        pc98?.EndingReveal(canvas, ending.RevealedRows(0), ending.RevealedRows(1), ending.RevealedRows(2));
    internal void Pc98CollapseMessage() => pc98?.CollapseMessage(canvas);
    internal void Pc98BlackCells(ReadOnlySpan<int> cells) => pc98?.BlackCells(canvas, cells);

    internal void Map(Ultima2DosMap map)
    {
        paint.Color = Palette[3];
        paint.Style = SKPaintStyle.Fill;
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            // Each bit is one pixel of the DOS four-by-two tile pattern, top row first.
            var pattern = map.Cell(x, y) switch
            {
                0x00 => 0x00,
                0x10 or >= 0x78 and < 0xF0 => 0xFF,
                0x0C => 0xAA,
                0x08 => 0x82,
                0x04 => 0x0A,
                0x70 => 0x55,
                _ => 0x66
            };
            for (var index = 0; index < 8; index++)
                if ((pattern & (1 << index)) != 0)
                    canvas.DrawRect(32 + x * 8 + index % 4 * 2, 32 + y * 4 + index / 4 * 2, 2, 2, paint);
        }
    }

    internal void Starfield(IReadOnlyList<(int X, int Y)> pixels)
    {
        paint.Style = SKPaintStyle.Fill;
        paint.Color = Palette[3];
        foreach (var (x, y) in pixels)
            canvas.DrawRect(32 + x * 2, 32 + y * 2, 2, 2, paint);
    }

    internal TimeSpan InteriorRedrawInterval(Ultima2DosStart snapshot, Ultima2InteriorState interior)
    {
        if (pc98 is not null)
            return pc98.InteriorRedrawInterval(snapshot, interior);
        if (interiorGeometry is { } geometry)
        {
            Ultima2InteriorPixels.Draw(geometry, monsters, snapshot.Map, snapshot.Position, interior, out var interval);
            return interval;
        }
        return TimeSpan.FromMilliseconds(interior.LightTurns == 0 ? 53.88 : 208.71);
    }

    internal void Interior(Ultima2DosStart snapshot, Ultima2InteriorState interior, Ultima2Pc98Flash flash = Ultima2Pc98Flash.None)
    {
        if (pc98 is not null)
        {
            pc98.Interior(canvas, snapshot, interior, flash);
            return;
        }
        if (interior.LightTurns == 0)
            return;
        if (interiorGeometry is { } geometry)
        {
            var pixels = Ultima2InteriorPixels.Draw(geometry, monsters, snapshot.Map, snapshot.Position, interior);
            using var image = Image(pixels, Ultima2DosInteriorGeometry.Width, Ultima2DosInteriorGeometry.Height);
            canvas.DrawImage(image, new SKRect(32, 32, 544, 288), new SKSamplingOptions(SKFilterMode.Nearest));
            return;
        }
        var (dx, dy) = interior.Facing switch
        {
            Ultima2InteriorDirection.East => (1, 0),
            Ultima2InteriorDirection.South => (0, 1),
            Ultima2InteriorDirection.West => (-1, 0),
            _ => (0, -1)
        };
        var (x, y) = snapshot.Position;

        byte Cell(int distance, int side)
        {
            var cx = x + dx * distance - dy * side;
            var cy = y + dy * distance + dx * side;
            return (uint)cx < snapshot.Map.Width && (uint)cy < snapshot.Map.Height
                ? snapshot.Map.Cell(cx, cy, interior.Floor) : (byte)0x80;
        }

        // Earlier modules do not have the imported line endpoint tables.
        var distanceLimit = 7;
        for (var distance = 1; distance <= distanceLimit; distance++)
        {
            var near = Recess(distance - 1);
            var far = Recess(distance);
            if ((Cell(distance - 1, -1) & 0x80) != 0)
            {
                Line(near.Left, near.Top, far.Left, far.Top);
                Line(near.Left, near.Bottom, far.Left, far.Bottom);
                Line(far.Left, far.Top, far.Left, far.Bottom);
            }
            if ((Cell(distance - 1, 1) & 0x80) != 0)
            {
                Line(near.Right, near.Top, far.Right, far.Top);
                Line(near.Right, near.Bottom, far.Right, far.Bottom);
                Line(far.Right, far.Top, far.Right, far.Bottom);
            }
            var cell = Cell(distance, 0);
            if ((cell & 0x80) != 0)
            {
                Outline(far);
                if ((cell & 0x40) != 0)
                    Outline(new SKRect(far.MidX - far.Width / 4, far.Top + far.Height / 3,
                        far.MidX + far.Width / 4, far.Bottom));
                break;
            }
            if ((cell & 0x40) != 0)
                Outline(new SKRect(far.MidX - far.Width / 5, far.MidY + far.Height / 4,
                    far.MidX + far.Width / 5, far.Bottom));
            if ((cell & 0x30) != 0)
            {
                var bottom = (cell & 0x20) != 0 ? far.Bottom : far.MidY;
                var top = (cell & 0x10) != 0 ? far.Top : far.MidY;
                Line(far.MidX - 12, top, far.MidX - 12, bottom);
                Line(far.MidX + 12, top, far.MidX + 12, bottom);
                for (var rung = 0; rung < 4; rung++)
                    Line(far.MidX - 12, top + (bottom - top) * rung / 4,
                        far.MidX + 12, top + (bottom - top) * rung / 4);
            }
            if ((cell & 7) != 0)
            {
                foreach (var point in monsters.Points(cell & 7, distance))
                {
                    // Monster art uses four-pixel CGA blocks in the 256x128 interior field.
                    var left = 64 + point.X * 8;
                    var top = 32 + point.Y * 8;
                    var (first, second) = point.ColorPattern switch
                    {
                        0 => (3, 3), 1 => (0, 1), 2 => (2, 0), 3 => (3, 0), 4 => (0, 3), _ => (0, 0)
                    };
                    paint.Style = SKPaintStyle.Fill;
                    for (var pixel = 0; pixel < 4; pixel++)
                    {
                        paint.Color = Palette[pixel % 2 == 0 ? first : second];
                        canvas.DrawRect(left + pixel * 2, top, 2, 8, paint);
                    }
                }
            }
        }
        // The ladder and chest on the player's own square are visible too.
        var own = Cell(0, 0);
        if ((own & 0x10) != 0)
            DrawOwnLadder(32, 160);
        if ((own & 0x20) != 0)
            DrawOwnLadder(160, 288);
        if ((own & 0x40) != 0)
            Outline(new SKRect(260, 260, 380, 300));

        void DrawOwnLadder(float top, float bottom)
        {
            const int left = 272;
            const int right = 368;
            Line(left, top, left, bottom);
            Line(right, top, right, bottom);
            for (var rung = 0; rung <= 4; rung++)
            {
                var row = top + (bottom - top) * rung / 4;
                Line(left, row, right, row);
            }
        }

        static SKRect Recess(int depth)
        {
            var halfWidth = 256f / (depth + 1);
            var halfHeight = 128f / (depth + 1);
            return new(320 - halfWidth, 160 - halfHeight, 320 + halfWidth, 160 + halfHeight);
        }
    }

    private void Outline(SKRect rect)
    {
        Line(rect.Left, rect.Top, rect.Right, rect.Top);
        Line(rect.Right, rect.Top, rect.Right, rect.Bottom);
        Line(rect.Right, rect.Bottom, rect.Left, rect.Bottom);
        Line(rect.Left, rect.Bottom, rect.Left, rect.Top);
    }

    private void Line(float x1, float y1, float x2, float y2)
    {
        paint.Color = Palette[3];
        paint.StrokeWidth = 2;
        canvas.DrawLine(x1, y1, x2, y2, paint);
    }

    private static SKImage Image(ReadOnlySpan<byte> pixels, int width, int height)
    {
        using var source = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        var colors = new SKColor[pixels.Length];
        for (var index = 0; index < colors.Length; index++)
            colors[index] = Palette[pixels[index]];
        source.Pixels = colors;
        return SKImage.FromBitmap(source);
    }

    private static SKImage[] AnimatedFrames(byte[] pixels, int rowsPerStep)
    {
        var size = Ultima2DosModule.SurfaceTileSize;
        var frames = new SKImage[size / rowsPerStep];
        for (var phase = 0; phase < frames.Length; phase++)
            frames[phase] = Image(RotateTileRows(pixels, phase * rowsPerStep), size, size);
        return frames;
    }

    internal static byte[] RotateTileRows(ReadOnlySpan<byte> pixels, int rows)
    {
        var offset = rows * Ultima2DosModule.SurfaceTileSize;
        var result = new byte[pixels.Length];
        pixels[offset..].CopyTo(result);
        pixels[..offset].CopyTo(result.AsSpan(pixels.Length - offset));
        return result;
    }

    public void Dispose()
    {
        pc98?.Dispose();
        foreach (var tile in tiles)
            tile.Dispose();
        foreach (var frame in waterFrames.Concat(fieldFrames))
            frame.Dispose();
        foreach (var picture in pictures.Values)
            picture.Dispose();
        font.Dispose();
        typeface.Dispose();
        paint.Dispose();
        canvas.Dispose();
        bitmap.Dispose();
        texture.Dispose();
    }
}
