using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

internal sealed partial class Ultima1Canvas : IDisposable
{
    internal const int Width = 1008;
    internal const int Height = 664;
    private const int SurfacePlayerFrame = 10;
    internal static readonly SKColor Ink = new(239, 234, 216);
    internal static readonly SKColor Muted = new(174, 183, 176);
    internal static readonly SKColor Brass = new(232, 189, 109);
    internal static readonly SKColor Panel = new(28, 40, 43);
    private static readonly SKColor Background = new(18, 27, 30);
    private static readonly SKColor Border = new(65, 78, 79);
    private static readonly SKColor[] EgaPalette =
    [
        new(0, 0, 0), new(0, 0, 170), new(0, 170, 0), new(0, 170, 170),
        new(170, 0, 0), new(170, 0, 170), new(170, 85, 0), new(170, 170, 170),
        new(85, 85, 85), new(85, 85, 255), new(85, 255, 85), new(85, 255, 255),
        new(255, 85, 85), new(255, 85, 255), new(255, 255, 85), new(255, 255, 255)
    ];
    internal static SKColor Ega(int index) => EgaPalette[index];
    private static readonly SKColor[] CgaSprites =
        [SKColors.Transparent, new(85, 255, 255), new(255, 85, 255), SKColors.White];

    private readonly Texture2D texture;
    private readonly SKBitmap bitmap = new(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
    private readonly SKCanvas canvas;
    private readonly SKTypeface sans = SKTypeface.FromFamilyName("sans-serif");
    private readonly SKTypeface serif = SKTypeface.FromFamilyName("serif");
    private readonly SKPaint paint = new() { IsAntialias = true };
    private readonly SKFont body;
    private readonly SKFont heading;
    private readonly SKImage castle;
    private readonly SKImage overworld;
    private readonly SKImage settlement;
    private readonly SKImage chamber;
    private readonly SKImage ending;
    private readonly SKImage? ships;
    private readonly SKImage? fighters;
    private readonly SKImage? planet;
    private readonly SKImage? star;
    private readonly SKImage? station;
    private readonly SKImage? iigsPublisher;
    private readonly SKImage? iigsTitle;
    private readonly SKImage? iigsCredits;
    private readonly SKImage? iigsSurface;
    private readonly SKImage? iigsSurfaceMasked;
    private readonly SKImage? iigsCells;
    private readonly SKImage? iigsFlight;
    private readonly IReadOnlyList<(int Width, int Height)>? iigsFlightSizes;
    private readonly SKImage? iigsDeath;

    internal Ultima1Canvas(GraphicsDevice device, Ultima1DosArt art)
    {
        texture = new(device, Width, Height);
        canvas = new(bitmap);
        body = new(sans, 16);
        heading = new(serif, 36);
        castle = LoadArt(art.Castle);
        overworld = LoadArt(art.Overworld);
        settlement = LoadArt(art.Settlement);
        chamber = LoadArt(art.Chamber);
        ending = LoadArt(art.Ending);
        if (art.Iigs is { } iigs)
        {
            iigsPublisher = LoadArt(iigs.Publisher);
            iigsTitle = LoadArt(iigs.Title);
            iigsCredits = LoadArt(iigs.Credits);
            if (iigs.Surface is { } tiles)
            {
                iigsSurface = LoadArt(tiles);
                iigsSurfaceMasked = LoadArt(tiles, transparent: Ultima1IigsTiles.TransparentIndex);
            }
            if (iigs.Settlement is { } cells)
                iigsCells = LoadArt(cells);
            if (iigs.Flight is { } flightSprites)
            {
                iigsFlight = LoadArt(flightSprites.Cells, transparent: Ultima1IigsFlight.TransparentIndex);
                iigsFlightSizes = flightSprites.Sizes;
            }
            LoadIigsAnimations(iigs);
            if (iigs.Death is { } death)
                iigsDeath = LoadArt(death);
            iigsDungeon = iigs.Dungeon;
        }
        if (art.Flight is { } flight)
        {
            ships = LoadArt(flight.Ships, CgaSprites);
            fighters = LoadArt(flight.Fighters, CgaSprites);
            var dos = art.Iigs is null;
            planet = LoadArt(flight.Planet, dos ? EgaShapePalette(Ultima1DosFlightArt.EgaPlanetColors) : CgaSprites);
            star = LoadArt(flight.Star, dos ? EgaShapePalette(Ultima1DosFlightArt.EgaStarColors) : CgaSprites);
            station = LoadArt(flight.Station, dos ? EgaShapePalette(Ultima1DosFlightArt.EgaStationColors) : CgaSprites);
        }
    }

    internal void Clear() => canvas.Clear(Background);

    internal void Commit() => texture.SetData(bitmap.Bytes);

    internal void Draw(SpriteBatch batch) => batch.Draw(texture, Vector2.Zero, Color.White);

    internal void Text(string text, int x, int baseline, SKColor? color = null, bool title = false)
    {
        paint.Color = color ?? Ink;
        float left = x;
        foreach (var (run, font) in Runs(text, title ? heading : body))
        {
            canvas.DrawText(run, left, baseline, SKTextAlign.Left, font, paint);
            left += font.MeasureText(run);
        }
    }

    internal int Measure(string text) =>
        (int)Math.Ceiling(Runs(text, body).Sum(part => part.Font.MeasureText(part.Run)));

    // Skia draws missing glyphs as boxes, so symbols such as arrows use a system font that has them.
    private readonly Dictionary<(SKFont Font, int Codepoint), SKFont> fallbacks = [];

    private IEnumerable<(string Run, SKFont Font)> Runs(string text, SKFont font)
    {
        var start = 0;
        SKFont? current = null;
        for (var index = 0; index < text.Length; index += char.IsSurrogatePair(text, index) ? 2 : 1)
        {
            var next = FontFor(char.ConvertToUtf32(text, index), font);
            if (current is not null && next != current)
            {
                yield return (text[start..index], current);
                start = index;
            }
            current = next;
        }
        if (current is not null)
            yield return (text[start..], current);
    }

    private SKFont FontFor(int codepoint, SKFont font)
    {
        if (codepoint < 128 || font.Typeface.ContainsGlyph(codepoint))
            return font;
        if (!fallbacks.TryGetValue((font, codepoint), out var fallback))
        {
            using var typeface = SKFontManager.Default.MatchCharacter(font.Typeface.FamilyName, codepoint);
            fallback = typeface is null ? font : fallbacks.Values.FirstOrDefault(known =>
                known.Size == font.Size && known.Typeface.FamilyName == typeface.FamilyName) ??
                new SKFont(SKTypeface.FromFamilyName(typeface.FamilyName), font.Size);
            fallbacks.Add((font, codepoint), fallback);
        }
        return fallback;
    }

    internal void Fill(Rectangle bounds, SKColor color)
    {
        paint.Color = color;
        canvas.DrawRect(Bounds(bounds), paint);
    }

    internal void Line(float x1, float y1, float x2, float y2, SKColor color)
    {
        paint.Color = color;
        canvas.DrawLine(x1, y1, x2, y2, paint);
    }

    internal void Disc(Point center, float radius, SKColor color)
    {
        paint.Color = color;
        canvas.DrawCircle(center.X, center.Y, radius, paint);
    }

    internal void Frame(Rectangle bounds, SKColor color)
    {
        Fill(bounds, Border);
        bounds.Inflate(-1, -1);
        Fill(bounds, color);
    }

    internal void Button(Rectangle bounds, string label, bool focused, bool enabled, string? shortcut = null)
    {
        Frame(bounds, focused ? new SKColor(74, 66, 43) : Panel);
        if (focused)
            Fill(new(bounds.X, bounds.Y, 3, bounds.Height), Brass);
        var x = bounds.X + 10;
        if (shortcut is not null)
        {
            Text(shortcut, x, bounds.Center.Y + 5, Brass);
            x += Math.Max(22, Measure(shortcut) + 8);
        }
        Text(label, x, bounds.Center.Y + 5, enabled ? Ink : Muted);
    }

    internal void AttractArt(Ultima1StartupStage stage, Rectangle bounds)
    {
        var image = stage switch
        {
            Ultima1StartupStage.Copyright or Ultima1StartupStage.Publisher => iigsPublisher,
            Ultima1StartupStage.Credits => iigsCredits,
            _ => iigsTitle ?? castle
        };
        if (image is not null)
            canvas.DrawImage(image, Bounds(bounds), new SKSamplingOptions(SKFilterMode.Nearest));
    }

    internal int EndingHeight => ending.Height;

    internal void Ending(Rectangle bounds) =>
        canvas.DrawImage(ending, Bounds(bounds), new SKSamplingOptions(SKFilterMode.Nearest));

    /// <summary>Draws the Vitesse death picture at twice its size, centred on black in the map area.</summary>
    internal bool IigsDeath(Rectangle bounds)
    {
        if (iigsDeath is null)
            return false;
        Fill(bounds, SKColors.Black);
        const int scale = 2;
        var (width, height) = (iigsDeath.Width * scale, iigsDeath.Height * scale);
        canvas.DrawImage(iigsDeath, Bounds(new Rectangle(bounds.Center.X - width / 2, bounds.Center.Y - height / 2,
            width, height)), new SKSamplingOptions(SKFilterMode.Nearest));
        return true;
    }

    internal void ChamberTile(int frame, Rectangle bounds)
    {
        if (frame == Ultima1MondainEncounter.PlayerFrame)
            DrawTile(overworld, SurfacePlayerFrame, bounds);
        else if (frame > 0)
            DrawTile(chamber, frame - 1, bounds);
    }

    internal void Tile(ushort frame, Rectangle bounds, bool indoors, int waterShift = 0)
    {
        if (indoors || frame != Ultima1DosSurfaceAnimation.WaterFrame || waterShift == 0)
        {
            DrawTile(indoors ? settlement : overworld, frame, bounds);
            return;
        }
        // The water tile scrolls down: its last rows wrap to the top.
        var size = overworld.Width;
        var scale = (float)bounds.Height / size;
        var split = bounds.Top + (int)Math.Round(waterShift * scale);
        DrawTileRows(size - waterShift, size, new(bounds.Left, bounds.Top, bounds.Width, split - bounds.Top));
        DrawTileRows(0, size - waterShift, new(bounds.Left, split, bounds.Width, bounds.Bottom - split));

        void DrawTileRows(int from, int to, Rectangle target) => canvas.DrawImage(overworld,
            new SKRect(0, from, size, to), Bounds(target), new SKSamplingOptions(SKFilterMode.Nearest));
    }

    /// <summary>Draws EGA colour indices scaled to the bounds with nearest-neighbour sampling.</summary>
    internal void EgaPixels(ReadOnlySpan<byte> pixels, int width, int height, Rectangle bounds)
    {
        using var source = new SKBitmap(width, height);
        var colours = new SKColor[pixels.Length];
        for (var i = 0; i < colours.Length; i++)
            colours[i] = EgaPalette[pixels[i] & 15];
        source.Pixels = colours;
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, Bounds(bounds), new SKSamplingOptions(SKFilterMode.Nearest));
    }

    internal bool HasIigsMap => iigsSurface is not null && iigsCells is not null;

    internal void IigsSurfaceTile(int frame, Rectangle bounds, bool masked) =>
        DrawTile(masked ? iigsSurfaceMasked! : iigsSurface!, frame, bounds);

    internal void IigsCell(int cell, Rectangle bounds) => DrawTile(iigsCells!, cell, bounds);

    internal void FlightShip(Ultima1SpaceVessel vessel, Point origin, int scale, bool flame = false)
    {
        if (!DrawIigsFlight(Ultima1IigsFlight.Ship(vessel.Ship, vessel.Heading, flame), ships!.Width,
            Ultima1DosFlightArt.SpriteHeight, origin, scale))
            DrawAtlasFrame(ships!, Ultima1DosFlightArt.ShipFrame(vessel), Ultima1DosFlightArt.SpriteHeight, origin, scale);
    }

    internal void FlightTarget(Ultima1SpaceTarget target, Point origin, int scale)
    {
        if (!DrawIigsFlight(Ultima1IigsFlight.Target(target.Appearance), fighters!.Width,
            Ultima1DosFlightArt.SpriteHeight, origin, scale))
            DrawAtlasFrame(fighters!, Ultima1DosFlightArt.FighterFrame(target), Ultima1DosFlightArt.SpriteHeight, origin, scale);
    }

    internal void FlightPlanet(Point origin, int scale)
    {
        if (!DrawIigsFlight(Ultima1IigsFlight.Planet, planet!.Width, planet.Height, origin, scale))
            DrawFlightLandmark(planet, origin, scale);
    }

    internal void FlightStar(Point origin, int scale, int phase = 0)
    {
        if (!DrawIigsAnimated(iigsStarPulse, phase, Ultima1IigsFlight.Star, star!.Width, star.Height, origin, scale) &&
            !DrawIigsFlight(Ultima1IigsFlight.Star, star.Width, star.Height, origin, scale))
            DrawFlightLandmark(star, origin, scale);
    }

    internal void FlightStation(Point origin, int scale, bool lit = false)
    {
        if (!DrawIigsAnimated(iigsStationLights, lit ? 1 : 0, Ultima1IigsFlight.Station, station!.Width, station.Height,
                origin, scale) &&
            !DrawIigsFlight(Ultima1IigsFlight.Station, station.Width, station.Height, origin, scale))
            DrawFlightLandmark(station, origin, scale);
    }

    // Vitesse centres each sprite on its object, so the sprite is centred on the DOS sprite's box.
    private bool DrawIigsFlight(int sprite, int dosWidth, int dosHeight, Point origin, int scale)
    {
        if (iigsFlight is null)
            return false;
        var (width, height) = iigsFlightSizes![sprite];
        var cell = Ultima1IigsTiles.FlightCellHeight;
        var x = origin.X + (dosWidth - width) * scale / 2;
        var y = origin.Y + (dosHeight - height) * scale / 2;
        canvas.DrawImage(iigsFlight, new SKRect(0, sprite * cell, width, sprite * cell + height),
            Bounds(new Rectangle(x, y, width * scale, height * scale)), new SKSamplingOptions(SKFilterMode.Nearest));
        return true;
    }

    private void DrawFlightLandmark(SKImage image, Point origin, int scale) =>
        DrawAtlasFrame(image, 0, image.Height, origin, scale);

    private void DrawAtlasFrame(SKImage image, int frame, int height, Point origin, int scale) =>
        canvas.DrawImage(image, new SKRect(0, frame * height, image.Width, (frame + 1) * height),
            Bounds(new Rectangle(origin.X, origin.Y, image.Width * scale, height * scale)),
            new SKSamplingOptions(SKFilterMode.Nearest));

    private void DrawTile(SKImage atlas, int frame, Rectangle bounds)
    {
        var size = atlas.Width;
        if (frame >= atlas.Height / size)
            return;
        canvas.DrawImage(atlas, new SKRect(0, frame * size, size, (frame + 1) * size),
            Bounds(bounds), new SKSamplingOptions(SKFilterMode.Nearest));
    }

    internal IEnumerable<string> Wrap(IEnumerable<string> lines, int width)
    {
        foreach (var block in lines)
        foreach (var line in block.Replace("\r", "").Split('\n'))
        {
            var remaining = line.Trim();
            while (Measure(remaining) > width)
            {
                var end = remaining.Length - 1;
                while (end > 1 && Measure(remaining[..end]) > width)
                    end--;
                var space = remaining.LastIndexOf(' ', end);
                if (space > 0)
                    end = space;
                yield return remaining[..end].TrimEnd();
                remaining = remaining[end..].TrimStart();
            }
            yield return remaining;
        }
    }

    public void Dispose()
    {
        iigsDeath?.Dispose();
        DisposeIigsAnimations();
        iigsFlight?.Dispose();
        iigsCells?.Dispose();
        iigsSurfaceMasked?.Dispose();
        iigsSurface?.Dispose();
        iigsCredits?.Dispose();
        iigsTitle?.Dispose();
        iigsPublisher?.Dispose();
        station?.Dispose();
        star?.Dispose();
        planet?.Dispose();
        fighters?.Dispose();
        ships?.Dispose();
        ending.Dispose();
        chamber.Dispose();
        settlement.Dispose();
        overworld.Dispose();
        castle.Dispose();
        dosCellFont?.Dispose();
        heading.Dispose();
        body.Dispose();
        paint.Dispose();
        serif.Dispose();
        sans.Dispose();
        canvas.Dispose();
        bitmap.Dispose();
        texture.Dispose();
    }

    private static SKImage LoadArt(Ultima1IndexedArt art, SKColor[]? palette = null, int transparent = -1)
    {
        palette ??= art.Palette is { } rgb
            ? rgb.Select(color => new SKColor(color | 0xff00_0000)).ToArray()
            : EgaPalette;
        if (transparent >= 0)
        {
            palette = (SKColor[])palette.Clone();
            palette[transparent] = SKColors.Transparent;
        }
        using var source = new SKBitmap(art.Width, art.Height * art.Frames);
        source.Pixels = art.Pixels.Span.ToArray().Select(pixel => palette[pixel]).ToArray();
        return SKImage.FromBitmap(source);
    }

    private static SKRect Bounds(Rectangle rectangle) =>
        new(rectangle.Left, rectangle.Top, rectangle.Right, rectangle.Bottom);
}
