namespace OpenSosaria.Core;

/// <summary>Writing on the 40 by 25 cell screen and typed input. See docs/re/ultima4/program-map.md, "Text".</summary>
public sealed partial class Ultima4Session
{
    private const int LastColumn = 39, WindowColumn = 24, WindowRow = 23, LinesBeforePause = 12;
    private const byte Refused = 1;

    /// <summary>The cursor (95c4, 95a8).</summary>
    internal int Row { get; set; } = WindowRow;
    internal int Column { get; set; } = WindowColumn;

    /// <summary>Moves the window up and starts a new line (routine 2230).</summary>
    private void NewLine()
    {
        (Row, Column) = (WindowRow, WindowColumn);
        Report(new Ultima4ScrollEvent());
    }

    /// <summary>One character (routine 0c9f). A space past the last column is dropped.</summary>
    private void Put(char character)
    {
        switch (character)
        {
            case '\b':
                if (Column > 1)
                    Report(new Ultima4TextEvent(Row, --Column, " "));
                return;
            case '\n':
                NewLine();
                return;
            case ' ' when Column > LastColumn:
                return;
        }
        if (Column > LastColumn)
            NewLine();
        Report(new Ultima4TextEvent(Row, Column++, character.ToString()));
    }

    /// <summary>
    /// A string (routine 0b38). A word that would pass the last column starts a new line, and after twelve lines the
    /// program waits for a key.
    /// </summary>
    private async Task Print(string value)
    {
        int wordLeft = 0, lines = 0;
        for (var i = 0; i < value.Length; i++)
        {
            if (wordLeft-- == 0)
            {
                wordLeft = 0;
                while (i + wordLeft < value.Length && value[i + wordLeft] is not ('\n' or ' '))
                    wordLeft++;
                if (wordLeft + Column > LastColumn + 1 && Column != WindowColumn)
                {
                    await CountLine();
                    NewLine();
                }
            }
            if (value[i] == '\n')
                await CountLine();
            Put(value[i]);
        }

        async Task CountLine()
        {
            if (lines++ != LinesBeforePause)
                return;
            Drain();
            if (Column == LastColumn)
                Look();
            await ReadKey(Ultima4Input.AnyKey, wait: Ultima4Wait.AnyKey);
            lines = 0;
        }
    }

    /// <summary>A string that is known to be short, at a place of its own.</summary>
    private Task PrintAt(int row, int column, string value)
    {
        (Row, Column) = (row, column);
        return Print(value);
    }

    /// <summary>A number with leading fill to a width (routine 0c03). A longer one is written whole.</summary>
    private void PutNumber(long value, int width, char fill = '0')
    {
        foreach (var character in value.ToString().PadLeft(width, fill))
            Put(character);
    }

    /// <summary>A typed line of up to a number of characters, without the spaces around it (routine 1445).</summary>
    private async Task<string> ReadLine(int length, Ultima4Input input = Ultima4Input.Text)
    {
        var typed = new System.Text.StringBuilder();
        while (true)
        {
            var key = await ReadKey(input);
            if (key == Enter)
                return typed.ToString().Trim(' ');
            if (key is Backspace or ControlBackspace or Left)
            {
                if (typed.Length > 0)
                {
                    typed.Length--;
                    Put('\b');
                    continue;
                }
            }
            else if ((byte)key is >= 0x20 and < 0x80 && typed.Length < length)
            {
                typed.Append((char)(byte)key);
                Put((char)(byte)key);
                continue;
            }
            Sound(Refused);
        }
    }

    internal static char UpperCase(ushort key) => (char)(byte)key is >= 'a' and <= 'z' and var letter ?
        (char)(letter - ' ') : (char)(byte)key;

    /// <summary>
    /// One character in a range, asked again until it fits (routine 11f9). -1 for Enter or Space, -2 for Escape.
    /// </summary>
    private async Task<int> ReadChoice(string prompt, char first, char last, Ultima4Input input = Ultima4Input.Choice)
    {
        var keys = string.Concat(Enumerable.Range(first, last - first + 1).Select(value => (char)value));
        while (true)
        {
            await Print(prompt);
            var key = await ReadKey(input, keys);
            if (key is Enter or Space or Escape)
            {
                NewLine();
                return key == Escape ? -2 : -1;
            }
            var letter = UpperCase(key);
            if (letter is > ' ' and < (char)0x7F)
                Put(letter);
            NewLine();
            if (letter >= first && letter <= last)
                return letter;
            Sound(Refused);
        }
    }

    /// <summary>
    /// A character of the party, from 0 (routine 1287). -1 when none was chosen, -2 for the digit 0. A party of one is
    /// not asked.
    /// </summary>
    private async Task<int> ReadMember(string prompt)
    {
        if (Party.Size == 1)
        {
            await Print(prompt);
            await Print(text["member-one"]);
            return 0;
        }
        return await ReadChoice(prompt, '0', (char)('0' + Party.Size)) switch
        {
            '0' => -2,
            < 0 => -1,
            var digit => digit - '1'
        };
    }

    /// <summary>A direction (routine 12d6). No movement when it was refused with Escape, Enter, Space or Backspace.</summary>
    private async Task<(int X, int Y)> ReadDirection(string prompt)
    {
        while (true)
        {
            await Print(prompt);
            var key = await ReadKey(Ultima4Input.Direction);
            var direction = (X: 0, Y: 0);
            switch (key)
            {
                case Up: direction = (0, -1); await Print(text["north"]); break;
                case Down: direction = (0, 1); await Print(text["south"]); break;
                case Right: direction = (1, 0); await Print(text["east"]); break;
                case Left: direction = (-1, 0); await Print(text["west"]); break;
                case Escape or Enter or Space or Backspace: break;
                default:
                    if ((byte)key is > 0x1F and < 0x7F)
                        Put((char)(byte)key);
                    NewLine();
                    Sound(Refused);
                    continue;
            }
            NewLine();
            return direction;
        }
    }

    /// <summary>Y, N, or one of Space, Escape and Enter for neither (routine 162f).</summary>
    private async Task<char> ReadYesNo()
    {
        while (true)
        {
            var letter = UpperCase((ushort)(await ReadKey(Ultima4Input.YesNo, "YN") & 0x7F));
            if (letter is 'Y' or 'N')
                Put(letter);
            else if (letter is not (' ' or '\u001b' or '\r'))
            {
                Sound(Refused);
                continue;
            }
            NewLine();
            return letter;
        }
    }
}
