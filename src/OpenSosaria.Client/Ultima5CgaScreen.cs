using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>The CGA in its mode of four colours, with the operations of CGA.DRV. See docs/re/ultima5/screen.md.</summary>
internal sealed class Ultima5CgaScreen(byte[] tiles) : Ultima5Screen(tiles)
{
    internal override IReadOnlyList<(byte Red, byte Green, byte Blue)> Colours { get; } = [Palette[0], Palette[3], Palette[5], Palette[7]];
    protected override byte White => 3;
    protected override byte ColourMask => 3;
    protected override int PictureAlignment => 4;
    protected override int WidthOf(Ultima5Picture picture, bool isShown) => picture.Drawn / 4 * 4;
    protected override void PutMirrored(ref byte target, byte value, bool isPlain) => target = value;
    /// <summary>The driver masks the picture's own colours only in the last column of each byte.</summary>
    protected override bool ShowsThroughMask(int column) => column % 4 != 3;
    protected override int BitsPage(int page) => page;
    protected override int LinePage(int page) => page;
    protected override void Scroll(int left, int top, int right, int bottom, int rows) => MoveRows(left, top, right, bottom, rows);

    protected override void Sprinkle(Span<byte> pixels, int field)
    {
        // Poison and fire change between black and magenta, the others between black and cyan.
        var colour = field % 2 == 0 ? 2 : 1;
        // Two bits of the generator for each pixel, the low byte first. A colour uses the one that is its own.
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = (byte)(FlowSeed >> (i < 4 ? 0 : 8) + 6 - i % 4 * 2 & colour);
    }

    protected override byte Opening(byte mask) => mask;
    /// <summary>Cyan and magenta.</summary>
    protected override byte ExchangeGreenAndRed(byte colour) => (byte)(colour >> 1 | (colour & 1) << 1);
    protected override ReadOnlySpan<byte> OtherColours => [0, 2, 1, 3];
    protected override int FlagReach => 4;
    protected override int FlamesLeft => 12;
    protected override byte LogoPixel(byte ground, byte logo) => (byte)(logo & 1);

    /// <summary>The driver also blackens two pixels to the right of the upper and the lower ends.</summary>
    protected override void ClearClock(Span<byte> row, int column)
    {
        const byte face = 2;
        row[column] = face;
        // The rows above and below the middle have an end in this column, the middle one has none.
        if (column == 8)
            row[column + 2] = row[column + 3] = 0;
    }
}
