namespace OpenSosaria.Client;

/// <summary>
/// The screen of the Tandy 1000 in sixteen colours. It shows the EGA's files, with the operations of TANDY.DRV and of TITLE.EXE
/// for it. See docs/re/ultima4/screen.md, "Tandy".
/// </summary>
internal sealed class Ultima4TandyScreen(byte[] font, byte[] tiles) : Ultima4Screen(font, tiles)
{
    /// <summary>The view is turned over with its intensity, a member's row without.</summary>
    protected override (byte View, byte Member) Inverted => (15, 7);
    protected override byte WallPixel(byte pixel, int colour, int cut) => (byte)(pixel & ~PointColours[cut] | PointColours[colour]);
    /// <summary>The driver clears the other pixel of the byte, not the one it sets, so the map from above has gaps.</summary>
    internal override void Point(int y, int x, int colour)
    {
        AddPoint(y, x, colour);
        Line(x ^ 1, y, 1)[0] = 0;
    }
    protected override int TileRowLeft(int column) => column * 4;
    /// <summary>The driver stops after 192 rows.</summary>
    protected override int PictureRows => 192;

    internal override int RevealSteps => 44;
    /// <summary>There is no loop to wait. The time is that of the copying: 70 ms at first and 54 at the end, measured. This is the mean.</summary>
    internal override double RevealTime => 0.062;

    protected override IReadOnlyList<(int Tile, int Row, int Left, int Width)> Flags { get; } =
        [(0x0A, 3, 4, 4), (0x0B, 1, 8, 4), (0x10, 2, 6, 4), (0x12, 2, 6, 4), (0x0E, 1, 4, 4)];

    internal override int DissolveWidth => 4;
    /// <summary>A word of the mask covers four pixels, four bits each. Some of its bits are part of a pixel, which changes its colour.</summary>
    protected override byte MaskOf(ushort mask, int x) => (byte)(mask >> x / 2 * 8 + 4 - x % 2 * 4 & 15);
    internal override bool DissolvesFromTheRight => true;

    /// <summary>The pairs of pixels of the camp fire that gain and lose red by chance, and which of the two may.</summary>
    private static readonly (int Row, int Pair, byte Bits)[] flames =
        [(7, 2, 0x44), (8, 2, 0x44), (8, 3, 0x04), (8, 4, 0x40), (9, 1, 0x04), (9, 2, 0x44), (9, 3, 0x44), (9, 4, 0x44), (10, 1, 0x04),
            (10, 2, 0x44), (10, 3, 0x44), (10, 4, 0x44), (11, 2, 0x44), (11, 3, 0x44), (11, 4, 0x40), (12, 1, 0x04), (12, 2, 0x44),
            (12, 3, 0x44), (12, 4, 0x44), (13, 1, 0x04), (13, 3, 0x40), (13, 4, 0x04), (14, 1, 0x04), (14, 2, 0x40), (14, 4, 0x44)];

    internal override void Burn(Func<byte> random)
    {
        foreach (var (row, pair, bits) in flames)
        {
            var changed = random() & bits;
            var pixels = TileRow(Fire, row).Slice(pair * 2, 2);
            pixels[0] ^= (byte)(changed >> 4);
            pixels[1] ^= (byte)(changed & 15);
        }
    }
}
