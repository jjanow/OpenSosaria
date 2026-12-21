namespace OpenSosaria.Client;

/// <summary>The Sierra DOS four-row graphics text window and its character cursor.</summary>
internal sealed class Ultima2CommandWindow
{
    private const int Rows = 4;
    private const int ScreenColumns = 40;
    private readonly char[][] cells = Enumerable.Range(0, Rows)
        .Select(_ => new string(' ', ScreenColumns).ToCharArray()).ToArray();

    internal int Width { get; set; } = 30;
    internal int Column { get; private set; }
    internal int Row { get; private set; } = Rows - 1;
    internal IEnumerable<string> Lines => cells.Select(row => new string(row));

    internal void Reset()
    {
        foreach (var row in cells)
            Array.Fill(row, ' ');
        Width = 30;
        PositionAtPrompt();
    }

    internal void PositionAtPrompt()
    {
        Column = 0;
        Row = Rows - 1;
    }

    internal void Write(string? text)
    {
        if (text is null)
            return;
        foreach (var character in text)
        {
            if (character == '\r')
            {
                Column = 0;
                AdvanceRow();
            }
            else if (character == '\n')
                AdvanceRow();
            else
            {
                cells[Row][Column++] = character;
                if (Column >= Width)
                {
                    Column = 0;
                    AdvanceRow();
                }
            }
        }
    }

    private void AdvanceRow()
    {
        if (Row < Rows - 1)
        {
            Row++;
            return;
        }
        for (var row = 0; row < Rows - 1; row++)
            Array.Copy(cells[row + 1], cells[row], Width);
        Array.Fill(cells[^1], ' ', 0, Width);
    }
}
