namespace OpenSosaria.Core;

/// <summary>What the session is waiting for.</summary>
public enum Ultima3Wait
{
    /// <summary>Nothing: the session has ended.</summary>
    None,
    /// <summary>A command. The host sends <see cref="Ultima3Session.IdleKey"/> when the original's idle time passes.</summary>
    Command,
    /// <summary>One key inside a command, without a time limit.</summary>
    Key,
    /// <summary>Any key, to leave a message or a view.</summary>
    AnyKey
}

/// <summary>One thing for the host to show or play, in the order the original does it.</summary>
public abstract record Ultima3Event;
/// <summary>
/// Text for the scrolling window. A line feed starts a new line. Characters the program writes one by one (digits, what
/// is typed, a chosen word) go on past the last column; a whole string stops there.
/// </summary>
public sealed record Ultima3TextEvent(string Text, bool OneByOne = false) : Ultima3Event;
/// <summary>Spaces are written from the cursor on, which stays where it is.</summary>
public sealed record Ultima3BlankEvent(int Count) : Ultima3Event;
/// <summary>
/// A sound, by the number the DOS edition passes to its speaker dispatcher (0xF4 to 0xFF). Three cues also take the
/// word the caller leaves for them: 0xFD and 0xFC in BX, 0xF5 in DX.
/// </summary>
public sealed record Ultima3SoundEvent(byte Cue, ushort Argument = 0,
    Ultima3Occasion Occasion = Ultima3Occasion.AsCue) : Ultima3Event;
/// <summary>The status boxes are drawn again from the party as it was at that moment.</summary>
public sealed record Ultima3StatusEvent(Ultima3Party Party) : Ultima3Event;
/// <summary>The phases of the moons are written in the frame.</summary>
public sealed record Ultima3MoonsEvent(byte Trammel, byte Felucca) : Ultima3Event;
/// <summary>A character's status box flashes (0 to 3).</summary>
public sealed record Ultima3FlashMemberEvent(int Member) : Ultima3Event;
/// <summary>The program waits, in units of the original's own delay loop.</summary>
public sealed record Ultima3DelayEvent(int LoopCount) : Ultima3Event;

/// <summary>The files a session reads and writes, by their DOS names.</summary>
public interface IUltima3Files
{
    byte[] Read(string name);
    void Write(string name, ReadOnlySpan<byte> content);
}

/// <summary>Ultima III's rules. Each command is written in order, as one routine that awaits its keys.</summary>
public sealed partial class Ultima3Session
{
    /// <summary>The DOS key words, scan code above character. Idle passes use Space.</summary>
    public const ushort IdleKey = 0x3920;
    private readonly Queue<Ultima3Event> events = new();
    private readonly IUltima3Files files;
    private readonly Ultima3Text text;
    private readonly Ultima3Rules rules;
    private TaskCompletionSource<ushort>? pendingKey;
    private Task? running;

    internal Ultima3Session(IUltima3Files files, Ultima3Text text, Ultima3Random random, Ultima3Rules? rules = null)
    {
        this.files = files;
        this.text = text;
        this.rules = rules ?? new Ultima3Rules(new Dictionary<string, byte[]>());
        Random = random;
        Party = new(files.Read("PARTY.ULT"));
    }

    /// <summary>
    /// Leaves out the rules that were decided for the manual and against the program, so that a replay of the
    /// program can be compared. See docs/differences.
    /// </summary>
    internal bool PlaysAsProgram { get; init; }
    /// <summary>Reports what only other editions have a sound or a song for.</summary>
    public bool ReportsOccasions { get; init; }
    /// <summary>
    /// Ztats shows a page about the character until a key is pressed, as the Amiga edition does, and not a list a line
    /// at a time. It changes nothing in the game.
    /// </summary>
    public bool ShowsCharacterPages { get; init; }
    internal Ultima3Random Random { get; }
    public Ultima3Party Party { get; }
    public Ultima3Wait Waiting { get; private set; }
    /// <summary>
    /// Whether the original shows its pointer while it waits. It does wherever a key is read at once. Commands and
    /// pauses are waited for in loops of their own, without it.
    /// </summary>
    public bool ShowsPointer { get; private set; }

    /// <summary>Runs until the first key is needed.</summary>
    internal void Start(Func<Task> routine)
    {
        if (running is not null)
            throw new InvalidOperationException("The session has already started.");
        running = routine();
        ThrowIfFailed();
    }

    /// <summary>Gives the waiting routine a key and runs it until it needs another. Runs on the caller's thread.</summary>
    public void Press(ushort key)
    {
        var waiting = pendingKey ?? throw new InvalidOperationException("The session is not waiting for a key.");
        pendingKey = null;
        Waiting = Ultima3Wait.None;
        waiting.SetResult(key);
        ThrowIfFailed();
    }

    public IReadOnlyList<Ultima3Event> TakeEvents()
    {
        Ultima3Event[] taken = [.. events];
        events.Clear();
        return taken;
    }

    private Task<ushort> ReadKey(Ultima3Wait wait = Ultima3Wait.Key, bool showsPointer = true)
    {
        // Continuations run inline, so the rules stay on the host's thread and in the original's order.
        pendingKey = new TaskCompletionSource<ushort>();
        Waiting = wait;
        ShowsPointer = showsPointer && wait == Ultima3Wait.Key;
        return pendingKey.Task;
    }

    private void Report(Ultima3Event value) => events.Enqueue(value);
    private void ReportStatus() => Report(new Ultima3StatusEvent(new(Party.ToFile())));
    private void Print(string value) => Report(new Ultima3TextEvent(value));
    private void Write(string value) => Report(new Ultima3TextEvent(value, OneByOne: true));

    /// <summary>Reports a sound unless the player turned them off. Some use up random numbers; see <see cref="DrawNoise"/>.</summary>
    private void Sound(byte cue, ushort argument = 0, Ultima3Occasion occasion = Ultima3Occasion.AsCue)
    {
        if (!SoundOn)
            return;
        Report(new Ultima3SoundEvent(cue, argument, occasion));
        DrawNoise(cue, argument);
    }

    private void ReportOccasion(Ultima3Occasion occasion)
    {
        if (ReportsOccasions)
            Report(new Ultima3OccasionEvent(occasion));
    }

    private void ThrowIfFailed()
    {
        if (running is { IsFaulted: true })
            running.GetAwaiter().GetResult();
    }
}

/// <summary>The program's own strings, imported from the player's files and looked up by a name we give them.</summary>
public sealed class Ultima3Text(IReadOnlyDictionary<string, string> strings)
{
    public string this[string name] => strings.TryGetValue(name, out var value) ? value :
        throw new InvalidDataException($"The module has no Ultima III text '{name}'.");
}
