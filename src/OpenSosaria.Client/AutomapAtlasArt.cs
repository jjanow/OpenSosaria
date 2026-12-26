using Microsoft.Xna.Framework;
using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>Akalabeth's land, from the middle one of the nine squares that the Apple II draws, at half its size.</summary>
internal sealed class AkalabethAutomapArt(Apple2OverworldArt? art) : AutomapArt
{
    private const int Middle = 4;
    internal override int TileSize => StartupTextView.TileSize / 2;

    private protected override uint[] Draw(int look, int picture)
    {
        var tile = new uint[TileSize * TileSize];
        Array.Fill(tile, Pack(SKColors.Black));
        if (picture == (int)AkalabethOverworldTile.OpenGround || art is null)
        {
            // Open ground is black in the game. A dot shows that it was seen.
            tile[TileSize * TileSize / 2 + TileSize / 2] = Pack(SKColors.Gray);
            if (art is null)
                DrawSimply(tile, picture);
            return tile;
        }
        var pixels = new Color[Apple2HighResolution.Width * Apple2OverworldArt.Rows];
        Apple2HighResolution.Decode(art.Terrain(Middle, picture), pixels);
        var square = StartupTextView.TileBounds(1, 1);
        for (var y = 0; y < TileSize; y++)
            for (var x = 0; x < TileSize; x++)
            {
                // A row of the screen is shown twice, and a dot of the picture is two wide.
                var at = (square.Y / 2 + y) * Apple2HighResolution.Width + square.X + 2 * x;
                var (left, right) = (pixels[at], pixels[at + 1]);
                tile[y * TileSize + x] = (left.R + left.G + left.B >= right.R + right.G + right.B ? left : right).PackedValue;
            }
        return tile;
    }

    /// <summary>A module without the pictures has none in the game either, so each kind is a plain square.</summary>
    private void DrawSimply(uint[] tile, int picture)
    {
        SKColor[] colors = [new(32, 54, 49), new(150, 110, 80), new(90, 140, 160), new(90, 160, 220), new(150, 110, 200), new(230, 190, 90)];
        for (var y = 8; y < TileSize - 8; y++)
            tile.AsSpan(y * TileSize + 8, TileSize - 16).Fill(Pack(colors[picture]));
    }
}

/// <summary>Ultima I's land and places, with the tiles of the DOS or the Vitesse edition.</summary>
internal sealed class Ultima1AutomapArt(Ultima1DosArt art) : AutomapArt
{
    internal override int TileSize => 16;

    private protected override uint[] Draw(int look, int picture)
    {
        var isPlace = look != 0;
        if (art.Iigs is { Surface: { } surface, Settlement: { } cells })
        {
            var tile = isPlace ? Ultima1IigsTiles.SettlementCell(picture) : Ultima1IigsTiles.SurfaceTile(picture);
            if (tile >= 0)
                return Cut(isPlace ? cells : surface, tile);
        }
        return Cut(isPlace ? art.Settlement : art.Overworld, picture);
    }

    /// <summary>A frame of an atlas, whose dots are drawn larger where its tiles are smaller.</summary>
    private uint[] Cut(Ultima1IndexedArt atlas, int frame)
    {
        var tile = new uint[TileSize * TileSize];
        if (frame >= atlas.Frames * atlas.Height / atlas.Width)
            return tile;
        for (var i = 0; i < tile.Length; i++)
        {
            var (x, y) = (i % TileSize * atlas.Width / TileSize, i / TileSize * atlas.Width / TileSize);
            var color = atlas.Pixels.Span[(frame * atlas.Width + y) * atlas.Width + x];
            tile[i] = Pack(atlas.Palette is { } palette ? new SKColor(palette[color] | 0xFF000000) : Ultima1Canvas.Ega(color));
        }
        return tile;
    }
}

/// <summary>Ultima II's worlds and places, with the tiles of the Sierra DOS or the PC-9801 edition.</summary>
internal sealed class Ultima2AutomapArt(Ultima2DosModule module, Ultima2Pc98Art? pc98) : AutomapArt
{
    private const int CoastShift = 8;
    private readonly IReadOnlyList<byte[]> dos = module.SurfaceTiles();
    internal override int TileSize => pc98 is null ? Ultima2DosModule.SurfaceTileSize : Ultima2Pc98Art.TileSize;

    private protected override int Picture(Automap map, AutomapPlace place, int x, int y)
    {
        if (pc98 is null)
            return map[place, x, y]!.Value / 2;
        // A shore that has not been seen yet is not told by the water beside it.
        var cell = Ultima2Pc98SurfaceTiles.MapCell((across, down) => map[place, x + across, y + down] ?? -1);
        return cell.Ground | cell.Coast << CoastShift;
    }

    private protected override uint[] Draw(int look, int picture)
    {
        if (pc98 is null)
            return [.. dos[picture].Select(color => Pack(Ultima2Canvas.PaletteColor(color)))];
        var bank = look switch { 1 or 2 => 1, > 2 => 2, _ => 0 };
        var pixels = (byte[])pc98.Tile(picture & (1 << CoastShift) - 1, bank).Pixels.Clone();
        if (picture >> CoastShift is not 0 and var coast)
            Ultima2Pc98Canvas.Composite(pixels, pc98.Tile(coast));
        return [.. pixels.Select(color => Pack(Ultima2Pc98Canvas.PaletteColor(color)))];
    }
}
