namespace OpenSosaria.Client;

/// <summary>
/// Our own full-width punctuation for the PC-9801 screens. The original takes these characters from the machine's
/// font ROM, which is not on the player's disk, so they are drawn here in the same cell positions: stops and opening
/// marks at the left, brackets toward the text they enclose, everything else centred.
/// </summary>
internal static class Ultima2Pc98Punctuation
{
    private const int Size = OpenSosaria.Data.Ultima2Pc98Art.GlyphSize;

    // Strokes as X1, Y1, X2, Y2 with both ends included.
    private static readonly Dictionary<char, int[]> Strokes = new()
    {
        ['!'] = [7, 1, 7, 10, 7, 13, 8, 13, 7, 14, 8, 14],
        ['"'] = [1, 1, 1, 4, 2, 1, 2, 3, 5, 1, 5, 4, 6, 1, 6, 3],
        ['#'] = [5, 1, 3, 14, 11, 1, 9, 14, 1, 5, 14, 5, 1, 10, 13, 10],
        ['$'] = [7, 0, 7, 15, 3, 3, 12, 3, 3, 3, 3, 7, 3, 7, 12, 7, 12, 7, 12, 12, 3, 12, 12, 12],
        ['%'] = [12, 1, 3, 14, 2, 2, 5, 2, 2, 5, 5, 5, 2, 2, 2, 5, 5, 2, 5, 5, 10, 10, 13, 10, 10, 13, 13, 13,
            10, 10, 10, 13, 13, 10, 13, 13],
        ['&'] = [5, 1, 8, 1, 4, 2, 4, 5, 9, 2, 9, 4, 8, 5, 3, 9, 5, 6, 13, 14, 2, 10, 2, 13, 3, 14, 8, 14, 9, 13, 13, 8],
        ['\''] = [1, 1, 1, 4, 2, 1, 2, 3],
        ['('] = [13, 0, 10, 3, 10, 3, 9, 6, 9, 6, 9, 9, 9, 9, 10, 12, 10, 12, 13, 15],
        [')'] = [2, 0, 5, 3, 5, 3, 6, 6, 6, 6, 6, 9, 6, 9, 5, 12, 5, 12, 2, 15],
        ['*'] = [7, 3, 7, 12, 3, 5, 11, 10, 11, 5, 3, 10],
        ['+'] = [7, 2, 7, 13, 2, 7, 13, 7],
        [','] = [2, 12, 3, 12, 2, 13, 3, 13, 3, 14, 2, 15],
        ['-'] = [2, 7, 13, 7],
        ['.'] = [2, 12, 3, 12, 2, 13, 3, 13],
        ['/'] = [13, 1, 2, 14],
        [':'] = [7, 4, 8, 4, 7, 5, 8, 5, 7, 11, 8, 11, 7, 12, 8, 12],
        [';'] = [7, 4, 8, 4, 7, 5, 8, 5, 7, 11, 8, 11, 7, 12, 8, 12, 8, 13, 7, 14],
        ['<'] = [13, 2, 2, 7, 2, 8, 13, 13],
        ['='] = [2, 5, 13, 5, 2, 10, 13, 10],
        ['>'] = [2, 2, 13, 7, 13, 8, 2, 13],
        ['?'] = [4, 3, 6, 1, 6, 1, 9, 1, 9, 1, 11, 3, 11, 3, 11, 5, 11, 5, 7, 9, 7, 9, 7, 10, 7, 13, 8, 13, 7, 14, 8, 14],
        ['@'] = [4, 1, 11, 1, 2, 3, 2, 12, 13, 3, 13, 9, 4, 14, 12, 14, 6, 5, 9, 5, 5, 6, 5, 10, 6, 11, 8, 11, 10, 5, 10, 11],
        ['['] = [9, 0, 9, 15, 9, 0, 13, 0, 9, 15, 13, 15],
        ['\\'] = [2, 1, 13, 14],
        [']'] = [6, 0, 6, 15, 2, 0, 6, 0, 2, 15, 6, 15],
        ['^'] = [4, 4, 7, 1, 8, 1, 11, 4],
        ['_'] = [0, 15, 15, 15],
        ['{'] = [13, 0, 11, 1, 10, 2, 10, 6, 9, 7, 9, 8, 10, 9, 10, 13, 11, 14, 13, 15],
        ['|'] = [7, 0, 7, 15],
        ['}'] = [2, 0, 4, 1, 5, 2, 5, 6, 6, 7, 6, 8, 5, 9, 5, 13, 4, 14, 2, 15],
        ['~'] = [2, 8, 4, 6, 5, 6, 10, 9, 11, 9, 13, 7]
    };

    private static readonly Dictionary<char, byte[]> Glyphs = Strokes.ToDictionary(pair => pair.Key, pair => Draw(pair.Value));

    internal static byte[]? Glyph(char character) => Glyphs.GetValueOrDefault(character);

    private static byte[] Draw(int[] strokes)
    {
        var pixels = new byte[Size * Size];
        for (var index = 0; index < strokes.Length; index += 4)
        {
            var (x, y) = (strokes[index], strokes[index + 1]);
            var (dx, dy) = (strokes[index + 2] - x, strokes[index + 3] - y);
            var steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
            for (var step = 0; step <= steps; step++)
            {
                var column = x + (steps == 0 ? 0 : (int)Math.Round((double)dx * step / steps));
                var row = y + (steps == 0 ? 0 : (int)Math.Round((double)dy * step / steps));
                pixels[row * Size + column] = 1;
            }
        }
        return pixels;
    }
}
