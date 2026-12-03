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
    private readonly Queue<byte[]> speakerCues = new();

    internal IReadOnlyList<(string Text, bool Inverse)> Lines => lines;

    internal IEnumerable<(string Text, bool Inverse)> WithPrompt(string prompt)
    {
        var history = lines[^1].Text.Length == 0 ? lines.SkipLast(1) : lines;
        return history.Concat(PreviewTextGrid.Wrap(prompt, CommandColumns).Select(text => (text, false)))
            .TakeLast(Rows);
    }

    internal string Text(string entry, params object[] values)
    {
        if (strings.TryGetValue(entry, out var tokens))
            return StartupPreview.PlainText(tokens);
        var text = Fallback.GetString(entry) ?? throw new InvalidOperationException($"Missing HUD text '{entry}'.");
        return values.Length == 0 ? text : string.Format(CultureInfo.CurrentCulture, text, values);
    }

    internal void Clear() => Array.Fill(lines, ("", false));

    internal void Prompt() => SetPending(Text("prompt"));

    internal void SetPending(string text) => lines[^1] = (text, false);

    internal void PrintEntry(string entry)
    {
        if (strings.TryGetValue(entry, out var tokens))
            Print(tokens);
        else
            Print(Text(entry));
    }

    internal void Print(IReadOnlyList<ModuleTextToken> tokens)
    {
        Print(StartupPreview.PlainText(tokens));
        if (Apple2Bell.Synthesize(tokens) is { } cue)
            speakerCues.Enqueue(cue);
    }

    internal byte[]? TakeSpeakerCue() => speakerCues.TryDequeue(out var cue) ? cue : null;

    internal void Print(string text, bool inverse = false)
    {
        foreach (var line in PreviewTextGrid.Wrap(lines[^1].Text + text, CommandColumns))
        {
            lines[^1] = (line, inverse);
            Scroll();
        }
    }

    internal (string Food, string HitPoints, string Gold) Status(AkalabethSurfaceStatus status) =>
        (Text("food") + Format(status.Food, "0.#"), Text("hit-points") + Format(status.HitPoints, "G9"),
            Text("gold") + status.Gold.ToString(CultureInfo.InvariantCulture));

    internal static string Format(double value, string format)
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
