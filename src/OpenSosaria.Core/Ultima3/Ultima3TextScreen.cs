namespace OpenSosaria.Core;

/// <summary>The 40 by 25 character cells the startup program writes over the title picture.</summary>
public sealed class Ultima3TextScreen
{
    public const int Columns = 40, Rows = 25;
    /// <summary>A cell that has not been written, where the picture beneath shows.</summary>
    public const ushort Untouched = 0xFFFF;
    /// <summary>A cell of the patterned frame.</summary>
    public const ushort Frame = 0x100;
    /// <summary>The register's mark of a party member, which the game's font has no character for.</summary>
    public const ushort Diamond = 0x101;
    private readonly ushort[] cells = new ushort[Columns * Rows];

    internal Ultima3TextScreen() => Array.Fill(cells, Untouched);

    /// <summary>A character of the game's font, <see cref="Frame"/> or <see cref="Untouched"/>.</summary>
    public ushort this[int row, int column]
    {
        get => cells[row * Columns + column];
        internal set => cells[row * Columns + column] = value;
    }

    internal (int Row, int Column) Cursor { get; set; }

    /// <summary>Writes at the cursor. A backspace moves it back without clearing the cell it reaches.</summary>
    internal void Write(string text)
    {
        foreach (var character in text)
        {
            var (row, column) = Cursor;
            if (character == '\b')
                Cursor = column == 0 ? (row - 1, Columns - 1) : (row, column - 1);
            else
            {
                Put(character);
                Cursor = column == Columns - 1 ? (row + 1, 0) : (row, column + 1);
            }
        }
    }

    internal void Write(int row, int column, string text)
    {
        Cursor = (row, column);
        Write(text);
    }

    /// <summary>Writes one character and leaves the cursor where it is.</summary>
    internal void Put(char character)
    {
        if (Cursor.Row is >= 0 and < Rows)
            this[Cursor.Row, Cursor.Column] = character;
    }
}
