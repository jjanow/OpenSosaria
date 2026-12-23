using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The 320 by 200 screen of the EGA, one of sixteen colours a pixel, with the operations of EGA.DRV that AVATAR.EXE draws
/// with. What is drawn stays until something is drawn over it. Other adapters change what the virtual members say. See
/// docs/re/ultima4/screen.md.
/// </summary>
/// <param name="font">256 characters of 8 by 8 colours. Copied, as the ankh is drawn into it.</param>
/// <param name="tiles">256 tiles of 16 by 16 colours. Copied, as the animation changes them.</param>
internal class Ultima4Screen(byte[] font, byte[] tiles)
{
    internal const int Width = 320, Height = 200, CellSize = 8, TileSize = 16, ViewSize = 11;
    internal const int ViewLeft = CellSize, ViewTop = CellSize, ViewPixels = ViewSize * TileSize;
    private const int MessageLeft = 24 * CellSize, MessageTop = 12 * CellSize, MessageWidth = 16 * CellSize, MessageBottom = 24 * CellSize;
    private const int PartyWidth = 15 * CellSize, PartyBottom = 9 * CellSize;
    protected const byte Red = 4;

    private readonly byte[] pixels = new byte[Width * Height];
    private readonly byte[] font = [.. font], tiles = [.. tiles];

    // What another adapter does in another way

    /// <summary>The colours that the numbers of the pixels stand for.</summary>
    internal virtual IReadOnlyList<(byte Red, byte Green, byte Blue)> Colours => Palette;
    /// <summary>A picture in this adapter's colours, by the name of the EGA's file.</summary>
    internal virtual byte[] Picture(Ultima4DosModule module, string name) => module.Picture(name);
    protected virtual byte White => 15;
    /// <summary>What is turned over in each pixel of the view and of a member's row.</summary>
    protected virtual (byte View, byte Member) Inverted => (7, 7);
    /// <summary>The colours of the points of AVATAR.EXE and of TITLE.EXE, whose numbers are those of the CGA.</summary>
    protected virtual IReadOnlyList<byte> PointColours { get; } = [0, 2, 1, 7];
    protected virtual IReadOnlyList<byte> TitlePointColours { get; } = [0, 2, 4, 11];
    /// <summary>A pixel of a wall in a colour, where a second colour is cut out first.</summary>
    protected virtual byte WallPixel(byte pixel, int colour, int cut) => (byte)(cut != 0 ? 0 : pixel | PointColours[colour]);
    /// <summary>The first pixel of a tile's row by its column, which counts four pixels.</summary>
    protected virtual int TileRowLeft(int column) => column / 2 * CellSize;
    /// <summary>The rows of a picture that operation 20 adds to the screen.</summary>
    protected virtual int PictureRows => Height;
    /// <summary>The steps in which a picture opens, and the seconds that each takes: a loop of 65,536 turns, and the drawing.</summary>
    internal virtual int RevealSteps => 11;
    internal virtual double RevealTime => 0.097;
    /// <summary>The seconds of a redraw outdoors or in a towne, and of a row when the view shakes.</summary>
    internal virtual double ViewTime => 0.0375;
    internal virtual double ShakeRowTime => 0.0000643;
    /// <summary>The two rows of a tile that change places, by the first, and the pixels of them that do.</summary>
    protected virtual IReadOnlyList<(int Tile, int Row, int Left, int Width)> Flags { get; } =
        [(0x0A, 3, 0, TileSize), (0x0B, 1, 0, TileSize), (0x10, 2, 0, TileSize), (0x12, 2, 0, TileSize), (0x0E, 1, 0, TileSize)];
    /// <summary>The row of the ankh that shows an eighth.</summary>
    protected virtual int AnkhRow(int eighth) => eighth;
    /// <summary>The pixels that the dissolving title draws at a time, and whether it goes from right to left.</summary>
    internal virtual int DissolveWidth => CellSize;
    internal virtual bool DissolvesFromTheRight => false;
    /// <summary>The bits of a pixel that a mask leaves. The EGA has a bit a pixel in the first of the mask's two bytes.</summary>
    protected virtual byte MaskOf(ushort mask, int x) => (byte)((mask << x & 0x80) != 0 ? 0xFF : 0);

    internal ReadOnlySpan<byte> Pixels => pixels;

    /// <summary>The sixteen colours of the EGA as red, green and blue bytes.</summary>
    internal static readonly IReadOnlyList<(byte Red, byte Green, byte Blue)> Palette =
        [.. Enumerable.Range(0, 16).Select(colour =>
        {
            // In a mode of 200 lines the monitor shows dark yellow as brown.
            const int dark = 0xAA, light = 0x55, brown = 6;
            if (colour == brown)
                return ((byte)dark, (byte)light, (byte)0);
            var extra = (colour & 8) != 0 ? light : 0;
            return ((byte)((colour >> 2 & 1) * dark + extra), (byte)((colour >> 1 & 1) * dark + extra), (byte)((colour & 1) * dark + extra));
        })];

    protected Span<byte> Line(int x, int y, int width) => pixels.AsSpan(y * Width + x, width);

    internal void Clear(int left, int top, int width, int height)
    {
        for (var y = top; y < top + height; y++)
            Line(left, y, width).Clear();
    }

    internal void Clear() => Array.Clear(pixels);
    internal void ClearView() => Clear(ViewLeft, ViewTop, ViewPixels, ViewPixels);
    internal void ClearParty() => Clear(MessageLeft, CellSize, PartyWidth, PartyBottom - CellSize);

    private void Toggle(int left, int top, int width, int height, byte mask)
    {
        for (var y = top; y < top + height; y++)
            foreach (ref var pixel in Line(left, y, width))
                pixel ^= mask;
    }

    internal void InvertView() => Toggle(ViewLeft, ViewTop, ViewPixels, ViewPixels, Inverted.View);
    internal void InvertMember(int member) => Toggle(MessageLeft, (member + 1) * CellSize, PartyWidth, CellSize, Inverted.Member);

    internal void Character(int row, int column, byte character)
    {
        for (var y = 0; y < CellSize; y++)
            font.AsSpan((character * CellSize + y) * CellSize, CellSize).CopyTo(Line(column * CellSize, row * CellSize + y, CellSize));
    }

    /// <summary>The message window moves up a line.</summary>
    internal void Scroll()
    {
        for (var y = MessageTop; y < MessageBottom - CellSize; y++)
            Line(MessageLeft, y + CellSize, MessageWidth).CopyTo(Line(MessageLeft, y, MessageWidth));
        Clear(MessageLeft, MessageBottom - CellSize, MessageWidth, CellSize);
    }

    internal void Tile(int left, int top, byte tile)
    {
        for (var y = 0; y < TileSize; y++)
            TileRow(tile, y).CopyTo(Line(left, top + y, TileSize));
    }

    protected Span<byte> TileRow(int tile, int row) => tiles.AsSpan((tile * TileSize + row) * TileSize, TileSize);

    /// <summary>Rows of tiles from the left of the view.</summary>
    internal void View(ReadOnlySpan<byte> shown, int across = ViewSize, int top = ViewTop)
    {
        for (var i = 0; i < shown.Length; i++)
            Tile(ViewLeft + i % across * TileSize, top + i / across * TileSize, shown[i]);
    }

    /// <summary>A block of the same tile (operation 04).</summary>
    internal void TileBlock(int rows, int columns, byte tile, int top, int left)
    {
        for (var i = 0; i < rows * columns; i++)
            Tile(left + i % columns * TileSize, top + i / columns * TileSize, tile);
    }

    /// <summary>One row of a tile, as it is or with each pixel doubled (operation 02).</summary>
    /// <param name="column">Counts four pixels.</param>
    internal void TileRow(byte tile, int row, int y, int column, bool isDoubled)
    {
        var from = TileRow(tile, row);
        var to = Line(TileRowLeft(column), y, isDoubled ? TileSize * 2 : TileSize);
        for (var x = 0; x < to.Length; x++)
            to[x] = from[isDoubled ? x / 2 : x];
    }

    /// <summary>A frame two pixels wide around a cell of the view, for whose turn it is (operation 00).</summary>
    internal void Mark(int row, int column)
    {
        const int edge = 2;
        for (var y = 0; y < TileSize; y++)
        for (var x = 0; x < TileSize; x++)
            if (Math.Min(x, y) < edge || Math.Max(x, y) >= TileSize - edge)
                pixels[(ViewTop + row * TileSize + y) * Width + ViewLeft + column * TileSize + x] = White;
    }

    // Points, in the colours of the CGA
    internal virtual void Point(int y, int x, int colour) => pixels[y * Width + x] = PointColours[colour];
    /// <summary>A point that leaves the colours below it shine through.</summary>
    internal void AddPoint(int y, int x, int colour) => pixels[y * Width + x] |= PointColours[colour];
    internal void TogglePoint(int y, int x, int colour) => pixels[y * Width + x] ^= PointColours[colour];
    internal void AddTitlePoint(int y, int x, int colour) => pixels[y * Width + x] |= TitlePointColours[colour];

    /// <summary>
    /// A wall between two sloping lines, added to what is there or cut out of it (operation 24). The last column is not
    /// drawn. The original moves the upper line when the lower one's rest runs out.
    /// </summary>
    internal void Wall(int left, int right, int topLeft, int bottomLeft, int topRight, int bottomRight, int colour, int cut)
    {
        var (width, topSteps, bottomSteps) = (Math.Abs(right - left), Math.Abs(topRight - topLeft), Math.Abs(bottomRight - bottomLeft));
        var (topRest, bottomRest) = (width / 2, width / 2);
        var (x, top, bottom) = (left, topLeft, bottomLeft);
        do
        {
            for (var y = top; y <= bottom; y++)
                pixels[y * Width + x] = WallPixel(pixels[y * Width + x], colour, cut);
            x += Math.Sign(right - left);
            topRest -= topSteps;
            bottomRest -= bottomSteps;
            if (bottomRest < 0)
            {
                top += Math.Sign(topRight - topLeft);
                topRest += width;
                bottom += Math.Sign(bottomRight - bottomLeft);
                bottomRest += width;
            }
        } while (x != right);
    }

    // Pictures

    /// <summary>A picture is added to what is on the screen, which its black leaves as it is (operation 20).</summary>
    internal void AddPicture(ReadOnlySpan<byte> picture)
    {
        for (var i = 0; i < PictureRows * Width; i++)
            pixels[i] |= picture[i];
    }

    /// <summary>
    /// The view opens from the middle and shows a picture behind it (operation 22), by a column to each side in a step from 1 to
    /// <see cref="RevealSteps"/>.
    /// </summary>
    internal void Reveal(ReadOnlySpan<byte> picture, int step)
    {
        const int middle = ViewLeft + ViewPixels / 2;
        var column = ViewPixels / 2 / RevealSteps;
        for (var y = ViewTop; y < ViewTop + ViewPixels; y++)
        {
            var half = (RevealSteps - step) * column;
            Line(ViewLeft + column, y, half).CopyTo(Line(ViewLeft, y, half));
            Line(middle + (step - 1) * column, y, half).CopyTo(Line(middle + step * column, y, half));
            picture.Slice(y * Width + middle - step * column, step * 2 * column).CopyTo(Line(middle - step * column, y, step * 2 * column));
        }
    }

    /// <summary>A block of a picture. Columns and the width count eight pixels.</summary>
    internal void Copy(ReadOnlySpan<byte> picture, int width, int rows, int fromColumn, int fromRow, int column, int row)
    {
        for (var y = 0; y < rows; y++)
            picture.Slice((fromRow + y) * Width + fromColumn * CellSize, width * CellSize).CopyTo(Line(column * CellSize, row + y, width * CellSize));
    }

    /// <summary>The pixels of a step of the dissolving title, of which a mask leaves some out: those become black.</summary>
    internal void Masked(ReadOnlySpan<byte> from, ushort mask, int left, int y)
    {
        var to = Line(left, y, from.Length);
        for (var x = 0; x < from.Length; x++)
            to[x] = (byte)(from[x] & MaskOf(mask, x));
    }

    /// <summary>Draws rows of tiles into a picture instead of on the screen.</summary>
    internal void ViewInto(Span<byte> picture, ReadOnlySpan<byte> shown, int across, int top)
    {
        for (var i = 0; i < shown.Length; i++)
            for (var y = 0; y < TileSize; y++)
                TileRow(shown[i], y).CopyTo(picture[((top + i / across * TileSize + y) * Width + ViewLeft + i % across * TileSize)..]);
    }

    // Movement

    /// <summary>
    /// The view moves down or up by two rows (operations 06 and 08). The rows it leaves keep their pixels, and one row at the
    /// far end stays where it is.
    /// </summary>
    internal void Shake(bool isDown)
    {
        const int distance = 2, moved = ViewPixels - distance - 1;
        for (var i = 0; i < moved; i++)
        {
            var from = isDown ? ViewTop + moved - i : ViewTop + i + distance;
            Line(ViewLeft, from, ViewPixels).CopyTo(Line(ViewLeft, isDown ? from + distance : from - distance, ViewPixels));
        }
    }

    /// <summary>The rows of a tile move down by one and the last becomes the first (operation 2e).</summary>
    internal void Flow(byte tile)
    {
        var whole = tiles.AsSpan(tile * TileSize * TileSize, TileSize * TileSize);
        byte[] last = [.. TileRow(tile, TileSize - 1)];
        whole[..^TileSize].CopyTo(whole[TileSize..]);
        last.CopyTo(whole);
    }

    /// <summary>
    /// The flags on five tiles flap: two of their rows change places, each with an even chance (operation 30).
    /// </summary>
    internal void Flicker(Func<byte> random)
    {
        foreach (var (tile, row, left, width) in Flags)
        {
            if (random() >= 0x80)
                continue;
            for (var x = left; x < left + width; x++)
                (TileRow(tile, row)[x], TileRow(tile, row + 1)[x]) = (TileRow(tile, row + 1)[x], TileRow(tile, row)[x]);
        }
    }

    /// <summary>The tile of the camp fire.</summary>
    protected const int Fire = 0x4B;

    /// <summary>The flames of the camp fire get and lose their red by chance (operation 28).</summary>
    internal virtual void Burn(Func<byte> random)
    {
        const int firstRow = 7;
        ReadOnlySpan<ushort> flames = [0x0C00, 0x0D80, 0x1FC0, 0x1FC0, 0x0F80, 0x1FC0, 0x1240, 0x18C0];
        for (var i = 0; i < flames.Length; i++)
        {
            var right = random();
            var pattern = (random() << 8 | right) & flames[i];
            var row = TileRow(Fire, firstRow + i);
            for (var x = 0; x < TileSize; x++)
                if ((pattern << x & 0x8000) != 0)
                    row[x] ^= Red;
        }
    }

    /// <summary>
    /// Character 7 becomes the ankh of character 0 with a row for each eighth won, from the top down (operation 26).
    /// </summary>
    internal void Ankh(byte eighths)
    {
        const int partial = 7;
        for (var eighth = 0; eighth < CellSize; eighth++)
        {
            var row = AnkhRow(eighth);
            var to = font.AsSpan((partial * CellSize + row) * CellSize, CellSize);
            if ((eighths >> eighth & 1) != 0)
                font.AsSpan(row * CellSize, CellSize).CopyTo(to);
            else
                to.Clear();
        }
    }
}
