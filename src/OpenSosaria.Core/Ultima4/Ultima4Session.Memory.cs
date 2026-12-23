namespace OpenSosaria.Core;

/// <summary>
/// What the program finds when it reads the 32 by 32 cells (8742) from outside, which happens near the edge of the world
/// because some routines do not wrap round it. See docs/re/ultima4/original-bugs.md, "Memory around the map".
/// </summary>
public sealed partial class Ultima4Session
{
    // Numbers of cells before the first.
    private const int GeneratorCells = 16, MachineCells = 32, MessageCells = 240, TextCells = 7920;

    /// <summary>
    /// The bytes from 8722 to 8731 of the machine that the pace is measured on: the ends of the old interrupt vectors 1C and
    /// 24, the speed, the video mode at the start, the BIOS's word of the equipment, an empty pointer and an unused byte.
    /// </summary>
    private byte[] MachineBytes =>
        [0x00, 0xF0, 0xC1, 0x00, 0x5B, 0x10, (byte)Speed, (byte)(Speed >> 8), 0x03, 0x61, 0x44, 0, 0, 0, 0, 0];

    /// <summary>The byte at a cell's number, also before the first cell and past the last.</summary>
    private byte CellOrMemory(int cell)
    {
        if (cell >= 0)
            return cell < Cells.Length ? Cells[cell] : Objects.ByteAt(cell - Cells.Length);
        if (cell >= -GeneratorCells)
            return Random[cell + GeneratorCells];
        if (cell >= -MachineCells)
            return MachineBytes[cell + MachineCells];
        return cell >= -MessageCells ? rules.MessageBeforeMap(cell + MessageCells) : rules.TextBeforeMap(cell + TextCells);
    }

    /// <summary>
    /// Puts a shot's tile over a cell for one redraw. Where a shot crosses the world's western edge that can be a byte of the
    /// random generator. The constant data before that is never read while the view is drawn.
    /// </summary>
    private void RedrawWith(int cell, byte tile)
    {
        var kept = CellOrMemory(cell);
        Put(tile);
        Redraw();
        Put(kept);

        void Put(byte value)
        {
            if (cell >= 0 && cell < Cells.Length)
                Cells[cell] = value;
            else if (cell is < 0 and >= -GeneratorCells)
                Random[cell + GeneratorCells] = value;
        }
    }
}
