using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The screen of the CGA, with four colours a pixel, and the operations of CGA.DRV and of TITLE.EXE for it. See
/// docs/re/ultima4/screen.md, "CGA".
/// </summary>
internal sealed class Ultima4CgaScreen(byte[] font, byte[] tiles) : Ultima4Screen(font, tiles)
{
    /// <summary>Black, cyan, magenta and light grey: the CGA's second palette, without intensity.</summary>
    internal override IReadOnlyList<(byte Red, byte Green, byte Blue)> Colours { get; } = [Palette[0], Palette[3], Palette[5], Palette[7]];
    internal override byte[] Picture(Ultima4DosModule module, string name) => module.CgaPicture(name);
    protected override byte White => 3;
    protected override (byte View, byte Member) Inverted => (3, 3);
    protected override IReadOnlyList<byte> PointColours { get; } = [0, 1, 2, 3];
    protected override IReadOnlyList<byte> TitlePointColours => PointColours;
    protected override byte WallPixel(byte pixel, int colour, int cut) => (byte)(pixel & ~cut | colour);
    protected override int TileRowLeft(int column) => column * 4;

    internal override int RevealSteps => 22;
    /// <summary>There is no loop to wait, only the copying: 35 ms at first and 27 at the end, measured.</summary>
    internal override double RevealTime => 0.03;
    internal override double ViewTime => 0.022;
    internal override double ShakeRowTime => 0.0000798;

    protected override IReadOnlyList<(int Tile, int Row, int Left, int Width)> Flags { get; } =
        [(0x0A, 3, 0, 8), (0x0B, 1, 8, 8), (0x10, 2, 0, TileSize), (0x12, 2, 0, TileSize), (0x0E, 1, 0, 8)];

    /// <summary>The even rows of a character come first in memory, so the eighths fill those first.</summary>
    protected override int AnkhRow(int eighth) => eighth * 2 % CellSize + eighth / (CellSize / 2);

    /// <summary>A word of the mask covers eight pixels, two bits each. Some of its bits are half a pixel's, which changes its colour.</summary>
    protected override byte MaskOf(ushort mask, int x) => (byte)(mask >> x / 4 * 8 + 6 - x % 4 * 2 & 3);
    internal override bool DissolvesFromTheRight => true;

    /// <summary>The bytes of the camp fire that change by chance, each four pixels, and the bits that may.</summary>
    private static readonly (int Row, int Byte, byte Bits)[] flames =
        [(6, 1, 0x80), (7, 1, 0x80), (8, 1, 0xA2), (8, 2, 0x80), (9, 1, 0xAA), (9, 2, 0x80), (10, 1, 0x2A), (11, 1, 0xAA), (11, 2, 0x80),
            (12, 1, 0x88), (12, 2, 0x80)];

    internal override void Burn(Func<byte> random)
    {
        const int pixels = 4;
        foreach (var (row, place, bits) in flames)
        {
            var changed = random() & bits;
            for (var x = 0; x < pixels; x++)
                TileRow(Fire, row)[place * pixels + x] ^= (byte)(changed >> 6 - x * 2 & 3);
        }
    }
}
