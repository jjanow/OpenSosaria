using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>The Tandy 1000 in its mode of sixteen colours, with the operations of T1K.DRV. See docs/re/ultima5/screen.md.</summary>
internal sealed class Ultima5TandyScreen(byte[] tiles) : Ultima5Screen(tiles)
{
    /// <summary>Keeps the driver's mistake with fire, for comparisons with it.</summary>
    internal bool DrawsAsDriver { get; init; }

    protected override int PictureAlignment => 2;
    protected override int WidthOf(Ultima5Picture picture, bool isShown) => picture.Drawn;
    protected override void PutMirrored(ref byte target, byte value, bool isPlain) => target = value;
    protected override int BitsPage(int page) => page;
    protected override int LinePage(int page) => page;
    protected override void Scroll(int left, int top, int right, int bottom, int rows) => MoveRows(left, top, right, bottom, rows);
    /// <summary>The driver takes the two pixels of a byte in the wrong order.</summary>
    protected override int PixelOfStep(int column) => column ^ 1;

    protected override void Sprinkle(Span<byte> pixels, int field)
    {
        ReadOnlySpan<byte> colours = [0b1010, 0b1101, 0b1100, 0b1001];
        for (var i = 0; i < pixels.Length; i++)
        {
            var nibble = i < pixels.Length / 2 ? FlowSeed & 15 : FlowSeed >> 4 & 15;
            var pair = i % 4 / 2;
            pixels[i] = (byte)((PairOf(nibble + pair) >> 1 - i % 2 & 1) != 0 ? colours[field] : 0);
        }
    }

    /// <summary>
    /// The driver has a table of words, each two pairs of pixels for a number of four bits, but looks in it by bytes. So a number's
    /// two pairs are not its own bits: two neighbours of the table, which has the low bits of a word before the high ones.
    /// </summary>
    private static int PairOf(int place) => place % 2 == 0 ? place / 2 & 3 : place / 2 >> 2;

    protected override byte Opening(byte mask) => mask;
    protected override byte LogoPixel(byte ground, byte logo) => (byte)(logo & 0b1001);

    /// <summary>
    /// Coasts keep only their brown and what else is in its two bits, and the water is added. Two of them differ: one loses its first and
    /// last two rows, and one is masked as on the other adapters.
    /// </summary>
    protected override void PourCoast(int number, Span<byte> coast, ReadOnlySpan<byte> mask, ReadOnlySpan<byte> water)
    {
        const int trimmed = 10, masked = 11, rows = 2 * TileSize, brown = 0b0110;
        for (var i = 0; i < coast.Length; i++)
        {
            var kept = number == masked ? ~mask[i] : number == trimmed && (i < rows || i >= coast.Length - rows) ? 0 :
                number == trimmed ? 15 : brown;
            coast[i] = (byte)(coast[i] & kept | mask[i] & water[i]);
        }
    }

    /// <summary>Wrecks are drawn anew from the mask, with the water added.</summary>
    protected override void PourUnderWreck(Span<byte> wreck, ReadOnlySpan<byte> mask, ReadOnlySpan<byte> water)
    {
        for (var i = 0; i < wreck.Length; i++)
            wreck[i] = (byte)(mask[i] | water[i]);
    }

    /// <summary>The driver goes on for four tiles where one was meant: the three behind it gather what is behind their own numbers.</summary>
    protected override void PourFire(int tile, int mask, int field)
    {
        const int tiles = 4;
        base.PourFire(tile, mask, field);
        if (!DrawsAsDriver)
            return;
        for (var next = 1; next < tiles; next++)
        {
            Span<byte> target = Tile(tile + next), masks = Tile(mask + next), source = Tile(field + next);
            for (var i = 0; i < target.Length; i++)
                target[i] |= (byte)(source[i] & masks[i]);
        }
    }

    protected override void ClearClock(Span<byte> row, int column) => row[column] = Red;
}
