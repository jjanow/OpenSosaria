using Microsoft.Xna.Framework;

namespace OpenSosaria.Client;

/// <summary>Where the lines of a launcher page stand. A line that is too long goes on below itself, and a page that is too long scrolls.</summary>
internal sealed class LauncherLayout
{
    internal const int Width = 960, Height = 640, LineHeight = 24, Margin = 32;
    internal const int ListTop = 72;
    private const int MostLines = 17, FewestLines = 5, FootLines = 4, FootGap = 12;
    internal const int TextWidth = Width - 2 * Margin - 16, ValueLeft = Margin + 400, BarLeft = Width - Margin - 4;
    /// <summary>The marks at the two sides of a value that can be changed.</summary>
    internal const int ArrowWidth = 24;

    internal sealed record Line(int Row, string Text, string? Value, bool HasArrows, int Top);

    private readonly List<Line> lines = [];
    private readonly LauncherPage page;

    /// <param name="measure">How wide a text is.</param>
    /// <param name="foot">The help or message below the list. A long one makes the list shorter.</param>
    internal LauncherLayout(LauncherPage page, Func<string, float> measure, string foot = "")
    {
        this.page = page;
        Foot = [.. Wrap(foot, TextWidth, measure)];
        ListHeight = Math.Max(FewestLines, MostLines - Math.Max(0, Foot.Count - FootLines)) * LineHeight;
        for (var row = 0; row < page.Rows.Count; row++)
        {
            var (label, value) = (page.Rows[row].Label, page.Rows[row].Value);
            var arrows = page.Rows[row].Change is not null;
            var labels = Wrap(label, value is null ? TextWidth : ValueLeft - Margin - 8, measure).ToArray();
            var values = value is null ? [] : Wrap(value, Margin + TextWidth - ValueLeft - (arrows ? 2 * ArrowWidth : 0), measure).ToArray();
            for (var index = 0; index < Math.Max(labels.Length, values.Length); index++)
                lines.Add(new(row, labels.ElementAtOrDefault(index) ?? "", values.ElementAtOrDefault(index), arrows && index == 0,
                    lines.Count * LineHeight));
        }
    }

    internal IReadOnlyList<string> Foot { get; }
    internal int ListHeight { get; }
    internal int ListBottom => ListTop + ListHeight;
    internal int FootTop => ListBottom + FootGap;
    internal int ContentHeight => lines.Count * LineHeight;
    internal int LargestScroll => Math.Max(0, ContentHeight - ListHeight);
    internal bool Scrolls => LargestScroll > 0;

    /// <summary>The lines in sight, with their places in the window.</summary>
    internal IEnumerable<Line> InSight(int scroll) => lines.Where(line => line.Top >= scroll && line.Top + LineHeight <= scroll + ListHeight)
        .Select(line => line with { Top = line.Top - scroll + ListTop });

    /// <summary>The scroll nearest to the present one that shows a row, together with the notes right above it if they fit.</summary>
    internal int ScrollTo(int row, int scroll)
    {
        var first = row;
        while (first > 0 && !page.Rows[first - 1].TakesFocus)
            first--;
        var own = lines.Where(line => line.Row == row).ToArray();
        if (own.Length == 0)
            return 0;
        var (top, bottom) = (lines.First(line => line.Row == first).Top, own[^1].Top + LineHeight);
        if (bottom - top > ListHeight)
            top = Math.Min(own[0].Top, bottom - ListHeight);
        // Notes below the last line that can be chosen are shown with it.
        if (!page.Rows.Skip(row + 1).Any(next => next.TakesFocus) && ContentHeight - top <= ListHeight)
            bottom = ContentHeight;
        return Math.Clamp(scroll, Math.Max(0, bottom - ListHeight), Math.Min(top, LargestScroll));
    }

    /// <summary>The row under a point, and whether the point asks for the value before.</summary>
    internal (int Row, int Change)? At(Point point, int scroll)
    {
        if (point.Y < ListTop || point.Y >= ListBottom || point.X is < Margin or >= BarLeft - 8)
            return null;
        return InSight(scroll).FirstOrDefault(line => point.Y >= line.Top && point.Y < line.Top + LineHeight) is { } hit
            ? (hit.Row, hit.HasArrows && point.X >= ValueLeft && point.X < ValueLeft + ArrowWidth ? -1 : 1) : null;
    }

    /// <summary>Breaks a text at spaces where it can, else anywhere, and keeps every character but the space at a break.</summary>
    internal static IEnumerable<string> Wrap(string text, float width, Func<string, float> measure)
    {
        foreach (var whole in text.Split('\n'))
        {
            var rest = whole.TrimEnd('\r');
            while (rest.Length > 1 && measure(rest) > width)
            {
                var count = 1;
                while (count + 1 < rest.Length && measure(rest[..(count + 1)]) <= width)
                    count++;
                if (char.IsHighSurrogate(rest[count - 1]))
                    count = count > 1 ? count - 1 : Math.Min(2, rest.Length);
                var space = rest.LastIndexOf(' ', count);
                if (space > 0 && !string.IsNullOrWhiteSpace(rest[..space]))
                {
                    yield return rest[..space];
                    rest = rest[(space + 1)..];
                }
                else
                {
                    yield return rest[..count];
                    rest = rest[count..];
                }
            }
            yield return rest;
        }
    }
}
