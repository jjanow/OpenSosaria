using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The screen of the FM Towns: 640 by 480 pixels of 16 colours over a picture of 320 by 240 with 32,768. Colour 0 lets the picture
/// through. It has a hidden page for what the DOS edition prepares out of sight. Co-ordinates are the machine's own. See
/// docs/re/ultima5/fmtowns-screen.md.
/// </summary>
internal sealed class Ultima5TownsScreen(Ultima5TownsArt art)
{
    internal const int Width = 640, Height = 480, PictureWidth = 320, PictureHeight = 240;
    internal const int TileSize = Ultima5TownsArt.TileSize, LetterSize = Ultima5TownsArt.LetterSize;
    internal const byte Black = 0, Grey = 7, Blue = 9, Magenta = 11, White = 15;
    private const byte Dim = 136, Dark = 68, Full = 255;

    /// <summary>The machine's usual colours: the bits of a number are blue, red, green and bright.</summary>
    internal static IReadOnlyList<(byte Red, byte Green, byte Blue)> Palette { get; } =
    [
        .. Enumerable.Range(0, 8).Select(colour => Colour(colour, Dim)), (Dark, Dark, Dark), .. Enumerable.Range(1, 7).Select(colour => Colour(colour, Full))
    ];
    private static (byte, byte, byte) Colour(int bits, byte value) =>
        ((bits & 2) != 0 ? value : (byte)0, (bits & 4) != 0 ? value : (byte)0, (bits & 1) != 0 ? value : (byte)0);
    private static readonly uint[] packed = [.. Palette.Select(colour => Pack(colour.Red, colour.Green, colour.Blue))];
    private static uint Pack(int red, int green, int blue) => 0xFF000000 | (uint)(blue << 16 | green << 8 | red);

    private readonly byte[][] pages = [new byte[Width * Height], new byte[Width * Height]];
    private readonly byte[] tiles = Unpack(art.Tiles), letters = Unpack(art.Letters), runes = Unpack(art.Runes);
    private ushort[]? picture;

    /// <summary>The page that is drawn on: 0 is the one shown.</summary>
    internal int Page { get; set; }
    internal ReadOnlySpan<byte> Shown => pages[0];
    internal ReadOnlySpan<byte> Tiles => tiles;

    private static byte[] Unpack(byte[] content)
    {
        var pixels = new byte[content.Length * 2];
        for (var i = 0; i < content.Length; i++)
            (pixels[i * 2], pixels[i * 2 + 1]) = ((byte)(content[i] & 15), (byte)(content[i] >> 4));
        return pixels;
    }

    internal void Paint(Span<uint> target)
    {
        var over = pages[0];
        for (var i = 0; i < over.Length; i++)
            target[i] = packed[over[i]];
        if (picture is null)
            return;
        for (var i = 0; i < over.Length; i++)
            if (over[i] == 0)
                target[i] = Direct(picture[i / Width / 2 * PictureWidth + i % Width / 2]);
    }

    /// <summary>Five bits a colour: green, red, blue.</summary>
    internal static uint Direct(int colour)
    {
        return Pack(Wide(colour >> 5), Wide(colour >> 10), Wide(colour));
        static int Wide(int value) => (value & 31) << 3 | (value & 31) >> 2;
    }

    // Pages and the picture

    internal void Clear(int page) => pages[page].AsSpan().Clear();
    internal void ClearPicture() => picture = null;
    internal void Copy(int from, int to) => pages[from].CopyTo(pages[to], 0);
    internal void CopyArea(int from, int left, int top, int right, int bottom)
    {
        (left, top, right, bottom) = (Math.Max(left, 0), Math.Max(top, 0), Math.Min(right, Width - 1), Math.Min(bottom, Height - 1));
        for (var y = top; y <= bottom; y++)
            pages[from].AsSpan(y * Width + left, right - left + 1).CopyTo(pages[1 - from].AsSpan(y * Width + left));
    }

    /// <summary>A picture of 32,768 colours in the layer behind. One of the whole size covers what was there.</summary>
    internal void DrawBehind(Ultima5TownsPicture part, int left, int top, int height)
    {
        picture ??= new ushort[PictureWidth * PictureHeight];
        for (var y = 0; y < Math.Min(height, part.Height); y++)
            for (var x = 0; x < part.Width; x++)
                picture[(top + y) * PictureWidth + left + x] = (ushort)part.Colour(x, y);
    }

    /// <summary>Rows of a picture of 16 colours, each pixel once or as a square.</summary>
    /// <param name="exchangesPairs">Whether the two pixels of each pair change places.</param>
    internal void Draw(Ultima5TownsPicture part, int left, int top, int firstRow = 0, int rows = int.MaxValue, int scale = 1, bool exchangesPairs = false)
    {
        rows = Math.Min(rows, part.Height - firstRow);
        for (var y = 0; y < rows * scale; y++)
            for (var x = 0; x < part.Width * scale; x++)
                Set(left + x, top + y, (byte)part.Colour(exchangesPairs ? x / scale ^ 1 : x / scale, firstRow + y / scale));
    }

    // Points, lines and areas

    /// <summary>The machine's pens of one, two and three pixels.</summary>
    internal enum Pen { Fine, Square, Cross }

    internal void Set(int x, int y, byte colour)
    {
        if (x is >= 0 and < Width && y is >= 0 and < Height)
            pages[Page][y * Width + x] = colour;
    }

    internal void Fill(int left, int top, int right, int bottom, byte colour)
    {
        for (var y = Math.Max(top, 0); y <= Math.Min(bottom, Height - 1); y++)
            pages[Page].AsSpan(y * Width + Math.Max(left, 0), Math.Min(right, Width - 1) - Math.Max(left, 0) + 1).Fill(colour);
    }

    internal void Invert(int left, int top, int right, int bottom, byte colour)
    {
        for (var y = top; y <= bottom; y++)
            for (var x = left; x <= right; x++)
                pages[Page][y * Width + x] ^= colour;
    }

    internal void Line(int fromX, int fromY, int toX, int toY, byte colour, Pen pen = Pen.Fine)
    {
        var steps = Math.Max(Math.Abs(toX - fromX), Math.Abs(toY - fromY));
        for (var i = 0; i <= steps; i++)
        {
            int x = Along(fromX, toX, i), y = Along(fromY, toY, i);
            Set(x, y, colour);
            switch (pen)
            {
                case Pen.Square:
                    Set(x + 1, y, colour);
                    Set(x, y + 1, colour);
                    Set(x + 1, y + 1, colour);
                    break;
                case Pen.Cross:
                    Set(x - 1, y, colour);
                    Set(x + 1, y, colour);
                    Set(x, y - 1, colour);
                    Set(x, y + 1, colour);
                    break;
            }
        }

        // The middle between two pixels goes to the farther one.
        int Along(int from, int to, int step) => steps == 0 ? from : from + Math.Sign(to - from) * ((2 * Math.Abs(to - from) * step + steps) / (2 * steps));
    }

    /// <summary>What is within lines of a colour is filled from a point on.</summary>
    internal void Flood(int x, int y, byte colour, byte border)
    {
        var pixels = pages[Page];
        var waiting = new Stack<int>([y * Width + x]);
        while (waiting.TryPop(out var place))
        {
            if (pixels[place] == colour || pixels[place] == border)
                continue;
            pixels[place] = colour;
            var column = place % Width;
            if (column > 0)
                waiting.Push(place - 1);
            if (column < Width - 1)
                waiting.Push(place + 1);
            if (place >= Width)
                waiting.Push(place - Width);
            if (place < Width * (Height - 1))
                waiting.Push(place + Width);
        }
    }

    /// <summary>Rows move up or down, and what they leave is black.</summary>
    internal void Scroll(int left, int top, int right, int bottom, int rows)
    {
        var pixels = pages[Page];
        int count = bottom - top + 1 - Math.Abs(rows), length = right - left + 1;
        for (var i = 0; i < count; i++)
        {
            var from = rows < 0 ? top - rows + i : bottom - rows - i;
            pixels.AsSpan(from * Width + left, length).CopyTo(pixels.AsSpan((from + rows) * Width + left));
        }
        if (rows < 0)
            Fill(left, bottom + rows + 1, right, bottom, Black);
        else
            Fill(left, top, right, top + rows - 1, Black);
    }

    // Letters

    /// <summary>A character with the colours that its picture has. One without a picture leaves everything as it is.</summary>
    internal void Write(int code, int left, int top, bool isRune = false, bool isInverse = false)
    {
        const int pixels = LetterSize * LetterSize;
        var font = isRune ? runes : letters;
        if ((code + 1) * pixels > font.Length)
            return;
        for (var i = 0; i < pixels; i++)
            Set(left + i % LetterSize, top + i / LetterSize, (byte)(font[code * pixels + i] ^ (isInverse ? White : 0)));
    }

    /// <summary>
    /// A character of 8 by 16 in white over the picture. The original takes those from the machine's own memory, which is not on the
    /// disc. [?] Without them the letters of 8 by 8 stand in, at twice their height.
    /// </summary>
    internal void WriteNarrow(char letter, int left, int top, byte[]? machineLetters)
    {
        const int rows = 16, width = 8;
        for (var y = 0; y < rows; y++)
        {
            var bits = letter >= Ultima5TownsArt.RuneCount ? 0 : machineLetters is null ? art.SmallLetters[letter * width + y / 2] : machineLetters[letter * rows + y];
            for (var x = 0; x < width; x++)
                if ((bits & 0x80 >> x) != 0)
                    Set(left + x, top + y, White);
        }
    }

    // Tiles

    internal const int TilePixels = TileSize * TileSize;

    internal void DrawTile(int number, int left, int top) => DrawTile(Tile(number), left, top);

    /// <summary>The top of the gate's tile over the bottom of the ground's.</summary>
    internal void DrawGate(int height, int left, int top)
    {
        const int grass = 5, gate = 0xDC;
        Span<byte> pixels = stackalloc byte[TilePixels];
        Tile(grass).CopyTo(pixels);
        Tile(gate)[..(height * TileSize)].CopyTo(pixels[((TileSize - height) * TileSize)..]);
        DrawTile(pixels, left, top);
    }

    private void DrawTile(ReadOnlySpan<byte> pixels, int left, int top)
    {
        for (var y = 0; y < TileSize; y++)
            pixels.Slice(y * TileSize, TileSize).CopyTo(pages[Page].AsSpan((top + y) * Width + left));
    }

    internal const int PairsInTile = TilePixels / 2;

    /// <summary>Two neighbours of a tile's pixels.</summary>
    internal void ShowPairOfTile(int number, int left, int top, int pair)
    {
        var (row, column) = Math.DivRem(pair * 2, TileSize);
        Tile(number).Slice(pair * 2, 2).CopyTo(pages[0].AsSpan((top + row) * Width + left + column));
    }

    private Span<byte> Tile(int number) => tiles.AsSpan(number * TilePixels, TilePixels);

    /// <summary>
    /// One turn of what moves by itself: water, lava and fields flow down by a row, coasts and river banks take the deep water's pixels
    /// where their masks say so, flags wave, and flames flicker in colours of their own.
    /// </summary>
    internal void MoveTiles(Random random)
    {
        const int deepWater = 3, coasts = 0x60, coastMasks = 0x70, coastCount = 16, banks = 0x34, bankMasks = 0xD0, bridges = 0xE4, bankCount = 4;
        foreach (var number in (ReadOnlySpan<int>)[0x1E8, 0x1E8, 0x1E9, 0x1EA, 0x1EB, 1, 2, 3, 0x8F])
        {
            var tile = Tile(number);
            byte[] last = [.. tile[(TilePixels - TileSize)..]];
            tile[..(TilePixels - TileSize)].CopyTo(tile[TileSize..]);
            last.CopyTo(tile);
        }
        // The program goes by bytes, which are two pixels.
        var water = Tile(deepWater);
        for (var i = 0; i < coastCount; i++)
            Pour(Tile(coastMasks + i), Tile(coasts + i), default, water);
        for (var i = 0; i < bankCount; i++)
            Pour(Tile(bankMasks + i), Tile(banks + i), Tile(bridges + i), water);
        WaveFlags(random);
        Flicker(random);

        static void Pour(ReadOnlySpan<byte> mask, Span<byte> where, Span<byte> whereNot, ReadOnlySpan<byte> water)
        {
            for (var i = 0; i < TilePixels; i += 2)
            {
                var target = (mask[i] | mask[i + 1]) != 0 ? where : whereNot;
                if (!target.IsEmpty)
                    water.Slice(i, 2).CopyTo(target[i..]);
            }
        }
    }

    private void WaveFlags(Random random)
    {
        const int castle = 0x14, apart = 4;
        foreach (var number in (ReadOnlySpan<int>)[0x12, castle, 0x15, 0x3E])
        {
            if (random.Next(4) < 2)
                continue;
            // The castle's flag stands lower and takes half of the row.
            var (first, width) = number == castle ? (4, TileSize / 2) : (0, TileSize);
            var tile = Tile(number);
            for (var row = first; row < first + 2; row++)
                for (var x = 0; x < width; x++)
                {
                    ref var upper = ref tile[row * TileSize + x];
                    ref var lower = ref tile[(row + apart) * TileSize + x];
                    (upper, lower) = (lower, upper);
                }
        }
    }

    /// <summary>The bytes of the flames of candles, torches and lamps, and for each of four pictures which of the first colours they take.</summary>
    private static readonly (int Tile, int[] Places, string[] Colours)[] flames =
    [
        (0xB2, [102, 103, 104, 118, 119, 120, 134, 135, 136, 150, 151, 152], ["010010011011", "000000010010", "010010001001", "010010000000"]),
        (0xB0, [71, 72, 73, 87, 88, 89], ["101101", "100100", "001001", "000000"]),
        (0xB1, [40, 41, 42, 56, 57, 58, 72, 73, 74, 72, 73, 74], ["010010100100", "010010000000", "000000100100", "000000000000"]),
        (0xBD, [103, 104, 119, 120, 135, 136, 151, 152], ["00000000", "20202222", "02020000", "00000202"]),
        (0xBE, [84, 88, 92, 100, 104, 108], ["000000", "001001", "011011", "111111"])
    ];

    private void Flicker(Random random)
    {
        const int torch = 0xB2, brazier = 0xB3, fireplace = 0xBC, row = TileSize / 2;
        // Four pairs of pixels of the torch give the colours, and the others repeat them.
        (byte, byte)[] some = [Pair(torch, 0xBA), Pair(torch, 0xB7), Pair(torch, 0x21), Pair(torch, 0x29)];
        (byte, byte)[] colours = [.. some, some[0], some[0], some[3], some[0], some[0], some[3]];
        var picture = random.Next(4);
        foreach (var (tile, places, choices) in flames)
            for (var i = 0; i < places.Length; i++)
                SetPair(tile, places[i], colours[choices[picture][i] - '0']);

        var one = Any();
        SetPair(brazier, 0x126, one);
        SetPair(brazier, 0x136, one);
        for (var i = 0; i < 4; i++)
        {
            SetPair(brazier, 0x1A6 + i, Any());
            SetPair(brazier, 0x1B6 + i, Pair(brazier, 0x1A3 + i));
        }
        Rows(brazier, 0x163, rows: 5, length: 7);

        SetPair(fireplace, 0xC7, Any());
        SetPair(fireplace, 0xD7, Pair(fireplace, 0x126));
        Rows(fireplace, 0xE6, rows: 2, length: 5);
        Rows(fireplace, 0x146, rows: 5, length: 8);

        (byte, byte) Any() => colours[random.Next(colours.Length)];
        (byte, byte) Pair(int tile, int place) => (Tile(tile)[place * 2], Tile(tile)[place * 2 + 1]);
        void SetPair(int tile, int place, (byte, byte) pair) => (Tile(tile)[place * 2], Tile(tile)[place * 2 + 1]) = pair;
        // Each row and the one below it alike.
        void Rows(int tile, int place, int rows, int length)
        {
            for (var y = 0; y < rows; y++)
                for (var x = 0; x < length; x++)
                {
                    var pair = Any();
                    SetPair(tile, place + y * 2 * row + x, pair);
                    SetPair(tile, place + (y * 2 + 1) * row + x, pair);
                }
        }
    }
}
