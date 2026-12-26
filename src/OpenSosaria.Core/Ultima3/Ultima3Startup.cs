namespace OpenSosaria.Core;

/// <summary>What the startup program is showing.</summary>
public enum Ultima3StartupStage
{
    /// <summary>The title picture, with the request for the scenario disk.</summary>
    InsertDisk,
    /// <summary>The battle that plays until a key is pressed.</summary>
    View,
    /// <summary>The main menu, party organisation and what they lead to.</summary>
    Menu,
    /// <summary>The player has chosen to journey onward: the game starts from the saved party.</summary>
    Journey
}

/// <summary>The kind of key the startup program will take next. It refuses the others with a sound.</summary>
public enum Ultima3StartupInput
{
    AnyKey,
    Space,
    /// <summary>One of <see cref="Ultima3Startup.ChoiceKeys"/>.</summary>
    Choice,
    /// <summary>Enter to accept the choice shown, or an erasing key.</summary>
    Confirm,
    Text,
    Number
}

/// <summary>
/// The party organisation program (BOOTUP.COM). It is written as routines that await their keys, like
/// <see cref="Ultima3Session"/>. See docs/re/ultima3/startup.md.
/// </summary>
public sealed partial class Ultima3Startup
{
    private const byte Refused = 0xFE;
    private const ushort Backspace = 0x0E08, ControlBackspace = 0x0E7F, LeftArrow = 0x4B00, Enter = 0x1C0D;
    private const char CursorMark = '\x1E';
    private const int WindowTop = 11, WindowBottom = 22, FrameTop = 10, PromptRow = 23;
    private readonly IUltima3Files files;
    private readonly Ultima3Text text;
    private readonly Queue<Ultima3Event> events = new();
    private byte[] roster = [];
    private byte[] party = [];
    private TaskCompletionSource<ushort>? pendingKey;
    private readonly Task running;

    /// <param name="atMenu">Begins at the main menu, as after Quit, and not at the request for the disk.</param>
    public Ultima3Startup(IUltima3Files files, Ultima3Text text, bool atMenu = false)
    {
        this.files = files;
        this.text = text;
        demoMap = files.Read("DEMO.ULT");
        demoMoves = files.Read("MOVES.ULT");
        running = Run(atMenu);
        ThrowIfFailed();
    }

    public Ultima3StartupStage Stage { get; private set; }
    /// <summary>The map of what was seen, or null when the player does without.</summary>
    public Automap? Automap { get; set; }
    public Ultima3TextScreen Screen { get; } = new();
    /// <summary>What the host can offer the player to press.</summary>
    public Ultima3StartupInput Expects { get; private set; }
    public string ChoiceKeys { get; private set; } = "";

    /// <summary>Gives the program a DOS key word, scan code above character, and runs it to the next one.</summary>
    public void Press(ushort key)
    {
        if (pendingKey is not { } waiting)
            throw new InvalidOperationException("The startup program has ended.");
        pendingKey = null;
        waiting.SetResult(key);
        ThrowIfFailed();
    }

    public IReadOnlyList<Ultima3Event> TakeEvents()
    {
        Ultima3Event[] taken = [.. events];
        events.Clear();
        return taken;
    }

    private void ThrowIfFailed()
    {
        if (running.IsFaulted)
            running.GetAwaiter().GetResult();
    }

    private async Task Run(bool atMenu)
    {
        if (!atMenu)
        {
            Screen.Write(PromptRow, 8, text["insert-disk"]);
            Expects = Ultima3StartupInput.AnyKey;
            await NextKey();
        }
        roster = files.Read("ROSTER.ULT");
        party = files.Read("PARTY.ULT");
        do
        {
            if (!atMenu)
            {
                DrawFrame();
                Screen.Write(FrameTop, 14, text["banner"]);
                Screen.Write(PromptRow, 12, text["press-space"]);
                Stage = Ultima3StartupStage.View;
                Expects = Ultima3StartupInput.AnyKey;
                await NextKey();
            }
            atMenu = false;
            Stage = Ultima3StartupStage.Menu;
        }
        while (!await MainMenu());
        Stage = Ultima3StartupStage.Journey;
    }

    /// <summary>The main menu. True when the journey starts and false when the player goes back to the view.</summary>
    private async Task<bool> MainMenu()
    {
        while (true)
        {
            ClearWindow();
            DrawFrame();
            Screen.Write(21, 3, text["credit-first"]);
            Screen.Write(22, 13, text["credit-second"]);
            Screen.Write(11, 7, text["omen-first"]);
            Screen.Write(12, 7, text["omen-second"]);
            Screen.Write(15, 16, text["main-option"]);
            Screen.Write(17, 11, text["main-view"]);
            Screen.Write(18, 12, text["main-organize"]);
            Screen.Write(19, 13, text["main-journey"]);
            switch (await Choose(15, 23, "main-choice"))
            {
                case 'J':
                    if (await CanJourney())
                        return true;
                    break;
                case 'O':
                    await OrganizeParty();
                    break;
                default:
                    return false;
            }
        }
    }

    private async Task<bool> CanJourney()
    {
        // The original also refuses here when its disk check failed. That check is not made.
        if (PartyCount == 0)
            await Refuse(21, 15, "no-party");
        else if (!AnyMemberActive)
            await Refuse(21, 9, "no-active-players");
        else
            return true;
        return false;

        async Task Refuse(int row, int column, string reason)
        {
            ClearWindow();
            Screen.Write(row, column, text[reason]);
            await WaitForSpace();
        }
    }

    private async Task OrganizeParty()
    {
        while (true)
        {
            ClearWindow();
            DrawFrame();
            Screen.Write(11, 11, text["party-title"]);
            Screen.Write(13, 16, text["party-option"]);
            Screen.Write(15, 10, text["party-examine"]);
            Screen.Write(16, 11, text["party-create"]);
            Screen.Write(17, 13, text["party-form"]);
            Screen.Write(18, 11, text["party-disperse"]);
            Screen.Write(19, 10, text["party-terminate"]);
            Screen.Write(20, 11, text["party-look"]);
            Screen.Write(21, 15, text["party-main"]);
            switch (await Choose(13, 23, "party-choice"))
            {
                case 'E': await ExamineRegister(); break;
                case 'C': await CreateCharacter(); break;
                case 'F': await FormParty(); break;
                case 'D': await DisperseParty(); break;
                case 'T': await TerminateCharacter(); break;
                case 'L': await LookAtCharacter(); break;
                default: return;
            }
        }
    }

    /// <summary>The patterned frame round the window, and the blank row at the foot of the screen.</summary>
    private void DrawFrame()
    {
        for (var column = 0; column < Ultima3TextScreen.Columns; column++)
        {
            Screen[Ultima3TextScreen.Rows - 1, column] = ' ';
            Screen[PromptRow, column] = Ultima3TextScreen.Frame;
            Screen[FrameTop, column] = Ultima3TextScreen.Frame;
        }
        for (var row = FrameTop; row <= PromptRow; row++)
            Screen[row, 0] = Screen[row, Ultima3TextScreen.Columns - 1] = Ultima3TextScreen.Frame;
    }

    private void ClearWindow()
    {
        for (var row = WindowTop; row <= WindowBottom; row++)
        for (var column = 1; column < Ultima3TextScreen.Columns - 1; column++)
            Screen[row, column] = ' ';
    }

    private Task<ushort> NextKey()
    {
        // Continuations run inline, on the thread that presses the key.
        pendingKey = new TaskCompletionSource<ushort>();
        return pendingKey.Task;
    }

    /// <summary>Waits with the pointer at the cursor, which a space replaces once a key arrives.</summary>
    private async Task<ushort> KeyAtCursor()
    {
        Screen.Put(CursorMark);
        var key = await NextKey();
        Screen.Put(' ');
        return key;
    }

    private async Task WaitForSpace()
    {
        Screen.Write(PromptRow, 12, text["press-space"]);
        Expects = Ultima3StartupInput.Space;
        while ((byte)await NextKey() != ' ') { }
    }

    private void Refuse() => events.Enqueue(new Ultima3SoundEvent(Refused));

    /// <summary>Takes one of a list of letters, prints its word and waits for Enter. Erasing asks again.</summary>
    private async Task<char> Choose(int row, int column, string list)
    {
        var keys = text[list + "-keys"];
        Screen.Cursor = (row, column);
        ChoiceKeys = keys;
        while (true)
        {
            Expects = Ultima3StartupInput.Choice;
            var character = (byte)await KeyAtCursor();
            if (character is >= (byte)'a' and <= (byte)'z')
                character -= 0x20;
            var index = character == 0 ? -1 : keys.IndexOf((char)character);
            if (index < 0)
            {
                Refuse();
                continue;
            }
            var word = text[$"{list}-{index}"];
            Screen.Write(word);
            Expects = Ultima3StartupInput.Confirm;
            while (true)
            {
                var key = await KeyAtCursor();
                if (key == Enter)
                    return (char)character;
                if (key is LeftArrow or Backspace)
                    break;
                Refuse();
            }
            Screen.Write(row, column, new string(' ', word.Length));
            Screen.Cursor = (row, column);
        }
    }

    /// <summary>Reads a line into a buffer and returns its length. Erased characters leave a space behind.</summary>
    private async Task<int> ReadLine(Memory<byte> buffer, Ultima3StartupInput kind = Ultima3StartupInput.Text)
    {
        Expects = kind;
        var length = 0;
        while (true)
        {
            var key = await KeyAtCursor();
            var character = (byte)key;
            if (key is Backspace or ControlBackspace or LeftArrow)
            {
                if (length == 0)
                {
                    Refuse();
                    continue;
                }
                Screen.Write("\b");
                buffer.Span[--length] = (byte)' ';
            }
            else if (key == Enter)
                return length;
            else if (character is < 0x20 or >= 0x80 || length == buffer.Length)
                Refuse();
            else
            {
                buffer.Span[length++] = character;
                Screen.Write(((char)character).ToString());
            }
        }
    }

    /// <summary>Asks for a number of two digits until one is given. Returns it in packed decimal.</summary>
    private async Task<byte> ReadNumber()
    {
        var start = Screen.Cursor;
        while (true)
        {
            Screen.Write(start.Row, start.Column, "  ");
            Screen.Cursor = start;
            var digits = new byte[2];
            var length = await ReadLine(digits, Ultima3StartupInput.Number);
            var typed = digits.AsSpan(0, length).TrimStart((byte)' ');
            // The reader takes hexadecimal digits and stops at anything else, but only decimal ones are accepted.
            byte number = 0;
            var count = 0;
            var isDecimal = true;
            foreach (var digit in typed)
            {
                if (!char.IsAsciiHexDigit((char)digit))
                    break;
                isDecimal &= char.IsAsciiDigit((char)digit);
                number = (byte)(number << 4 | digit & 15);
                count++;
            }
            if (count > 0 && isDecimal)
                return number;
            Refuse();
        }
    }
}
