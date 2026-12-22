using System.Runtime.InteropServices;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The 320 by 200 CGA screen the DOS programs draw on, one colour index a pixel. What is drawn stays until something
/// is drawn over it, as in the card's memory. <see cref="Ultima3AmigaScreen"/> is the same for the Amiga.
/// </summary>
internal class Ultima3Screen(byte[] font, Ultima3Tiles tiles)
{
    internal const int Width = 320, Height = 200, CellSize = 8;
    private const int PixelsPerByte = 4;
    private const byte White = 3;
    private readonly byte[] pixels = new byte[Width * Height];

    internal ReadOnlySpan<byte> Pixels => pixels;
    internal Ultima3Tiles Tiles { get; } = tiles;
    /// <summary>The colours of the indices as red, green and blue bytes: CGA palette 1 at low intensity on black.</summary>
    internal virtual IReadOnlyList<(byte Red, byte Green, byte Blue)> Palette { get; } =
        [(0, 0, 0), (0, 170, 170), (170, 0, 170), (170, 170, 170)];
    /// <summary>The first row of the eleven by eleven view.</summary>
    internal virtual int ViewTop => 8;
    /// <summary>The index in which every bit is set.</summary>
    protected virtual byte Highest => White;

    internal void Clear() => Array.Clear(pixels);

    internal void Clear(int left, int top, int width, int height)
    {
        for (var row = 0; row < height; row++)
            pixels.AsSpan((top + row) * Width + left, width).Clear();
    }

    internal void Set(int x, int y, byte color) => pixels[y * Width + x] = color;

    internal virtual void Character(int column, int row, byte character) =>
        Draw(font, character % 128, CellSize, column * CellSize, row * CellSize);

    /// <summary>A cell of the patterned frame: every second pixel in colour 2.</summary>
    internal virtual void FrameCell(int column, int row)
    {
        for (var y = 0; y < CellSize; y++)
        for (var x = 0; x < CellSize; x++)
            Set(column * CellSize + x, row * CellSize + y, (byte)(x % 2 * 2));
    }

    /// <summary>The CGA colour of the font's strokes.</summary>
    private const byte TextColour = 3;

    /// <summary>A diamond seven pixels across, in the text's colour.</summary>
    internal virtual void DiamondCell(int column, int row) => Diamond(column, row, TextColour);

    protected void Diamond(int column, int row, byte color)
    {
        const int centre = 3;
        for (var y = 0; y < CellSize; y++)
        for (var x = 0; x < CellSize; x++)
            Set(column * CellSize + x, row * CellSize + y,
                Math.Abs(x - centre) + Math.Abs(y - centre) <= centre ? color : (byte)0);
    }

    internal virtual void DrawTiles(IReadOnlyList<byte> numbers, int across, int left, int top)
    {
        for (var index = 0; index < numbers.Count; index++)
            Draw(Tiles.Pixels, numbers[index] % Ultima3Tiles.Count, Ultima3Tiles.Size,
                left + index % across * Ultima3Tiles.Size, top + index / across * Ultima3Tiles.Size);
    }

    protected void Draw(byte[] pictures, int number, int size, int left, int top)
    {
        for (var y = 0; y < size; y++)
            pictures.AsSpan((number * size + y) * size, size).CopyTo(pixels.AsSpan((top + y) * Width + left));
    }

    internal void Copy(ReadOnlySpan<byte> picture) => picture.CopyTo(pixels);

    /// <summary>Copies rows of a picture of the screen's size. Columns are bytes of four pixels.</summary>
    internal void Copy(ReadOnlySpan<byte> picture, int byteColumn, int byteCount, int sourceRow, int targetRow, int rows)
    {
        var (left, width) = (byteColumn * PixelsPerByte, byteCount * PixelsPerByte);
        for (var row = 0; row < rows; row++)
            picture.Slice((sourceRow + row) * Width + left, width)
                .CopyTo(pixels.AsSpan((targetRow + row) * Width + left));
    }

    /// <summary>Puts a picture of any width on the screen.</summary>
    internal void Place(ReadOnlySpan<byte> picture, int width, int left, int top)
    {
        for (var row = 0; row * width < picture.Length; row++)
            picture.Slice(row * width, width).CopyTo(pixels.AsSpan((top + row) * Width + left));
    }

    internal void Invert(int left, int top, int width, int height)
    {
        for (var row = 0; row < height; row++)
            foreach (ref var pixel in pixels.AsSpan((top + row) * Width + left, width))
                pixel ^= Highest;
    }

    /// <summary>Changes a block by exclusive or with one byte of memory for even places across and one for odd.</summary>
    internal virtual void Combine(int left, int top, int width, int height, byte even, byte odd)
    {
        for (var y = top; y < top + height; y++)
        for (var x = left; x < left + width; x++)
        {
            var pattern = x / PixelsPerByte % 2 == 0 ? even : odd;
            pixels[y * Width + x] ^= (byte)(pattern >> 2 * (PixelsPerByte - 1 - x % PixelsPerByte) & White);
        }
    }

    /// <summary>Moves a block of character rows up by one and blanks the last.</summary>
    internal void Scroll(int column, int row, int columns, int rows)
    {
        for (var y = row * CellSize; y < (row + rows - 1) * CellSize; y++)
            pixels.AsSpan((y + CellSize) * Width + column * CellSize, columns * CellSize)
                .CopyTo(pixels.AsSpan(y * Width + column * CellSize));
        Clear(column * CellSize, (row + rows - 1) * CellSize, columns * CellSize, CellSize);
    }

    /// <summary>Writes the cells the startup program has drawn. The rest keep the title picture.</summary>
    internal virtual void Write(Ultima3TextScreen text)
    {
        for (var row = 0; row < Ultima3TextScreen.Rows; row++)
        for (var column = 0; column < Ultima3TextScreen.Columns; column++)
            switch (text[row, column])
            {
                case Ultima3TextScreen.Untouched: break;
                case Ultima3TextScreen.Frame: FrameCell(column, row); break;
                case Ultima3TextScreen.Diamond: DiamondCell(column, row); break;
                case var character: Character(column, row, (byte)character); break;
            }
    }
}

/// <summary>The 80 tile pictures, and the changes that the programs make to them to animate the view.</summary>
internal class Ultima3Tiles
{
    internal const int Count = 80, Size = 16;
    private const int TileLength = Size * Size;
    /// <summary>Tiles that flow downwards by a row, and after how many steps each time.</summary>
    private static readonly (int Tile, int Steps)[] flowing = [(0, 3), (33, 2), (32, 3), (34, 2)];
    /// <summary>Tiles in which two rows change places: the flags of a towne, a castle and a ship.</summary>
    private static readonly (int Tile, int Row, int Steps)[] waving = [(7, 1, 4), (6, 3, 3), (11, 2, 2)];
    private const int PoseSteps = 10;
    private readonly int[] flowCounts = [.. flowing.Select(tile => tile.Steps)];
    private readonly int[] waveCounts = [.. waving.Select(tile => tile.Steps)];
    private int poseCount = PoseSteps;

    internal Ultima3Tiles(byte[] pixels)
    {
        if (pixels.Length != Count * TileLength)
            throw new ArgumentException($"There are {Count} tiles.", nameof(pixels));
        Pixels = [.. pixels];
    }

    internal byte[] Pixels { get; }

    /// <summary>One pass of the animation, which the programs make each time they draw the view while waiting.</summary>
    internal virtual void Step()
    {
        for (var index = 0; index < flowing.Length; index++)
            if (Due(ref flowCounts[index], flowing[index].Steps))
                Flow(flowing[index].Tile);
        for (var index = 0; index < waving.Length; index++)
            if (Due(ref waveCounts[index], waving[index].Steps))
            {
                var row = waving[index].Tile * TileLength + waving[index].Row * Size;
                Exchange(row, row + Size, Size);
            }
        if (!Due(ref poseCount, PoseSteps))
            return;
        // Fifteen figures and the whirlpool have a second pose at the end of the file.
        const int figures = 16, secondFigures = 64, figureCount = 15, whirlpool = 12, secondWhirlpool = 79;
        Exchange(figures * TileLength, secondFigures * TileLength, figureCount * TileLength);
        Exchange(whirlpool * TileLength, secondWhirlpool * TileLength, TileLength);
    }

    protected static bool Due(ref int count, int steps)
    {
        if (--count > 0)
            return false;
        count = steps;
        return true;
    }

    private void Flow(int tile)
    {
        var picture = Pixels.AsSpan(tile * TileLength, TileLength);
        var last = picture[^Size..].ToArray();
        picture[..^Size].CopyTo(picture[Size..]);
        last.CopyTo(picture);
    }

    private void Exchange(int first, int second, int length)
    {
        var kept = Pixels.AsSpan(first, length).ToArray();
        Pixels.AsSpan(second, length).CopyTo(Pixels.AsSpan(first));
        kept.CopyTo(Pixels.AsSpan(second));
    }
}
