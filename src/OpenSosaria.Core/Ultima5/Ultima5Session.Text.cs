namespace OpenSosaria.Core;

/// <summary>Writing in windows of the 40 by 25 cell screen and typed input. See the program map, "Text".</summary>
public sealed partial class Ultima5Session
{
    /// <summary>A window of the text routines (535e): its corners, its cursor, its colours and its style.</summary>
    internal sealed class Window
    {
        public int Left, Top, Right, Bottom, Column, Row;
        public byte Colour, Ground;
        public Ultima5Style Style;
        public int Width => Right - Left;
    }

    internal const int WholeScreen = 0, PartyWindow = 1, MessageWindow = 2;
    internal const byte ClearWindow = 0xFF, Underline = 0xFE, Invert = 0xFD, CentreOn = 0xFC, CentreOff = 0xFB;
    internal const byte Letters = 0, Runes = 1;
    private const int CellSize = 8, LastTextColumn = 39, LastTextRow = 24;

    internal Window[] Windows { get; } = [NewWindow(0, 0, LastTextColumn, LastTextRow), NewWindow(24, 1, 39, 9), NewWindow(24, 11, 39, 23), new()];
    private static Window NewWindow(int left, int top, int right, int bottom) =>
        new() { Left = left, Top = top, Right = right, Bottom = bottom, Colour = 15 };

    /// <summary>The number of the current window (5386) and of the font (5388).</summary>
    internal int WindowNumber { get; set; } = MessageWindow;
    internal byte Font { get; set; }
    /// <summary>The current drawing colour (52da).</summary>
    internal int DrawingColour { get; set; }
    private Window Current => Windows[WindowNumber];

    /// <summary>
    /// The colours by their names in the program (13ae to 13ba), which has other numbers for them with four colours: black, cyan, magenta and
    /// white. Eight more gives a bright one, or on the CGA the same.
    /// </summary>
    internal const byte Black = 0, Blue = 1;
    internal byte Green => Named(2, 1);
    internal byte Red => Named(4, 2);
    internal byte Violet => Named(5, 2);
    internal byte Yellow => Named(14, 3);
    internal byte Grey => Named(7, 3);
    internal byte White => Named(15, 3);
    internal byte BrightGreen => Bright(Green);
    internal byte BrightRed => Bright(Red);
    internal byte BrightBlue => Bright(Blue);
    private byte Named(byte colour, byte ofFour) => HasFourColours ? ofFour : colour;
    private byte Bright(byte colour) => HasFourColours ? colour : (byte)(colour + 8);
    private bool HasFourColours => Adapter == Ultima5Adapter.Cga;

    private void SelectWindow(int number) => WindowNumber = number;

    private void DefineWindow(int number, int left, int top, int right, int bottom) =>
        (Windows[number].Left, Windows[number].Top, Windows[number].Right, Windows[number].Bottom) = (left, top, right, bottom);

    /// <summary>Moves the cursor within the window (routine 1bf2). A place outside the screen is ignored.</summary>
    private void MoveCursor(int row, int column)
    {
        if ((byte)(column + Current.Left) > LastTextColumn || (byte)(row + Current.Top) > LastTextRow)
            return;
        (Current.Row, Current.Column) = (row, column);
    }

    /// <summary>One character or control code (routine 16ba).</summary>
    private void Put(byte code) => Put(code, advances: true);
    private void PutInPlace(byte code) => Put(code, advances: false);

    private void Put(byte code, bool advances)
    {
        var window = Current;
        switch (code)
        {
            case ClearWindow:
                (window.Column, window.Row) = (0, 0);
                Draw(Ultima5Drawing.Colour, window.Ground);
                Draw(Ultima5Drawing.Area, [.. PixelsOf(window), 0]);
                Draw(Ultima5Drawing.Colour, DrawingColour);
                return;
            case Underline: window.Style ^= Ultima5Style.Underlined; return;
            case Invert: window.Style ^= Ultima5Style.Inverse; return;
            case CentreOn: window.Style |= Ultima5Style.Centred; return;
            case CentreOff: window.Style &= ~Ultima5Style.Centred; return;
        }
        const byte character = 0x7F;
        switch (code & character)
        {
            case '\n':
                window.Row++;
                break;
            case '\r':
                break;
            default:
                Report(new Ultima5CharacterEvent(window.Top + window.Row, window.Left + window.Column, code, window.Colour, window.Ground, Font,
                    window.Style));
                if (!advances || ++window.Column + window.Left <= window.Right)
                    return;
                window.Row++;
                break;
        }
        window.Column = 0;
        if (window.Row + window.Top <= window.Bottom)
            return;
        window.Row--;
        ScrollWindow(1);
    }

    private void ScrollWindow(int rows) => Draw(Ultima5Drawing.Scroll, [.. PixelsOf(Current), -rows * CellSize]);

    private static int[] PixelsOf(Window window) => [window.Left * CellSize, window.Top * CellSize,
        window.Right * CellSize + CellSize - 1, window.Bottom * CellSize + CellSize - 1];

    private void PrintText(string name) => Print(text[name]);

    /// <summary>
    /// A string, with a new line before a word that would pass the edge (routine 1850). The space or line end that it
    /// breaks at is left out.
    /// </summary>
    internal void Print(string value)
    {
        var width = Current.Width;
        var isCentred = Current.Style.HasFlag(Ultima5Style.Centred);
        var position = 0;
        var breaksLine = false;
        while (true)
        {
            if (breaksLine)
                Put((byte)'\n');
            breaksLine = false;
            var room = width - Current.Column;
            var start = position;
            while (At(position) is not ('\n' or '\r' or '\0') && position - start <= room)
                position++;
            var length = position - start;
            if (length == 0)
            {
                if (At(position) == '\0')
                    return;
                Put((byte)value[position++]);
                continue;
            }
            var last = length - 1;
            var skipsSpaces = false;
            if (length > room)
            {
                var end = position;
                while (length > 0 && At(end) is not (' ' or '\n' or '\r' or '\0'))
                    (end, length) = (end - 1, length - 1);
                if (length == 0)
                {
                    if (Current.Column != 0)
                    {
                        Put((byte)'\n');
                        skipsSpaces = true;
                    }
                }
                else
                {
                    last = length - 1;
                    while (last >= 0 && value[start + last] is ' ' or '\n' or '\r')
                        last--;
                    position = At(end) == '\0' ? end : end + 1;
                    breaksLine = last < room;
                }
            }
            if (isCentred)
            {
                if (width < last)
                    Put((byte)'\n');
                MoveCursor(Current.Row, (room - last) / 2);
            }
            var first = start;
            while (skipsSpaces && first < value.Length && value[first] == ' ')
                first++;
            for (; first <= start + last; first++)
                Put((byte)value[first]);
        }

        char At(int index) => index < value.Length ? value[index] : '\0';
    }

    /// <summary>A number with leading fill to a width (routine 1a3e). A longer one is written whole.</summary>
    private void PrintNumber(int value, int width, char fill = ' ') => Print(value.ToString().PadLeft(width, fill));

    /// <summary>Takes back a number of characters (routine 1fa0).</summary>
    private void Erase(int count)
    {
        if (Current.Column == 0 && Current.Row == 0)
            return;
        for (; count > 0; count--)
        {
            PutInPlace((byte)' ');
            if (Current.Column == 0)
                MoveCursor(Current.Row - 1, Current.Width);
            else
                MoveCursor(Current.Row, Current.Column - 1);
        }
    }

    /// <summary>
    /// A typed line of up to a number of characters, as capitals, while the view moves on (routine 3b1c). Keys typed ahead are
    /// kept meanwhile.
    /// </summary>
    private async Task<string> ReadLine(int length)
    {
        var keeps = KeepsKeys;
        KeepsKeys = true;
        var typed = await ReadLine(length, () => ReadCommandKey(Ultima5Input.Text));
        KeepsKeys = keeps;
        return typed;
    }

    /// <summary>A typed line of up to a number of characters, with the screen at rest (routine 1e38).</summary>
    /// <param name="into">Where the letters are kept as they are typed, with an end mark.</param>
    private Task<string> ReadStillLine(int length, Memory<byte> into = default) =>
        ReadLine(length, async () => (byte)await ReadKey(Ultima5Input.Text), into);

    private async Task<string> ReadLine(int length, Func<Task<int>> read, Memory<byte> into = default)
    {
        var typed = new System.Text.StringBuilder();
        while (true)
        {
            var key = await read();
            switch (key)
            {
                case Ultima5Keys.Enter:
                    if (!into.IsEmpty)
                        into.Span[typed.Length] = 0;
                    return typed.ToString();
                case Ultima5Keys.Backspace or West when typed.Length > 0:
                    Erase(1);
                    typed.Length--;
                    break;
                case Ultima5Keys.Escape when typed.Length > 0:
                    Erase(typed.Length);
                    typed.Clear();
                    break;
                case >= ' ' and < 0x80 when typed.Length < length:
                    if (!into.IsEmpty)
                        into.Span[typed.Length] = (byte)key;
                    typed.Append((char)key);
                    Put((byte)key);
                    break;
            }
        }
    }

    /// <summary>
    /// A typed number of up to five digits, with a sign (routine 3b9e). An empty line is 0. A line that was emptied
    /// again keeps the sign or first digit that was typed before.
    /// </summary>
    private async Task<int> ReadNumber(int length)
    {
        length = Math.Min(length, 5);
        var typed = new byte[6];
        var count = 0;
        while (true)
        {
            var key = await ReadCommandKey(Ultima5Input.Number);
            if (key is >= '0' and <= '9' ? count < length : key is '-' or '+' && count == 0)
            {
                typed[count++] = (byte)key;
                Put((byte)key);
            }
            else if (key is Ultima5Keys.Backspace or West && count > 0)
            {
                count--;
                Erase(1);
            }
            else if (key == Ultima5Keys.Escape && count > 0)
            {
                Erase(count);
                count = 0;
            }
            if (key != Ultima5Keys.Enter)
                continue;
            int value = 0, unit = 1;
            while (--count > 0)
            {
                value += (typed[count] - '0') * unit;
                unit *= 10;
            }
            if (typed[0] == '-')
                value = -value;
            else if (typed[0] >= '0')
                value += (typed[0] - '0') * unit;
            return (short)value;
        }
    }
}
