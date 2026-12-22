using System.Text;

namespace OpenSosaria.Client;

/// <summary>
/// A player-supplied PC-9801 character generator dump. The machine draws its text screen from this ROM; it is not
/// part of the game files, so the Client ships none. Layout: 256 glyphs of 8 by 8, 256 glyphs of 8 by 16, then the
/// 16 by 16 JIS glyphs, 96 cells for each row from 0x21 to 0x7C. A JIS glyph stores its left eight columns (16
/// bytes, top to bottom) before its right eight.
/// </summary>
internal sealed class Pc98FontRom
{
    internal const int CellHeight = 16;
    internal const int WideCell = 16;
    internal const int NarrowCell = 8;
    internal const int NarrowOffset = 256 * 8;
    internal const int WideOffset = NarrowOffset + 256 * CellHeight;
    internal const int FileBytes = WideOffset + JisRows * CellsPerRow * WideBytes;
    private const int JisRows = 92;
    private const int CellsPerRow = 96;
    private const int WideBytes = 32;
    private const int FirstJisRow = 0x21;
    private const int FirstJisCell = 0x20;
    private static readonly Encoding ShiftJis = CodePagesEncodingProvider.Instance.GetEncoding(932,
        new EncoderReplacementFallback(""), DecoderFallback.ReplacementFallback)!;
    private readonly byte[] bytes;

    internal Pc98FontRom(byte[] bytes)
    {
        if (bytes.Length != FileBytes)
            throw WrongLength();
        this.bytes = bytes;
    }

    internal static Pc98FontRom Load(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length != FileBytes)
            throw WrongLength();
        var bytes = new byte[FileBytes];
        stream.ReadExactly(bytes);
        return new(bytes);
    }

    /// <summary>The 16 rows of a double-width glyph, leftmost pixel in bit 15, or null when the ROM has no cell for it.</summary>
    internal ushort[]? Wide(char character)
    {
        if (JisCode(character) is not { } jis)
            return null;
        var row = (jis >> 8) - FirstJisRow;
        if (row is < 0 or >= JisRows)
            return null;
        var offset = WideOffset + (row * CellsPerRow + (jis & 0xff) - FirstJisCell) * WideBytes;
        return Enumerable.Range(0, CellHeight)
            .Select(line => (ushort)(bytes[offset + line] << 8 | bytes[offset + CellHeight + line])).ToArray();
    }

    /// <summary>The 16 rows of a single-width (ASCII or JIS X 0201 katakana) glyph, leftmost pixel in bit 7, or null.</summary>
    internal byte[]? Narrow(char character) => NarrowCode(character) is { } code
        ? bytes.AsSpan(NarrowOffset + code * CellHeight, CellHeight).ToArray()
        : null;

    /// <summary>
    /// The double-width character the Pony Canyon programs print for an ASCII one (the table they share), or the
    /// character itself. They print nothing for a grave accent, returned as a space.
    /// </summary>
    internal static char Widen(char character) => character switch
    {
        ' ' or '`' => '\u3000',
        '"' => '\u201d',
        '\'' => '\u2019',
        '\\' => '\uffe5',
        > ' ' and <= '~' => (char)(character + 0xfee0),
        _ => character
    };

    private static int? NarrowCode(char character) => character switch
    {
        >= ' ' and <= '~' => character,
        >= '\uff61' and <= '\uff9f' => character - 0xff61 + 0xa1,
        _ => null
    };

    private static int? JisCode(char character)
    {
        Span<byte> encoded = stackalloc byte[4];
        if (ShiftJis.GetBytes([character], encoded) != 2)
            return null;
        int lead = encoded[0], trail = encoded[1];
        var row = (lead - (lead < 0xa0 ? 0x81 : 0xc1)) * 2 + FirstJisRow;
        if (trail >= 0x9f)
            return row + 1 << 8 | trail - 0x7e;
        return row << 8 | trail - (trail >= 0x80 ? 0x20 : 0x1f);
    }

    private static InvalidDataException WrongLength() => new(
        $"The PC-9801 font ROM must contain {FileBytes} bytes (8 by 8, 8 by 16 and 16 by 16 glyphs).");
}
