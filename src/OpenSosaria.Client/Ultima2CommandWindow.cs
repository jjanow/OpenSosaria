namespace OpenSosaria.Client;

/// <summary>The scrolling command window and its character cursor: four rows from the left edge on the Sierra DOS
/// screen, or five rows that keep the first column free for the prompt arrow on the PC-9801 screen.</summary>
internal sealed class Ultima2CommandWindow
{
    internal const char Arrow = '\u25B6';
    internal const byte White = 7;
    private const int DosRows = 4;
    private const int Pc98Rows = 5;
    private const int CommandColumns = 30;
    private const int ScreenColumns = 40;
    private readonly bool pc98;
    private readonly int firstColumn;
    private readonly char[][] cells;
    private readonly byte[][] colors;

    internal Ultima2CommandWindow(bool pc98 = false)
    {
        this.pc98 = pc98;
        firstColumn = pc98 ? 1 : 0;
        Rows = pc98 ? Pc98Rows : DosRows;
        cells = Enumerable.Range(0, Rows).Select(_ => new string(' ', ScreenColumns).ToCharArray()).ToArray();
        colors = Enumerable.Range(0, Rows).Select(_ => Enumerable.Repeat(White, ScreenColumns).ToArray()).ToArray();
        PositionAtPrompt();
    }

    internal int Rows { get; }

    /// <summary>The PC-9801 window never widens over the counters.</summary>
    internal int Width { get; set => field = pc98 ? CommandColumns : value; } = CommandColumns;
    /// <summary>The DOS command prompt. Messages that end with it get the PC-9801 arrow instead.</summary>
    internal string? DosPrompt { get; init; }
    internal int Column { get; private set; }
    internal int Row { get; private set; }
    internal IEnumerable<string> Lines => cells.Select(row => new string(row));
    internal byte ColorAt(int row, int column) => colors[row][column];

    internal void Reset()
    {
        foreach (var row in cells)
            Array.Fill(row, ' ');
        foreach (var row in colors)
            Array.Fill(row, White);
        Width = CommandColumns;
        PositionAtPrompt();
    }

    internal void PositionAtPrompt()
    {
        Column = firstColumn;
        Row = Rows - 1;
    }

    /// <summary>Starts a command line with the PC-9801 arrow, scrolling only when the bottom line holds text.</summary>
    internal void BeginArrowPrompt()
    {
        if (Column != firstColumn || cells[^1].AsSpan(firstColumn).ContainsAnyExcept(' '))
            Write("\r");
        PositionAtPrompt();
        cells[Row][0] = Arrow;
    }

    /// <summary>Clears the bottom line after its key has been read.</summary>
    internal void ClearBottomLine()
    {
        Array.Fill(cells[^1], ' ');
        PositionAtPrompt();
    }

    internal void Write(string? text, byte color = White)
    {
        if (text is null)
            return;
        if (pc98 && DosPrompt is { Length: > 0 } prompt && text.EndsWith(prompt, StringComparison.Ordinal))
        {
            Write(text[..^prompt.Length], color);
            BeginArrowPrompt();
            return;
        }
        var length = 0;
        var previous = '\r';
        foreach (var character in text)
        {
            // The DOS text leaves out the line break where a sentence ends in the last of its thirty columns.
            if (pc98 && length == CommandColumns && char.IsPunctuation(previous) && char.IsLetterOrDigit(character))
            {
                Column = firstColumn;
                AdvanceRow();
            }
            length = character is '\r' or '\n' ? 0 : length + 1;
            previous = character;
            if (character == '\r')
            {
                Column = firstColumn;
                AdvanceRow();
            }
            else if (character == '\n')
                AdvanceRow();
            else
            {
                if (pc98 && Column >= Width)
                    WrapWord(character);
                colors[Row][Column] = color;
                cells[Row][Column++] = character;
                if (!pc98 && Column >= Width)
                {
                    Column = 0;
                    AdvanceRow();
                }
            }
        }
    }

    // The PC-9801 messages all fit their line. The longer English ones continue on the next line at a word.
    private void WrapWord(char next)
    {
        var line = cells[Row];
        var start = next == ' ' ? Column : Array.LastIndexOf(line, ' ', Column - 1) + 1;
        if (start <= firstColumn || line.AsSpan(firstColumn, start - firstColumn).IndexOfAnyExcept(' ') < 0)
            start = Column;
        var word = line[start..Column];
        var wordColors = colors[Row][start..Column];
        Array.Fill(line, ' ', start, Column - start);
        AdvanceRow();
        word.CopyTo(cells[Row], firstColumn);
        wordColors.CopyTo(colors[Row], firstColumn);
        Column = firstColumn + word.Length;
    }

    private void AdvanceRow()
    {
        if (Row < Rows - 1)
        {
            Row++;
            return;
        }
        for (var row = 0; row < Rows - 1; row++)
        {
            Array.Copy(cells[row + 1], cells[row], Width);
            Array.Copy(colors[row + 1], colors[row], Width);
        }
        Array.Fill(cells[^1], ' ', 0, Width);
        Array.Fill(colors[^1], White, 0, Width);
    }
}
