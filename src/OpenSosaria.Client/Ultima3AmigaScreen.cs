using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The 320 by 200 screen of the Amiga edition: sixteen colours from four bit planes. Text is drawn in an ink, a
/// pattern of eight pixels for each plane. See docs/re/ultima3/amiga-screen.md.
/// </summary>
internal sealed class Ultima3AmigaScreen(Ultima3AmigaArt art, Func<byte> random)
    : Ultima3Screen([], new Ultima3AmigaTiles(art.Tiles, random))
{
    /// <summary>Yellow over orange, the ink of nearly everything the game writes.</summary>
    internal const uint GoldInk = 0x0FF0FFFF;
    internal const uint GreenInk = 0x0000FF00, YellowInk = 0xFF00FFFF;
    private const int Planes = 4;
    private const byte LeftCap = 0x10, RightCap = 0x11;
    /// <summary>Rows of the party program: the Amiga's window and foot are a row below the DOS edition's.</summary>
    private const int BarRow = 10, FootRow = 23, RowShift = 1;
    private const byte Yellow = 11;
    private readonly byte[] font = [.. art.Font];
    private readonly byte[] picture = new byte[Width * Height];

    internal override IReadOnlyList<(byte Red, byte Green, byte Blue)> Palette { get; } =
        [.. art.Palette.Select(color => (Widen(color >> 8), Widen(color >> 4), Widen(color)))];
    internal override int ViewTop => 12;
    protected override byte Highest => 15;
    internal uint Ink { get; set; } = GoldInk;

    /// <summary>A colour whose every pixel is in the ink, one bit a plane.</summary>
    internal static byte ColorOf(uint ink)
    {
        byte color = 0;
        for (var plane = 0; plane < Planes; plane++)
            color |= (byte)((ink >> 8 * plane & 1) << plane);
        return color;
    }

    /// <summary>The ends of a gap in the frame have pictures of their own; elsewhere they are characters.</summary>
    internal override void Character(int column, int row, byte character) => Glyph(column, row, character switch
    {
        LeftCap => 0x1D,
        RightCap => 0x1F,
        0x1E => 0,
        _ => character % Ultima3AmigaArt.CharacterCount
    });

    internal void Glyph(int column, int row, int number)
    {
        for (var y = 0; y < CellSize; y++)
        for (var x = 0; x < CellSize; x++)
        {
            var lit = (font[number * CellSize + y] >> 7 - x & 1) != 0;
            Set(column * CellSize + x, row * CellSize + y, lit ? ColorOf(Ink >> 7 - x) : (byte)0);
        }
    }

    /// <summary>Moves the text pointer's picture down by a row and the last to the top.</summary>
    internal void TurnPointer()
    {
        var last = font[CellSize - 1];
        font.AsSpan(0, CellSize - 1).CopyTo(font.AsSpan(1));
        font[0] = last;
    }

    internal void Cap(int column, int row, bool right)
    {
        var cap = art.Caps.AsSpan(right ? Ultima3AmigaArt.CapBytes : 0, Ultima3AmigaArt.CapBytes);
        for (var y = 0; y < CellSize; y++)
        for (var x = 0; x < CellSize; x++)
        {
            byte color = 0;
            for (var plane = 0; plane < Planes; plane++)
                color |= (byte)((cap[plane * CellSize + y] >> 7 - x & 1) << plane);
            Set(column * CellSize + x, row * CellSize + y, color);
        }
    }

    /// <summary>Writes in the frame, where the ends of the gap are the frame's own.</summary>
    internal void WriteInFrame(int column, int row, string value)
    {
        foreach (var character in value)
        {
            if (character is (char)LeftCap or (char)RightCap)
                Cap(column, row, character == RightCap);
            else
                Character(column, row, (byte)character);
            column++;
        }
    }

    internal override void DiamondCell(int column, int row) => Diamond(column, row, Yellow);

    /// <summary>A figure is drawn in the pose of its cell.</summary>
    internal override void DrawTiles(IReadOnlyList<byte> numbers, int across, int left, int top)
    {
        var tiles = (Ultima3AmigaTiles)Tiles;
        base.DrawTiles([.. numbers.Select((number, cell) => tiles.InPose(number, cell))], across, left, top);
    }

    /// <summary>The DOS edition's pattern of four colours, which the Amiga has no equal of, inverts what it touches.</summary>
    internal override void Combine(int left, int top, int width, int height, byte even, byte odd)
    {
        const int pixelsPerByte = 4;
        for (var y = top; y < top + height; y++)
        for (var x = left; x < left + width; x++)
            if (((x / pixelsPerByte % 2 == 0 ? even : odd) >> 2 * (pixelsPerByte - 1 - x % pixelsPerByte) & 3) != 0)
                Set(x, y, (byte)(Pixels[y * Width + x] ^ Highest));
    }

    /// <summary>A single tile, in its first pose.</summary>
    internal void DrawFigure(int tile, int left, int top) => base.DrawTiles([(byte)tile], 1, left, top);

    /// <summary>Copies a rectangle of a picture of the screen's size. The corners are part of it.</summary>
    internal void CopyRectangle(ReadOnlySpan<byte> source, Ultima3AmigaRectangle from, int left, int top)
    {
        for (var y = from.Top; y <= from.Bottom; y++)
        for (var x = from.Left; x <= from.Right; x++)
            Set(left + x - from.Left, top + y - from.Top, source[y * Width + x]);
    }

    /// <summary>Remembers the finished title, whose frame stays round the party program's window.</summary>
    internal void KeepPicture() => Pixels.CopyTo(picture);
    internal ReadOnlySpan<byte> Title => picture;

    /// <summary>
    /// The party program's cells. Its menus are the DOS edition's, in the Amiga's window: the frame is the title
    /// picture's, with a bar of it across.
    /// </summary>
    internal override void Write(Ultima3TextScreen text)
    {
        for (var row = 0; row < Ultima3TextScreen.Rows - RowShift; row++)
        for (var column = 0; column < Ultima3TextScreen.Columns; column++)
        {
            var target = row + RowShift;
            switch (text[row, column])
            {
                case Ultima3TextScreen.Untouched: break;
                case Ultima3TextScreen.Frame:
                    CopyCell(column, row == BarRow ? 0 : target, column, target);
                    break;
                case Ultima3TextScreen.Diamond: DiamondCell(column, target); break;
                case var character when row is BarRow or FootRow: WriteInFrame(column, target, ((char)character).ToString()); break;
                case var character: Character(column, target, (byte)character); break;
            }
        }

        void CopyCell(int fromColumn, int fromRow, int column, int row)
        {
            // The bar has no corners: its first and last cells are the sides of the frame.
            if (fromRow != row && column is 0 or Ultima3TextScreen.Columns - 1)
                fromRow = row;
            CopyRectangle(picture, new(fromColumn * CellSize, fromRow * CellSize, fromColumn * CellSize + CellSize - 1,
                fromRow * CellSize + CellSize - 1), column * CellSize, row * CellSize);
        }
    }

    private static byte Widen(int digit) => (byte)((digit & 15) * 17);
}

/// <summary>A rectangle of the screen with both its corners in it.</summary>
internal readonly record struct Ultima3AmigaRectangle(int Left, int Top, int Right, int Bottom);

/// <summary>
/// The Amiga's tiles, kept in planes because the program animates them there. Each cell of the view has a pose and
/// changes it after a random number of passes.
/// </summary>
internal sealed class Ultima3AmigaTiles : Ultima3Tiles
{
    private const int Planes = 4, PlaneBytes = Size * 2, RowBytes = 2, TileLength = Size * Size;
    private const int Cells = 121, FirstFigure = 16, LastFigure = 31, SecondPoses = 48;
    private const int Water = 0, ForceField = 32, Lava = 33, MoonGate = 34;
    private const int EveryOther = 2, FirstLavaStep = 7;
    /// <summary>Flags: pixels of two rows change places. The mask picks the pixels, the leftmost in the highest bit.</summary>
    private static readonly (int Tile, int First, int Second, ushort Mask, int Steps)[] flags =
        [(7, 0, 2, 0x0030, 3), (6, 2, 4, 0x0300, 2), (11, 1, 3, 0x00C0, 1), (15, 1, 3, 0x00C0, 1)];
    /// <summary>
    /// The lights of the floor panel run round by a pixel. The program starts them a plane early, so the highest plane
    /// of the tile before it moves and the panel's own highest plane does not.
    /// </summary>
    private static readonly int[] panels = [31, 79];
    private readonly byte[] planes;
    private readonly Func<byte> random;
    private readonly int[] flagCounts = [.. flags.Select(flag => flag.Steps)];
    private readonly (bool Second, int Left)[] poses = new (bool, int)[Cells];
    private int waterCount = EveryOther, lavaCount = FirstLavaStep;

    internal Ultima3AmigaTiles(byte[] planes, Func<byte> random) : base(new byte[Count * TileLength])
    {
        this.planes = [.. planes];
        this.random = random;
        for (var tile = 0; tile < Count; tile++)
            Decode(tile);
        for (var cell = 0; cell < Cells; cell++)
            poses[cell] = (false, cell % 11);
    }

    /// <summary>The flags hang still when there is no wind.</summary>
    internal bool Windy { get; set; } = true;

    internal byte InPose(byte number, int cell) =>
        number is >= FirstFigure and <= LastFigure && cell < Cells && poses[cell].Second ? (byte)(number + SecondPoses) : number;

    internal override void Step()
    {
        if (Due(ref waterCount, EveryOther))
            Flow(Water);
        Flow(ForceField);
        if (Due(ref lavaCount, EveryOther))
            Flow(Lava);
        Flow(MoonGate);
        for (var index = 0; index < flags.Length; index++)
            if (Due(ref flagCounts[index], flags[index].Steps) && Windy)
                Wave(flags[index].Tile, flags[index].First, flags[index].Second, flags[index].Mask);
        foreach (var panel in panels)
            TurnLights(panel);
        for (var cell = Cells - 1; cell >= 0; cell--)
        {
            var (second, left) = poses[cell];
            const int longest = 15;
            poses[cell] = --left >= 0 ? (second, left) : (!second, random() & longest);
        }
    }

    /// <summary>Every row moves down by one and the last to the top.</summary>
    private void Flow(int tile)
    {
        for (var plane = 0; plane < Planes; plane++)
        {
            var rows = Plane(tile, plane);
            var (first, second) = (rows[^2], rows[^1]);
            rows[..^RowBytes].CopyTo(rows[RowBytes..]);
            (rows[0], rows[1]) = (first, second);
        }
        Decode(tile);
    }

    private void Wave(int tile, int first, int second, ushort mask)
    {
        for (var plane = 0; plane < Planes; plane++)
        {
            var rows = Plane(tile, plane);
            for (var part = 0; part < RowBytes; part++)
            {
                var changed = (byte)((rows[first * RowBytes + part] ^ rows[second * RowBytes + part]) & mask >> 8 * (1 - part));
                rows[first * RowBytes + part] ^= changed;
                rows[second * RowBytes + part] ^= changed;
            }
        }
        Decode(tile);
    }

    private void TurnLights(int panel)
    {
        const int firstRow = 2, rows = 2;
        for (var plane = -1; plane < Planes - 1; plane++)
        {
            var bytes = plane < 0 ? Plane(panel - 1, Planes - 1) : Plane(panel, plane);
            for (var row = firstRow; row < firstRow + rows; row++)
            {
                var pixels = bytes[row * RowBytes] << 8 | bytes[row * RowBytes + 1];
                pixels = pixels << 1 | pixels >> 15;
                (bytes[row * RowBytes], bytes[row * RowBytes + 1]) = ((byte)(pixels >> 8), (byte)pixels);
            }
        }
        Decode(panel - 1);
        Decode(panel);
    }

    private Span<byte> Plane(int tile, int plane) => planes.AsSpan((tile * Planes + plane) * PlaneBytes, PlaneBytes);

    private void Decode(int tile)
    {
        for (var pixel = 0; pixel < TileLength; pixel++)
        {
            byte color = 0;
            for (var plane = 0; plane < Planes; plane++)
                color |= (byte)((Plane(tile, plane)[pixel / 8] >> 7 - pixel % 8 & 1) << plane);
            Pixels[tile * TileLength + pixel] = color;
        }
    }
}
