using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The 320 by 200 screen of the Amiga edition: sixteen colours from four bit planes, of which the lowest is bit 0 of a
/// colour. Text is drawn in an ink, the planes that its points set. See docs/re/ultima4/amiga-screen.md.
/// </summary>
/// <param name="random">The program's generator, for what moves by chance. The rules do not use it.</param>
internal sealed class Ultima4AmigaScreen(Ultima4AmigaArt art, Func<byte> random)
{
    internal const int Width = Ultima4AmigaArt.Width, Height = Ultima4AmigaArt.ScreenRows, CellSize = 8, TileSize = 16, ViewSize = 11;
    internal const int ViewLeft = 8, ViewTop = 12, ViewPixels = ViewSize * TileSize;
    internal const byte White = 15, Red = 1, GreenPlane = 2;
    /// <summary>The frame's pieces and the moons stand one under another at the right of the dungeon's picture.</summary>
    private const int PiecesTop = 112, PiecesLeft = 248, MoonsLeft = 240;
    private const byte Horizontal = 3, Vertical = 1;
    private const int WindowLeft = 24, WindowTop = 12;
    internal const int PartialAnkh = 0x25;
    private const int WholeAnkh = 0x2F;

    private readonly byte[] pixels = new byte[Width * Height];
    private readonly byte[] font = [.. art.Font], tiles = [.. art.Tiles];
    private readonly byte[] pieces = art.Pictures["DNGP"].Pixels;
    private int waves = 3;

    internal ReadOnlySpan<byte> Pixels => pixels;
    internal byte[] Snapshot() => [.. pixels];
    internal IReadOnlyList<(byte Red, byte Green, byte Blue)> Palette { get; private set; } = Colours(art.Palette);

    internal void SetPalette(int[] colours) => Palette = Colours(colours);

    private static IReadOnlyList<(byte, byte, byte)> Colours(int[] colours)
    {
        return [.. colours.Select(colour => (Widen(colour >> 8), Widen(colour >> 4), Widen(colour)))];
        static byte Widen(int value) => (byte)((value & 15) * 17);
    }

    private Span<byte> Line(int x, int y, int width) => pixels.AsSpan(y * Width + x, width);

    internal byte this[int x, int y]
    {
        get => pixels[y * Width + x];
        set => pixels[y * Width + x] = value;
    }

    internal void Clear(int left, int top, int width, int height)
    {
        for (var y = top; y < top + height; y++)
            Line(left, y, width).Clear();
    }

    internal void Clear() => Array.Clear(pixels);
    internal void ClearView() => Clear(ViewLeft, ViewTop, ViewPixels, ViewPixels);

    internal void Toggle(int left, int top, int width, int height, byte planes)
    {
        for (var y = top; y < top + height; y++)
            foreach (ref var pixel in Line(left, y, width))
                pixel ^= planes;
    }

    internal void InvertView() => Toggle(ViewLeft, ViewTop, ViewPixels, ViewPixels, White);

    /// <summary>A block of a picture, or of a copy of the screen.</summary>
    internal void Copy(ReadOnlySpan<byte> picture, int fromX, int fromY, int width, int height, int x, int y)
    {
        for (var row = 0; row < height; row++)
            picture.Slice((fromY + row) * Width + fromX, width).CopyTo(Line(x, y + row, width));
    }

    // Text

    internal void Character(int row, int column, int number, byte ink = White) => CharacterAt(column * CellSize, row * CellSize, number, ink);

    /// <summary>A character in some planes. Its background is cleared, in all planes unless only one is written.</summary>
    internal void CharacterAt(int left, int top, int number, byte ink, byte written = White)
    {
        for (var y = 0; y < CellSize; y++)
        {
            var line = Line(left, top + y, CellSize);
            for (var x = 0; x < CellSize; x++)
                line[x] = (byte)(line[x] & ~written | ((font[number * CellSize + y] >> 7 - x & 1) != 0 ? ink : 0));
        }
    }

    /// <summary>The message window moves up a line.</summary>
    internal void Scroll()
    {
        const int left = WindowLeft * CellSize, top = WindowTop * CellSize;
        for (var y = top; y < Height - CellSize; y++)
            Line(left, y + CellSize, Width - left).CopyTo(Line(left, y, Width - left));
        Clear(left, Height - CellSize, Width - left, CellSize);
    }

    /// <summary>A character becomes the ankh with a row for each eighth won, from the top down (52c7e).</summary>
    internal void Ankh(byte eighths)
    {
        for (var row = 0; row < CellSize; row++)
            font[PartialAnkh * CellSize + row] = (eighths >> row & 1) != 0 ? font[WholeAnkh * CellSize + row] : (byte)0;
    }

    // Frame

    internal void Piece(int row, int column, int number) =>
        Copy(pieces, PiecesLeft, PiecesTop + number * CellSize, CellSize, CellSize, column * CellSize, row * CellSize);

    internal void Moon(int column, int phase) =>
        Copy(pieces, MoonsLeft, PiecesTop + phase * CellSize, CellSize, CellSize, column * CellSize, 0);

    /// <summary>The frame of the game, in the order the program draws it (53388).</summary>
    internal void Frame()
    {
        const byte topLeft = 0, bottomLeft = 2, topRight = 4, bottomRight = 5, joinLeft = 6, joinRight = 7, joinTop = 8,
            leftCap = 9, rightCap = 10;
        Clear();
        for (var column = 0; column < 40; column++)
            Piece(0, column, column switch
            {
                0 => topLeft,
                9 or 12 => leftCap,
                11 or 14 => rightCap,
                23 => joinTop,
                39 => topRight,
                _ => Horizontal
            });
        for (var row = 1; row < 25; row++)
        {
            Piece(row, 0, row == 24 ? bottomLeft : Vertical);
            Piece(row, 23, row switch { 9 or 11 => joinLeft, 24 => bottomRight, _ => Vertical });
        }
        for (var row = 1; row < 12; row++)
            Piece(row, 39, row switch { 9 => joinRight, 11 => bottomRight, _ => Vertical });
        for (var column = 1; column < 23; column++)
            Piece(24, column, column switch { 6 => leftCap, 17 => rightCap, _ => Horizontal });
        for (var column = 24; column < 39; column++)
        {
            Piece(9, column, Horizontal);
            Piece(11, column, Horizontal);
        }
    }

    internal void ClearParty()
    {
        Clear(WindowLeft * CellSize, CellSize, 15 * CellSize, 8 * CellSize);
        for (var column = WindowLeft; column < 39; column++)
            Piece(0, column, Horizontal);
    }

    // Tiles

    private Span<byte> TileRow(int tile, int row) => tiles.AsSpan((tile * TileSize + row) * TileSize, TileSize);
    internal ReadOnlySpan<byte> TilePixels(int tile) => tiles.AsSpan(tile * Ultima4AmigaArt.TilePixels, Ultima4AmigaArt.TilePixels);

    internal void Tile(int left, int top, int tile)
    {
        for (var y = 0; y < TileSize; y++)
            TileRow(tile, y).CopyTo(Line(left, top + y, TileSize));
    }

    /// <summary>A byte of the tiles as the program keeps them: eight points of one plane, the planes taking turns.</summary>
    internal byte TileByte(int offset)
    {
        const int planes = 4, rowBytes = 2 * planes;
        const int tileBytes = TileSize * rowBytes;
        var row = TileRow(offset / tileBytes, offset % tileBytes / rowBytes).Slice(offset % rowBytes / planes * CellSize, CellSize);
        var value = 0;
        foreach (var pixel in row)
            value = value << 1 | pixel >> offset % planes & 1;
        return (byte)value;
    }

    /// <summary>
    /// The tiles move on by a pass: water, fire, the fields and, unless only the first are wanted, the flags (53102, 53264, 53e5c).
    /// </summary>
    internal void Animate(bool withFlags)
    {
        const int water = 2, firstShore = 0x31, shores = 4, fire = 0x4B, fireTop = 10, fireRows = 5, wavePasses = 6;
        foreach (var tile in (ReadOnlySpan<int>)[0, 1, 2, 0x4C])
            Flow(tile);
        // The two high planes of these are what stands in the water, in white and grey.
        for (var tile = firstShore; tile < firstShore + shores; tile++)
            for (var y = 0; y < TileSize; y++)
            {
                var row = TileRow(tile, y);
                var below = TileRow(water, y);
                for (var x = 0; x < TileSize; x++)
                    row[x] = (byte)(below[x] | (row[x] >> 2) * 5);
            }
        Span<byte> kept = stackalloc byte[TileSize];
        TileRow(fire, fireTop).CopyTo(kept);
        for (var row = fireTop; row < fireTop + fireRows - 1; row++)
            TileRow(fire, row + 1).CopyTo(TileRow(fire, row));
        kept.CopyTo(TileRow(fire, fireTop + fireRows - 1));
        if (--waves == 0)
        {
            waves = wavePasses;
            for (var row = 0; row < 3; row++)
                Swap(fire, 1 + row, 7 - row);
        }
        for (var field = 0; field < FieldColours.Length; field++)
            for (var y = 0; y < TileSize; y++)
                for (var x = 0; x < TileSize; x += CellSize)
                    Noise(TileRow(FirstField + field, y).Slice(x, CellSize), random(), FieldColours[field]);
        if (!withFlags)
            return;
        foreach (var (tile, row) in (ReadOnlySpan<(int, int)>)[(10, 3), (11, 1), (14, 1), (16, 2), (18, 2), (128, 2), (129, 2), (130, 2), (131, 2)])
            if ((random() & 1) != 0)
                Swap(tile, row, row + 1);
    }

    internal const int FirstField = 0x44;
    internal static ReadOnlySpan<byte> FieldColours => [2, 3, 1, 5];

    internal static void Noise(Span<byte> points, byte bits, byte colour)
    {
        for (var x = 0; x < points.Length; x++)
            points[x] = (bits >> 7 - x & 1) != 0 ? colour : (byte)0;
    }

    private void Flow(int tile)
    {
        var whole = tiles.AsSpan(tile * Ultima4AmigaArt.TilePixels, Ultima4AmigaArt.TilePixels);
        byte[] last = [.. TileRow(tile, TileSize - 1)];
        whole[..^TileSize].CopyTo(whole[TileSize..]);
        last.CopyTo(whole);
    }

    private void Swap(int tile, int row, int other)
    {
        byte[] kept = [.. TileRow(tile, row)];
        TileRow(tile, other).CopyTo(TileRow(tile, row));
        kept.CopyTo(TileRow(tile, other));
    }
}
