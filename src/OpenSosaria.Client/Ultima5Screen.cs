using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The 320 by 200 screen of the EGA with its hidden page, one of sixteen colours a pixel, and the operations of EGA.DRV. The
/// tiles belong to it, as the driver itself moves their water, fire and flags. Other adapters change what the virtual members
/// say. See docs/re/ultima5/screen.md.
/// </summary>
internal class Ultima5Screen
{
    internal const int Width = 320, Height = 200, CellSize = 8, TileSize = 16, TilePixels = TileSize * TileSize, Tiles = 512;
    internal const int ViewLeft = CellSize, ViewTop = CellSize;
    private const int Shown = 0, HiddenPage = 1;

    private readonly byte[][] pages = [new byte[Width * Height], new byte[Width * Height]];
    private readonly byte[] tiles, freshTiles;
    private int page;
    private byte colour;

    /// <param name="tiles">512 tiles of 16 by 16 colours. Copied, as the animation changes them.</param>
    internal Ultima5Screen(byte[] tiles) => (this.tiles, freshTiles) = ([.. tiles], tiles);

    internal ReadOnlySpan<byte> Pixels => pages[Shown];
    internal ReadOnlySpan<byte> Hidden => pages[HiddenPage];
    internal ReadOnlySpan<byte> TileSet => tiles;

    internal void SetPage(int number, ReadOnlySpan<byte> pixels) => pixels.CopyTo(pages[number]);

    // What another adapter does in another way

    internal virtual IReadOnlyList<(byte Red, byte Green, byte Blue)> Colours => Palette;
    protected virtual byte White => 15;
    protected virtual byte ColourMask => 15;

    internal static IReadOnlyList<(byte Red, byte Green, byte Blue)> Palette { get; } =
    [
        (0, 0, 0), (0, 0, 0xAA), (0, 0xAA, 0), (0, 0xAA, 0xAA), (0xAA, 0, 0), (0xAA, 0, 0xAA), (0xAA, 0x55, 0), (0xAA, 0xAA, 0xAA),
        (0x55, 0x55, 0x55), (0x55, 0x55, 0xFF), (0x55, 0xFF, 0x55), (0x55, 0xFF, 0xFF), (0xFF, 0x55, 0x55), (0xFF, 0x55, 0xFF),
        (0xFF, 0xFF, 0x55), (0xFF, 0xFF, 0xFF)
    ];

    // Text and the view

    /// <summary>A character (operation 5d).</summary>
    /// <param name="font">128 characters of eight rows, a bit a pixel.</param>
    internal void Draw(Ultima5CharacterEvent character, ReadOnlySpan<byte> font)
    {
        for (var row = 0; row < CellSize; row++)
        {
            int bits = font[character.Code * CellSize + row];
            if (row == CellSize - 1 && character.Style.HasFlag(Ultima5Style.Underlined))
                bits = 0xFF;
            if (character.Style.HasFlag(Ultima5Style.Inverse))
                bits = ~bits;
            for (var column = 0; column < CellSize; column++)
                Set(pages[page], character.Column * CellSize + column, character.Row * CellSize + row,
                    (byte)(((bits & 0x80 >> column) != 0 ? character.Colour : character.Ground) & ColourMask));
        }
    }

    internal void Draw(Ultima5ViewEvent view)
    {
        for (var cell = 0; cell < view.Cells.Length; cell++)
        {
            var (row, column) = Math.DivRem(cell, Ultima5ViewEvent.Size);
            var tile = view.Cells[cell];
            if (tile == Ultima5ViewEvent.Hidden)
                continue;
            if (tile >= Ultima5ViewEvent.Rising)
                DrawGate(row, column, tile & 0xFF, isInFight: tile >= Ultima5ViewEvent.RisingIndoors);
            else
                DrawTile(row, column, tile);
        }
    }

    /// <summary>The show under the title begins its rows of tiles half a tile lower.</summary>
    internal bool IsInShow { get; set; }
    private int TilesTop => IsInShow ? ViewTop + CellSize : ViewTop;

    internal void DrawTile(int row, int column, int tile) => DrawTile(row, column, tiles.AsSpan(tile * TilePixels, TilePixels));

    private void DrawTile(int row, int column, ReadOnlySpan<byte> pixels)
    {
        for (var y = 0; y < TileSize; y++)
            pixels.Slice(y * TileSize, TileSize).CopyTo(pages[page].AsSpan(
                (TilesTop + row * TileSize + y) * Width + ViewLeft + column * TileSize));
    }

    /// <summary>A moongate that has come out of the ground by a number of rows (operation 60 with a carry).</summary>
    private void DrawGate(int row, int column, int height, bool isInFight)
    {
        const int grass = 0x05, floor = 0x44, gate = 0xDC;
        Span<byte> pixels = stackalloc byte[TilePixels];
        tiles.AsSpan((isInFight ? floor : grass) * TilePixels, TilePixels).CopyTo(pixels);
        tiles.AsSpan(gate * TilePixels, height * TileSize).CopyTo(pixels[((TileSize - height) * TileSize)..]);
        DrawTile(row, column, pixels);
    }

    // Lines, areas and pages

    /// <summary>One of the driver's operations with the program's numbers. Pictures and what takes time have methods of their own.</summary>
    internal void Draw(Ultima5DrawEvent drawing)
    {
        var numbers = drawing.Numbers;
        switch (drawing.Operation)
        {
            case Ultima5Drawing.Page: page = numbers[0]; break;
            case Ultima5Drawing.Colour: colour = (byte)(numbers[0] & ColourMask); break;
            case Ultima5Drawing.CopyArea: CopyArea(numbers[0], numbers[1], numbers[2], numbers[3], numbers[4]); break;
            case Ultima5Drawing.CopyPage: pages[numbers[0]].CopyTo(pages[numbers[1]], 0); break;
            case Ultima5Drawing.Scroll: Scroll(numbers[0], numbers[1], numbers[2], numbers[3], (short)numbers[4]); break;
            case Ultima5Drawing.Point: Set(pages[page], numbers[0], numbers[1], colour); break;
            case Ultima5Drawing.Line: DrawLine(numbers[0], numbers[1], numbers[2], numbers[3]); break;
            // In a dungeon's doorway some rows come with their ends the wrong way round.
            case Ultima5Drawing.Row: Fill(Math.Min(numbers[0], numbers[2]), numbers[1], Math.Max(numbers[0], numbers[2]), numbers[1], colour); break;
            case Ultima5Drawing.Column: Fill(numbers[0], numbers[1], numbers[0], numbers[2], colour); break;
            case Ultima5Drawing.Area when numbers[4] != 0: Invert(numbers[0], numbers[1], numbers[2], numbers[3]); break;
            case Ultima5Drawing.Area: Fill(numbers[0], numbers[1], numbers[2], numbers[3], colour); break;
            case Ultima5Drawing.Tile: DrawTile(numbers[0] >> 8, numbers[0] & 0xFF, numbers[1]); break;
            case Ultima5Drawing.Flow when numbers is [var height, var column, var row, not 0]: DrawGate(row, column, height, isInFight: false); break;
            case Ultima5Drawing.Flow: Flow(); break;
            case Ultima5Drawing.Flames when numbers[0] == 0: MoveFlames(); break;
            case Ultima5Drawing.Effect when numbers[0] == 2: SetClock(numbers[1], numbers[2]); break;
            case Ultima5Drawing.Effect when numbers[0] == 3: RecolourPlants(); break;
            case Ultima5Drawing.ReleaseTiles: freshTiles.CopyTo(tiles, 0); break;
            case Ultima5Drawing.Effect when numbers[0] == 4: RecolourTiles(); break;
            case Ultima5Drawing.Effect: ChangeLadders(areJoined: numbers[0] == 0); break;
            default: throw new ArgumentException($"{drawing.Operation} is not drawn at once.");
        }
    }

    private static void Set(byte[] pixels, int x, int y, byte colour)
    {
        if (x is >= 0 and < Width && y is >= 0 and < Height)
            pixels[y * Width + x] = colour;
    }

    private void Fill(int left, int top, int right, int bottom, byte colour)
    {
        for (var y = top; y <= bottom; y++)
            pages[page].AsSpan(y * Width + left, right - left + 1).Fill(colour);
    }

    private void Invert(int left, int top, int right, int bottom)
    {
        for (var y = top; y <= bottom; y++)
            for (var x = left; x <= right; x++)
                pages[page][y * Width + x] ^= colour;
    }

    /// <summary>The page that slanting lines are drawn on. The EGA draws them on the shown one only.</summary>
    protected virtual int LinePage(int page) => Shown;

    private void DrawLine(int fromX, int fromY, int toX, int toY)
    {
        int stepX = Math.Sign(toX - fromX), stepY = Math.Sign(toY - fromY);
        int longSide = Math.Abs(toX - fromX), shortSide = Math.Abs(toY - fromY);
        var isSteep = longSide < shortSide;
        if (isSteep)
            (longSide, shortSide) = (shortSide, longSide);
        var error = 2 * shortSide - longSide;
        for (var i = 0; i <= longSide; i++)
        {
            Set(pages[LinePage(page)], fromX, fromY, colour);
            var isDiagonal = error >= 0;
            if (isDiagonal || !isSteep)
                fromX += stepX;
            if (isDiagonal || isSteep)
                fromY += stepY;
            error += 2 * (isDiagonal ? shortSide - longSide : shortSide);
        }
    }

    private void CopyArea(int left, int top, int right, int bottom, int from)
    {
        for (var y = top; y <= bottom; y++)
            pages[from].AsSpan(y * Width + left, right - left + 1).CopyTo(pages[1 - from].AsSpan(y * Width + left));
    }

    /// <summary>
    /// Rows move up or down in a rectangle, and what they leave is black. A rectangle that starts where the messages do always moves
    /// the messages up by a line, whatever the numbers say.
    /// The driver loads all planes from the brightest one there, except in the first column: only black and white are left.
    /// </summary>
    protected virtual void Scroll(int left, int top, int right, int bottom, int rows)
    {
        const int messagesLeft = 192, messagesTop = 88, bright = 8;
        if (left == messagesLeft)
        {
            for (var y = messagesTop; y < Height; y++)
                for (var x = messagesLeft; x < Width; x++)
                {
                    var colour = y + CellSize < Height ? pages[page][(y + CellSize) * Width + x] : (byte)0;
                    pages[page][y * Width + x] = x < messagesLeft + CellSize ? colour : (colour & bright) != 0 ? White : (byte)0;
                }
        }
        else
            MoveRows(left, top, right, bottom, rows);
    }

    protected void MoveRows(int left, int top, int right, int bottom, int rows)
    {
        var pixels = pages[page];
        int count = bottom - top + 1 - Math.Abs(rows), length = right - left + 1;
        for (var i = 0; i < count; i++)
        {
            var from = rows < 0 ? top - rows + i : bottom - rows - i;
            pixels.AsSpan(from * Width + left, length).CopyTo(pixels.AsSpan((from + rows) * Width + left));
        }
        if (rows < 0)
            Fill(left, bottom + rows + 1, right, bottom, 0);
        else
            Fill(left, top, right, top + rows - 1, 0);
    }

    // Pictures

    /// <summary>
    /// A picture in colour (operations 4b and 63). It starts at a whole byte of the display's memory. With a mask it lets the ground through. The driver mirrors by whole bytes and
    /// then moves by a pixel to the left, and it leaves out the last row of one that reaches the bottom of the screen.
    /// </summary>
    internal void DrawPicture(Ultima5Picture picture, int x, int y, bool isMirrored, bool isUpsideDown)
    {
        var target = pages[page];
        x &= -PictureAlignment;
        int top = Math.Max(y, 0), bottom = Math.Min(y + picture.Height, Height - 1);
        var skipped = isUpsideDown ? y + picture.Height - bottom : top - y;
        for (var step = 0; step < bottom - top; step++)
        {
            var source = skipped + step;
            // Upside down it stands a row lower.
            var line = (isUpsideDown ? bottom - step : top + step) * Width + x;
            for (var i = 0; i < picture.Width; i++)
            {
                var from = source * picture.Width + i;
                var value = picture.Pixels[from];
                var isFree = picture.Mask is { } mask && mask[from] != 0;
                if (!isMirrored)
                {
                    if (picture.Mask is null ? i < WidthOf(picture, page == Shown) : !isFree)
                        target[line + i] = value;
                }
                else if (!isFree)
                    PutMirrored(ref target[line + picture.Width - 2 - i], value, picture.Mask is null && i != picture.Width - 1);
                else if (ShowsThroughMask(i))
                    target[line + picture.Width - 2 - i] |= value;
            }
        }
    }

    /// <summary>The number of pixels that share a byte's place, and so where a picture can start.</summary>
    protected virtual int PictureAlignment => 8;
    /// <summary>How much of a row without a mask is drawn. On the shown page the EGA copies whole bytes.</summary>
    protected virtual int WidthOf(Ultima5Picture picture, bool isShown) => isShown ? picture.Width : picture.Drawn;
    /// <summary>A pixel of a mirrored picture. The EGA adds the colours of one without a mask to the ground's.</summary>
    protected virtual void PutMirrored(ref byte target, byte value, bool isPlain) => target = (byte)(isPlain ? target | value : value);

    /// <summary>Whether a mirrored picture's column adds its colour to the ground where the mask leaves it free.</summary>
    protected virtual bool ShowsThroughMask(int column) => false;

    /// <summary>The page that pictures of one colour are drawn on. The EGA draws them on the hidden one only.</summary>
    protected virtual int BitsPage(int page) => HiddenPage;

    /// <summary>A picture of one colour, in white (operation 4e).</summary>
    internal void DrawBits(Ultima5Picture picture, int x, int y)
    {
        for (var i = 0; i < picture.Pixels.Length; i++)
            if (picture.Pixels[i] != 0)
                Set(pages[BitsPage(page)], x + i % picture.Width, y + i / picture.Width, White);
    }

    // What the program lets appear bit by bit

    /// <summary>The order in which the pixels of an area appear (operation 66): a shift register, then the first pixel.</summary>
    internal static IEnumerable<int> DissolveOrder(int count)
    {
        ReadOnlySpan<ushort> allTaps = [3, 6, 0x0C, 0x14, 0x30, 0x60, 0xB8, 0x110, 0x240, 0x500, 0xCA0, 0x1B00, 0x3500, 0x6000, 0xB400];
        var bits = 0;
        for (var rest = count - 1; rest != 0; rest >>= 1)
            bits++;
        return Shift(allTaps[bits - 2], count);

        static IEnumerable<int> Shift(int taps, int count)
        {
            var value = 1;
            do
            {
                if (value < count)
                    yield return value;
                value = value >> 1 ^ ((value & 1) != 0 ? taps : 0);
            }
            while (value != 1);
            yield return 0;
        }
    }

    /// <summary>One pixel of the hidden page's area appears.</summary>
    internal void Reveal(int left, int top, int width, int pixel)
    {
        var place = (top + pixel / width) * Width + left + pixel % width;
        pages[Shown][place] = pages[HiddenPage][place];
    }

    /// <summary>One of the 256 steps in which a tile appears on the view.</summary>
    internal void RevealTile(int column, int row, int tile, int step)
    {
        const int taps = 0xB8;
        if (step == 1)
            tileStep = 1;
        var pixel = step == 0 ? 0 : tileStep;
        if (step != 0)
            tileStep = tileStep >> 1 ^ ((tileStep & 1) != 0 ? taps : 0);
        var (across, down) = Math.DivRem(pixel, TileSize);
        across = PixelOfStep(across);
        pages[Shown][(TilesTop + row * TileSize + down) * Width + ViewLeft + column * TileSize + across] = tiles[tile * TilePixels + down * TileSize + across];
    }

    private int tileStep = 1;
    protected virtual int PixelOfStep(int column) => column;

    // The title

    private const int FlameHeight = 49, FlamePictures = 4, FlameStride = 50;
    private int flame;

    /// <summary>The next of the flames' four pictures, which lie one below the other on the hidden page (operation 69).</summary>
    internal void MoveFlames()
    {
        const int top = 65;
        pages[HiddenPage].AsSpan(flame * FlameStride * Width, FlameHeight * Width).CopyTo(pages[Shown].AsSpan(top * Width));
        flame = (flame + 1) % FlamePictures;
    }

    /// <summary>
    /// Words are burnt into the flames (operation 69 with a carry): the flames appear dot by dot around the words, and then in them. After
    /// each picture of the flames it gives a number that falls from 400: the driver crackles when a random number of nine bits is below it.
    /// Whoever stops early leaves the flames whole on the hidden page, as the driver does after a key.
    /// </summary>
    internal IEnumerable<int> BurnIn(Ultima5Picture words)
    {
        const int width = 288, dotsPerPicture = 128, loudest = 400, fall = 3;
        var flames = pages[HiddenPage].ToArray();
        pages[HiddenPage].AsSpan().Clear();
        try
        {
            foreach (var sparesWords in (bool[])[true, false])
            {
                int dots = 0, crackle = loudest;
                foreach (var dot in DissolveOrder(width * FlameHeight))
                {
                    if (!sparesWords || words.Pixels[dot / width * words.Width + dot % width] == 0)
                        for (var picture = 0; picture < FlamePictures; picture++)
                        {
                            var place = (dot / width + picture * FlameStride) * Width + FlamesLeft + dot % width;
                            pages[HiddenPage][place] = flames[place];
                        }
                    if (++dots % dotsPerPicture != 0)
                        continue;
                    MoveFlames();
                    yield return crackle -= fall;
                }
            }
        }
        finally
        {
            flames.CopyTo(pages[HiddenPage], 0);
        }
    }

    protected virtual int FlamesLeft => 16;

    /// <summary>
    /// The driver's list for <see cref="SpinLine"/> without its mistake: in one line it names a row twice, first where another row belongs that it leaves out.
    /// </summary>
    internal static byte[] MendTurns(byte[] turns)
    {
        const int heading = 4;
        const byte endOfGroup = 0xFF;
        for (var place = 1; place + heading <= turns.Length; place += heading + turns[place + 3])
        {
            var order = turns.AsSpan(place + heading, Math.Min(turns[place + 3], turns.Length - place - heading));
            for (byte row = 0; row < turns[place + 2]; row++)
            {
                if (order.Contains(row))
                    continue;
                for (var i = 0; i < order.Length; i++)
                    if (order[i] != endOfGroup && order[(i + 1)..].Contains(order[i]))
                    {
                        order[i] = row;
                        break;
                    }
            }
        }
        return turns;
    }

    /// <summary>
    /// A line of the logo while it turns (operation 6f). The driver lists for each line where it comes from and goes to, its height, and in
    /// which order its rows leave as it closes: groups that end with FF.
    /// </summary>
    /// <param name="turns">The driver's list.</param>
    /// <param name="frame">0 to 6 open the line and 7 to 12 close it again.</param>
    internal void SpinLine(ReadOnlySpan<byte> turns, int line, int frame)
    {
        const byte endOfGroup = 0xFF;
        const int heading = 4, opened = 6;
        var place = 1;
        for (var i = 0; i < line; i++)
            place += heading + turns[place + 3];
        int source = turns[place], top = turns[place + 1], height = turns[place + 2];
        var order = turns.Slice(place + heading, turns[place + 3]);
        // The groups after the first few are the rows that show: one group fewer for each picture between this one and the open line.
        // The driver's own list, before MendTurns, names one row twice and leaves another out: the first is gone early when the line closes, the other never shows.
        Span<bool> isShown = stackalloc bool[height], isGone = stackalloc bool[height];
        var groups = Math.Abs(opened - frame);
        foreach (var row in order)
            if (row == endOfGroup)
                groups--;
            else if (groups >= 0)
                isGone[row] = true;
            else
                isShown[row] = frame < opened || !isGone[row];
        var gone = 0;
        foreach (var row in isShown)
            gone += row ? 0 : 1;
        // Every other line hangs upside down from the row below its place.
        var isTurned = line % 2 != 0;
        var target = isTurned ? top + height : top;
        for (var i = 0; i < gone / 2; i++)
            Put(-1);
        for (var row = 0; row < height; row++)
            if (isShown[row])
                Put(source + row);
        for (var i = 0; i < (gone + 1) / 2; i++)
            Put(-1);

        void Put(int from)
        {
            for (var x = 0; x < Width; x++)
            {
                ref var pixel = ref pages[Shown][target * Width + x];
                pixel = LogoPixel(pixel, from < 0 ? (byte)0 : pages[HiddenPage][from * Width + x]);
            }
            target += isTurned ? -1 : 1;
        }
    }

    /// <summary>The logo's lines are light blue. The EGA writes two planes only, both from the first one of the hidden page.</summary>
    protected virtual byte LogoPixel(byte ground, byte logo) => (byte)(ground & 0b0110 | ((logo & 1) != 0 ? 0b1001 : 0));

    // The tiles move

    protected Span<byte> Tile(int tile) => tiles.AsSpan(tile * TilePixels, TilePixels);

    /// <summary>
    /// Water flows, fields flicker, and fire and flags change at random (operation 60). The driver has a generator of its own for it.
    /// </summary>
    private void Flow()
    {
        const int deepWater = 0x01, shallows = 0x02, coastalWater = 0x03, waterfall = 0x8F, coasts = 0x60, coastMasks = 0x70;
        for (var start = 0; start < TilePixels; start += CellSize)
        {
            StirFlow();
            for (var field = 0; field < Fields; field++)
                Sprinkle(Tile(FirstField + field).Slice(start, CellSize), field);
        }
        foreach (var tile in (ReadOnlySpan<int>)[deepWater, shallows, coastalWater, waterfall])
            RollDown(Tile(tile));
        for (var i = 0; i < CoastTiles; i++)
            PourCoast(i, Tile(coasts + i), Tile(coastMasks + i), Tile(coastalWater));
        FlowBehindMasks(Tile(coastalWater));
        ShimmerFlags();
    }

    /// <summary>The four energy fields: poison, sleep, fire and electricity.</summary>
    private const int FirstField = 0x1E8, Fields = 4;
    protected const int CoastTiles = 16;

    /// <summary>The state of the driver's generator: the same steps as the program's own, from another start.</summary>
    protected ushort FlowSeed { get; private set; } = 0x7664;

    private void StirFlow()
    {
        const ushort added = 0x9248;
        FlowSeed = (ushort)((ushort.RotateRight((ushort)(FlowSeed + added), 3) ^ added) + 0x11);
    }

    /// <summary>Eight pixels of a field change at random, each field in bits of its own.</summary>
    protected virtual void Sprinkle(Span<byte> pixels, int field)
    {
        ReadOnlySpan<byte> changing = [0b1010, 0b1101, 0b1100, 0b1001];
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = (byte)(pixels[i] & ~changing[field] | ((FlowSeed & 0x80 >> i) != 0 ? changing[field] : 0));
    }

    private static void RollDown(Span<byte> tile)
    {
        Span<byte> last = stackalloc byte[TileSize];
        tile[^TileSize..].CopyTo(last);
        tile[..^TileSize].CopyTo(tile[TileSize..]);
        last.CopyTo(tile);
    }

    /// <summary>The bits of a colour that a mask tile's pixel lets change. The EGA looks at its bright bit only.</summary>
    protected virtual byte Opening(byte mask) => (byte)((mask & 8) != 0 ? 15 : 0);

    /// <summary>Puts a liquid's pixels into a tile where the mask is open.</summary>
    protected void Pour(Span<byte> tile, ReadOnlySpan<byte> mask, ReadOnlySpan<byte> liquid, bool isOpposite = false)
    {
        for (var i = 0; i < tile.Length; i++)
        {
            var open = isOpposite ? ~Opening(mask[i]) : Opening(mask[i]);
            tile[i] = (byte)(tile[i] & ~open | liquid[i] & open);
        }
    }

    protected virtual void PourCoast(int number, Span<byte> coast, ReadOnlySpan<byte> mask, ReadOnlySpan<byte> water) => Pour(coast, mask, water);
    protected virtual void PourUnderWreck(Span<byte> wreck, ReadOnlySpan<byte> mask, ReadOnlySpan<byte> water) => Pour(wreck, mask, water, isOpposite: true);

    private void FlowBehindMasks(ReadOnlySpan<byte> water)
    {
        const int hearthMask = 0x100, lava = 0x108, brazier = 0x1B4, bridges = 0x34, bridgeMasks = 0xD0, wrecks = 0xE4, frames = 4;
        PourFire(lava, hearthMask, FirstField + 3);
        PourFire(brazier, hearthMask, FirstField + 1);
        for (var i = 0; i < frames; i++)
            Pour(Tile(bridges + i), Tile(bridgeMasks + i), water);
        for (var i = 0; i < frames; i++)
            PourUnderWreck(Tile(wrecks + i), Tile(bridgeMasks + i), water);
        const int fires = 0xB0, fireMasks = 0xC0, torches = 0xBC, torchMasks = 0xCC, forge = 0xDE, forgeMask = 0xC2;
        for (var i = 0; i < frames; i++)
        {
            Flicker(fires + i, fireMasks + i, FirstField + 2);
            Flicker(torches + i, torchMasks + i, FirstField + 2);
        }
        Flicker(forge, forgeMask, FirstField + 3);
    }

    protected virtual void PourFire(int tile, int mask, int field) => Pour(Tile(tile), Tile(mask), Tile(field));

    private void Flicker(int tile, int mask, int field)
    {
        Span<byte> target = Tile(tile), masks = Tile(mask), source = Tile(field);
        for (var i = 0; i < TilePixels; i++)
            target[i] ^= (byte)(source[i] & masks[i]);
    }

    /// <summary>How many pixels to either side of a tile's middle wave with a flag.</summary>
    protected virtual int FlagReach => CellSize;

    /// <summary>Flags wave: by a bit each of the generator, one half of a row or both change places with the second row below.</summary>
    private void ShimmerFlags()
    {
        const int left = 1, right = 2, both = left | right, middle = TileSize / 2;
        ReadOnlySpan<(int Bit, int Tile, int Row, int Halves)> flags =
        [
            (0, 0x12, 0, both), (1, 0x14, 2, left), (2, 0x15, 0, both), (3, 0x3E, 0, both),
            (4, 0x121, 1, right), (5, 0x123, 1, left), (6, 0x12D, 1, right), (0, 0x12F, 1, left)
        ];
        foreach (var (bit, tile, row, halves) in flags)
        {
            if ((FlowSeed >> bit & 1) == 0)
                continue;
            int from = (halves & left) != 0 ? middle - FlagReach : middle, to = (halves & right) != 0 ? middle + FlagReach : middle;
            var pixels = Tile(tile)[(row * TileSize)..];
            for (var x = from; x < to; x++)
                (pixels[x], pixels[2 * TileSize + x]) = (pixels[2 * TileSize + x], pixels[x]);
        }
    }

    /// <summary>The hands of the clock (operation 6c, 2).</summary>
    private void SetClock(int hour, int minute)
    {
        const int clocks = 0xFA, frames = 2, hours = 12, minutesOfHour = 5;
        // Where a hand points, clockwise from the top.
        ReadOnlySpan<(int X, int Y)> ends = [(8, 2), (9, 2), (9, 2), (9, 3), (9, 4), (9, 4), (8, 4), (7, 4), (7, 4), (7, 3), (7, 2), (7, 2)];
        var hands = new[] { ends[hour % hours], ends[minute / minutesOfHour % hours] };
        for (var frame = 0; frame < frames; frame++)
        {
            foreach (var (x, y) in ends)
                ClearClock(Tile(clocks + frame)[(y * TileSize)..], x);
            foreach (var (x, y) in hands)
                Tile(clocks + frame)[y * TileSize + x] = White;
        }
    }

    /// <summary>Takes a hand's end off a row of the clock.</summary>
    protected virtual void ClearClock(Span<byte> row, int column) => row[column] &= Red;
    protected const byte Red = 4;

    /// <summary>
    /// Joins the tiles of the ladder and of the grate to the ones above them: their first row also becomes the fifteenth
    /// (operation 6c, 0). 1 puts the old row back.
    /// </summary>
    private void ChangeLadders(bool areJoined)
    {
        const int row = 14;
        for (var i = 0; i < ladders.Length; i++)
        {
            var tile = Tile(LadderTiles[i]);
            var place = tile.Slice(row * TileSize, TileSize);
            if (areJoined)
            {
                ladders[i] = [.. place];
                tile[..TileSize].CopyTo(place);
            }
            else
                ladders[i].CopyTo(place);
        }
    }

    /// <summary>Plants and coasts change green and red (operation 6c, 3), for the battlefields of dungeons. The next call changes them back.</summary>
    private void RecolourPlants()
    {
        ReadOnlySpan<(int First, int Count)> groups = [(0x05, 1), (0x1E, 2), (0x20, 7), (0x30, 8), (0x4C, 1), (0x60, 16), (0xCA, 1)];
        foreach (var (first, count) in groups)
            foreach (ref var pixel in tiles.AsSpan(first * TilePixels, count * TilePixels))
                pixel = ExchangeGreenAndRed(pixel);
    }

    protected virtual byte ExchangeGreenAndRed(byte colour) => (byte)(colour & 0b1001 | (colour & 0b0010) << 1 | (colour & 0b0100) >> 1);

    /// <summary>The tiles of the ending's scene in other colours (operation 6c, 4). They stay so.</summary>
    private void RecolourTiles()
    {
        foreach (var number in RecolouredTiles)
            foreach (ref var pixel in Tile(number))
                pixel = OtherColours[pixel];
    }

    private static ReadOnlySpan<int> RecolouredTiles =>
    [
        0x44, 0x5C, 0x5D, 0x90, 0x92, 0x94, 0x96, 0x9B, 0xAB, 0xAC, 0xAF, 0xB0, 0xB1, 0xBF, 0xDC, 0x108, 0x10E, 0x11A, 0x138, 0x139, 0x13A, 0x13B
    ];

    /// <summary>What each colour becomes in the ending.</summary>
    protected virtual ReadOnlySpan<byte> OtherColours => [0, 5, 4, 4, 2, 1, 2, 7, 8, 12, 12, 12, 10, 9, 14, 15];

    private static ReadOnlySpan<int> LadderTiles => [0xC8, 0x117];
    private readonly byte[][] ladders = [new byte[TileSize], new byte[TileSize]];
}
