using System.Globalization;
using System.Resources;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal sealed class MixedModeHud(IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> strings)
{
    internal const int Rows = 4;
    internal const int CommandColumns = 29;
    private static readonly ResourceManager Fallback = new("OpenSosaria.Client.CommandHudText",
        typeof(MixedModeHud).Assembly);
    private readonly (string Text, bool Inverse)[] lines = Enumerable.Repeat((Text: "", Inverse: false), Rows).ToArray();

    internal IReadOnlyList<(string Text, bool Inverse)> Lines => lines;

    internal string Text(string entry, params object[] values)
    {
        if (strings.TryGetValue(entry, out var tokens))
            return StartupPreview.PlainText(tokens);
        var text = Fallback.GetString(entry) ?? throw new InvalidOperationException($"Missing HUD text '{entry}'.");
        return values.Length == 0 ? text : string.Format(CultureInfo.CurrentCulture, text, values);
    }

    internal void Clear() => Array.Fill(lines, ("", false));

    internal void Prompt() => lines[^1] = (Text("prompt"), false);

    internal void Print(string text, bool inverse = false)
    {
        var line = lines[^1].Text + text;
        var glyphs = StringInfo.ParseCombiningCharacters(line);
        var offset = 0;
        for (; offset + CommandColumns <= glyphs.Length; offset += CommandColumns)
        {
            var end = offset + CommandColumns == glyphs.Length ? line.Length : glyphs[offset + CommandColumns];
            lines[^1] = (line[glyphs[offset]..end], inverse);
            Scroll();
        }
        if (offset < glyphs.Length)
            lines[^1] = (line[glyphs[offset]..], inverse);
        Scroll();
    }

    internal (string Food, string HitPoints, string Gold) Status(AkalabethSurfaceStatus status) =>
        (Text("food") + Format(status.Food, "0.#"), Text("hit-points") + Format(status.HitPoints, "G9"),
            Text("gold") + status.Gold.ToString(CultureInfo.InvariantCulture));

    private static string Format(double value, string format)
    {
        var text = value.ToString(format, CultureInfo.InvariantCulture);
        return text.StartsWith("0.", StringComparison.Ordinal) ? text[1..] : text;
    }

    private void Scroll()
    {
        Array.Copy(lines, 1, lines, 0, Rows - 1);
        lines[^1] = ("", false);
    }
}
