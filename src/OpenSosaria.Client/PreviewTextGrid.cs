using System.Globalization;

namespace OpenSosaria.Client;

internal static class PreviewTextGrid
{
    internal static IEnumerable<string> Wrap(string text, int columns, bool atWords = false)
    {
        foreach (var line in text.Split('\n'))
        {
            var glyphs = StringInfo.ParseCombiningCharacters(line);
            var offset = 0;
            while (glyphs.Length - offset > columns)
            {
                var end = offset + columns;
                if (atWords)
                {
                    var space = end;
                    while (space > offset && line[glyphs[space]] != ' ')
                        space--;
                    if (space > offset)
                        end = space;
                }

                yield return line[glyphs[offset]..glyphs[end]];
                offset = end;
                if (atWords && line[glyphs[offset]] == ' ')
                    offset++;
            }
            if (offset < glyphs.Length)
                yield return line[glyphs[offset]..];
            else if (glyphs.Length == 0)
                yield return "";
        }
    }
}
