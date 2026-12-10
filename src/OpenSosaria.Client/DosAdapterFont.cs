namespace OpenSosaria.Client;

/// <summary>
/// A player-supplied 8 by 8 display-adapter font (CGA, EGA or VGA ROM font dump): 256 glyphs of eight bytes, one
/// byte per scanline from the top, most significant bit leftmost. The DOS programs print their text cells through
/// this font; it is not part of the game files, so the Client ships none.
/// </summary>
internal sealed class DosAdapterFont
{
    internal const int GlyphSize = 8;
    internal const int Glyphs = 256;
    internal const int FileBytes = Glyphs * GlyphSize;
    private readonly byte[] bytes;

    internal DosAdapterFont(byte[] bytes)
    {
        if (bytes.Length != FileBytes)
            throw new InvalidDataException(
                $"The DOS adapter font must contain {FileBytes} bytes (256 glyphs of 8 by 8 pixels).");
        this.bytes = bytes;
    }

    internal static DosAdapterFont Load(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length != FileBytes)
            throw new InvalidDataException(
                $"The DOS adapter font must contain {FileBytes} bytes (256 glyphs of 8 by 8 pixels).");
        var bytes = new byte[FileBytes];
        stream.ReadExactly(bytes);
        return new(bytes);
    }

    /// <summary>The adapter's code for a character: code page 437 for the printable ASCII range, else null.</summary>
    internal static int? Code(char character) => character is >= ' ' and <= '~' ? character : null;

    /// <summary>True when pixel <paramref name="column"/> of glyph scanline <paramref name="row"/> is lit.</summary>
    internal bool Pixel(int code, int row, int column) =>
        (bytes[(code & 0xff) * GlyphSize + row] & (0x80 >> column)) != 0;
}
