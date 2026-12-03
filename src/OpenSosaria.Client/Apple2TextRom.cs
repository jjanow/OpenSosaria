namespace OpenSosaria.Client;

internal sealed class Apple2TextRom
{
    private const int RomBytes = 2048;
    internal const int GlyphWidth = 7;
    internal const int GlyphHeight = 8;
    private readonly byte[] bytes;

    internal Apple2TextRom(byte[] bytes)
    {
        if (bytes.Length != RomBytes)
            throw new InvalidDataException($"The Apple II Plus character ROM must contain {RomBytes} bytes.");
        this.bytes = bytes;
    }

    internal static Apple2TextRom Load(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length != RomBytes)
            throw new InvalidDataException($"The Apple II Plus character ROM must contain {RomBytes} bytes.");
        var bytes = new byte[RomBytes];
        stream.ReadExactly(bytes);
        return new(bytes);
    }

    internal static bool Supports(string cell) => cell.Length == 1 && cell[0] is >= ' ' and <= '_';

    internal int Scanline(char glyph, int row) => bytes[(glyph & 0x3f) * GlyphHeight + row] & 0x7f;

    internal static bool FlashInverse(TimeSpan elapsed) =>
        (elapsed.Ticks / (TimeSpan.TicksPerMillisecond * 250) & 1) == 0;
}
