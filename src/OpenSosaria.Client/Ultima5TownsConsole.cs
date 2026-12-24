namespace OpenSosaria.Client;

/// <summary>
/// The program's way to print a text of its own in a window of characters: words that do not fit go to the next line, and a full
/// window moves up by a line. The windows of the DOS edition's texts are kept by the session.
/// </summary>
internal sealed class Ultima5TownsConsole
{
    private const int Size = Ultima5TownsScreen.LetterSize;
    private readonly Ultima5TownsScreen screen;
    private readonly int left, top, right, bottom, rowsAbove;
    private int column, row;

    /// <param name="rowsAbove">How many lines higher than usual the window stands.</param>
    internal Ultima5TownsConsole(Ultima5TownsScreen screen, int left, int top, int right, int bottom, int rowsAbove = 0)
    {
        (this.screen, this.left, this.top, this.right, this.bottom, this.rowsAbove) = (screen, left, top, right, bottom, rowsAbove);
        (column, row) = (left, top);
    }

    internal void Print(string text)
    {
        for (var at = 0; at < text.Length;)
        {
            var end = text.AsSpan(at).IndexOfAny(' ', '\n', '\r');
            var length = end < 0 ? text.Length - at : end;
            if (length > 0)
            {
                if (right - column + 1 < length)
                    NextLine();
                foreach (var letter in text.AsSpan(at, length))
                    Put(letter);
                at += length;
            }
            else if (text[at++] == '\n')
                NextLine();
            else
                Put(' ');
        }
    }

    private void Put(char letter)
    {
        screen.Write(letter, column * Size, Ultima5TownsDisplay.TextTop + (row - rowsAbove) * Size);
        if (++column <= right)
            return;
        column = left;
        row = Math.Min(row + 1, bottom - 1);
    }

    /// <summary>A picture of the cursor behind the text. In the first columns of the screen the program shows none (27230).</summary>
    internal void ShowCursor(int picture)
    {
        const int firstWithCursor = 8;
        if (column >= firstWithCursor)
            screen.Write(picture, column * Size, Ultima5TownsDisplay.TextTop + (row - rowsAbove) * Size);
    }

    private void NextLine()
    {
        column = left;
        if (++row < bottom)
            return;
        row = bottom - 1;
        var above = Ultima5TownsDisplay.TextTop;
        screen.Scroll(left * Size, above + top * Size, right * Size + Size - 1, above + bottom * Size - 1, -Size);
    }
}
