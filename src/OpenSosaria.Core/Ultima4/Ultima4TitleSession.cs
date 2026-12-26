namespace OpenSosaria.Core;

/// <summary>
/// The introduction, the menu and the new game (TITLE.EXE). It is written in order, as one routine that awaits its pauses and
/// keys. Continuations run on the host's thread. Addresses are in docs/re/ultima4/title.md.
/// </summary>
public sealed partial class Ultima4TitleSession
{
    private const ushort Enter = 0x1C0D, Backspace = 0x0E08, ControlBackspace = 0x0E7F, Left = 0x4B00, ControlC = 0x2E03;
    private const byte Refused = 1;
    private const string TitleSheet = "TITLE.EGA", FigureSheet = "ANIMATE.EGA";
    private readonly Queue<Ultima4Event> events = new();
    private readonly Queue<ushort> keys = new();
    private readonly IUltima4Files files;
    private readonly Ultima4Text text;
    private readonly Ultima4TitleRules rules;
    private readonly Ultima4Random random;
    private TaskCompletionSource? step;
    private Task? running;
    private double elapsed, owed;

    internal Ultima4TitleSession(IUltima4Files files, Ultima4Text text, Ultima4TitleRules rules, Ultima4Random random) =>
        (this.files, this.text, this.rules, this.random) = (files, text, rules, random);

    /// <summary>The map of what was seen, or null when the player does without.</summary>
    public Automap? Automap { get; set; }
    public Ultima4TitleWait Waiting { get; private set; }
    public Ultima4TitleOutcome Outcome { get; private set; }
    public Ultima4TitleInput Expects { get; private set; }
    /// <summary>How long the original needs for what was reported last, until <see cref="Continue"/>.</summary>
    public TimeSpan Pause { get; private set; }
    /// <summary>The program's measure of the machine (692e), as in <see cref="Ultima4Session.Speed"/>.</summary>
    public int Speed { get; init; } = 8;
    /// <summary>Reads the seconds of the clock. Set only to replay the original.</summary>
    internal Func<int>? Clock { get; init; }
    /// <summary>Whether a typed key is there at this look. Set only to replay the original.</summary>
    internal Func<bool>? KeyIsThere { get; init; }
    internal int KeysWaiting => keys.Count;
    internal Ultima4Random Random => random;
    /// <summary>The looks at the keyboard that a new party is given.</summary>
    internal uint Polls { get; private set; }

    /// <summary>Plays the introduction and then the menu, until the player leaves for Britannia.</summary>
    public void Play() => Start(RunTitle);

    internal void Start(Func<Task> routine)
    {
        if (running is not null)
            throw new InvalidOperationException("The title has already started.");
        running = routine();
        Settle();
    }

    /// <summary>Types a key. It is noticed at the next look at the keyboard.</summary>
    public void Press(ushort key) => keys.Enqueue(key);

    /// <summary>Goes on after <see cref="Pause"/>.</summary>
    public void Continue()
    {
        var waiting = step ?? throw new InvalidOperationException("The title is not waiting.");
        step = null;
        Waiting = Ultima4TitleWait.None;
        waiting.SetResult();
        Settle();
    }

    public IReadOnlyList<Ultima4Event> TakeEvents()
    {
        Ultima4Event[] taken = [.. events];
        events.Clear();
        return taken;
    }

    private void Settle()
    {
        if (running is { IsFaulted: true })
            running.GetAwaiter().GetResult();
    }

    private void Report(Ultima4Event value) => events.Enqueue(value);

    /// <summary>Whether <see cref="Ultima4TitleMomentEvent"/> is reported, for a host with another edition's sound.</summary>
    public bool ReportsMoments { get; set; }

    private void Mark(Ultima4TitleMoment moment)
    {
        if (ReportsMoments)
            Report(new Ultima4TitleMomentEvent(moment));
    }

    // Time, in microseconds, measured on a 10 MHz AT, for which the speed is 8. See title.md, "Time". How long a picture takes
    // is up to the disk.
    private const double ByteTime = 1.25, RowTime = 7.2, TileTime = 212, HiddenTileTime = 109, DissolveByteTime = 18.3, PointTime = 24.4,
        LoopTime = 4, LookTurnTime = 565, BusyLoopTime = 2.7, PictureTime = 350_000;

    private void Spend(double microseconds) => owed += microseconds;

    /// <summary>Lets the host show what was reported, for as long as the original took for it.</summary>
    private Task Turn(double microseconds = 0, Ultima4TitleWait wait = Ultima4TitleWait.Pause)
    {
        owed += microseconds;
        elapsed += owed;
        Pause = TimeSpan.FromMicroseconds(owed);
        owed = 0;
        Waiting = wait;
        step = new TaskCompletionSource();
        return step.Task;
    }

    private int Seconds() => Clock?.Invoke() ?? (int)(elapsed / 1_000_000 % 60);

    /// <summary>Looks for a key (3241). Without one the figures may move.</summary>
    private bool HasKey()
    {
        random.Next();
        Polls++;
        if (KeyIsThere?.Invoke() != false && keys.TryPeek(out var key))
        {
            if (key is not (0 or ControlC))
                return true;
            keys.Dequeue();
        }
        MoveFigures();
        return false;
    }

    /// <summary>A short pause that a waiting key leaves out (02a3).</summary>
    private Task ShortPause(int length) => HasKey() ? Turn() : Turn(length * Speed * LoopTime);

    /// <summary>Waits for the clock to turn a number of seconds, or a key (3149).</summary>
    private async Task PauseSeconds(int seconds)
    {
        const int minute = 60;
        BeginPointer();
        var end = Seconds() + seconds;
        if (end >= minute)
        {
            end -= minute;
            if (HasKey())
                return;
        }
        while (!HasKey())
        {
            MoveFigures();
            TurnPointer();
            if (Seconds() == end)
                break;
            await Turn(LookTurnTime);
        }
        HidePointer();
    }

    /// <summary>Waits for a key and takes it (3270).</summary>
    private async Task<ushort> ReadKey(Ultima4TitleInput input = Ultima4TitleInput.AnyKey)
    {
        Expects = input;
        BeginPointer();
        // The clock is read once before the loop and once in each turn of it.
        _ = Clock?.Invoke();
        if (!HasKey())
        {
            while (!HasKey())
            {
                MoveFigures();
                TurnPointer();
                _ = Clock?.Invoke();
                await Turn(LookTurnTime, Ultima4TitleWait.Key);
            }
            HidePointer();
        }
        return keys.Dequeue();
    }

    /// <summary>Takes the keys typed so far (3280).</summary>
    private async Task ForgetKeys()
    {
        while (HasKey())
            await ReadKey();
    }

    private void Refuse() => Report(new Ultima4SoundEvent(Refused));

    // Text
    private const int TextRow = 19, PointerFrames = 4, PictureRest = 0xE9, FiguresRest = 0xC8;
    private const char FirstPointer = '\u001c';
    private int row, column, pointerWait, pointerRest, drawingRest;
    private byte pointerFrame;
    private bool hasPointer;

    private void Put(char character)
    {
        if (character == '\b')
        {
            Report(new Ultima4TextEvent(row, --column, " "));
            return;
        }
        Report(new Ultima4TextEvent(row, column++, character.ToString()));
    }

    /// <summary>Text with its own line ends, which start again at the left edge (261d).</summary>
    private void Print(string value)
    {
        foreach (var character in value)
            if (character == '\n')
                (row, column) = (row + 1, 0);
            else
                Put(character);
    }

    private void PrintAt(int atRow, int atColumn, string name)
    {
        (row, column) = (atRow, atColumn);
        foreach (var character in text[name])
            Put(character);
    }

    private void BeginPointer() => (pointerWait, pointerRest) = (1, drawingRest);

    /// <summary>Turns the pointer at the cursor. Its pace changes with the figures, as they take the time of the loop.</summary>
    private void TurnPointer()
    {
        if (!hasPointer)
            return;
        if (pointerRest == drawingRest)
        {
            if (--pointerWait != 0)
                return;
            pointerFrame = (byte)(pointerFrame - 1 & PointerFrames - 1);
            Report(new Ultima4TextEvent(row, column, ((char)(FirstPointer + pointerFrame)).ToString()));
        }
        pointerWait = (drawingRest + 1) * Speed;
        pointerRest = drawingRest;
    }

    private void HidePointer()
    {
        if (hasPointer)
            Report(new Ultima4TextEvent(row, column, " "));
    }

    /// <summary>A typed line of fewer than a number of characters, without the spaces around it (2656).</summary>
    private async Task<string> ReadLine(int length)
    {
        var typed = new System.Text.StringBuilder();
        while (true)
        {
            var key = await ReadKey(Ultima4TitleInput.Name);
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
            else if ((byte)key is >= 0x20 and < 0x80 && typed.Length < length - 1)
            {
                typed.Append((char)(byte)key);
                Put((char)(byte)key);
                continue;
            }
            Refuse();
        }
    }
}
