namespace OpenSosaria.Core;

/// <summary>
/// Ultima V's rules. Each command is written in order, as one routine that awaits its keys. Continuations run on the host's
/// thread. Pauses and sounds are events: the host lets them pass before it gives the next key. Addresses in comments are
/// in the program map, docs/re/ultima5/program-map.md.
/// </summary>
public sealed partial class Ultima5Session
{
    private readonly Queue<Ultima5Event> events = new();
    private readonly IUltima5Files files;
    private readonly Ultima5Text text;
    private readonly Ultima5Rules rules;
    private TaskCompletionSource<ushort>? pendingKey;
    private Task? running;

    /// <param name="seed">What the generator starts from.</param>
    public Ultima5Session(IUltima5Files files, Ultima5Text text, Ultima5Rules rules, ushort seed) : this(files, text, rules, new Ultima5Random(seed)) { }

    internal Ultima5Session(IUltima5Files files, Ultima5Text text, Ultima5Rules rules, Ultima5Random random)
    {
        (this.files, this.text, this.rules, Random) = (files, text, rules, random);
        for (var tile = 0; tile < State.Frames.Length; tile++)
            State.Frames[tile] = (byte)tile;
    }

    internal Ultima5Random Random { get; }
    /// <summary>The state of the noise's own generator (545c).</summary>
    internal ushort NoiseState { get; set; }
    public Ultima5State State { get; } = new();
    /// <summary>What the program draws with (52c8). It chooses some colours by it.</summary>
    public Ultima5Adapter Adapter { get; init; } = Ultima5Adapter.Ega;
    /// <summary>The edition whose layout the display shows.</summary>
    public Ultima5Layout Layout { get; init; }
    private bool HasTownsLayout => Layout == Ultima5Layout.FmTowns;
    public bool SoundOn { get; internal set; } = true;
    /// <summary>The time of day, for the seeds the program takes from it (2056).</summary>
    public Func<TimeOnly> Clock { get; init; } = () => TimeOnly.FromDateTime(DateTime.Now);
    public Ultima5Wait Waiting { get; private set; }
    public Ultima5Input Expects { get; private set; }
    /// <summary>
    /// The keys a choice takes: letters, digits, and those that leave it. For a question with yes and no it is empty if it takes no others,
    /// and for a list it holds the keys that are not the same in all lists.
    /// </summary>
    public string ChoiceKeys { get; private set; } = "";
    /// <summary>Whether a key typed ahead is kept for the next wait (538c).</summary>
    public bool KeepsKeys { get; internal set; }

    /// <summary>Runs until the first key is needed.</summary>
    internal void Start(Func<Task> routine)
    {
        if (running is not null)
            throw new InvalidOperationException("The session has already started.");
        running = routine();
        ThrowIfFailed();
    }

    /// <summary>Gives the waiting routine a key and runs it until it needs another.</summary>
    public void Press(ushort key)
    {
        if (Waiting == Ultima5Wait.None)
            throw new InvalidOperationException("The session is not waiting for a key.");
        if (showsCursor)
        {
            TurnCursor();
            PutInPlace((byte)' ');
        }
        Resume(key);
    }

    /// <summary>
    /// One turn of the loop that waits for a key, 18.2 to the second. It turns the cursor, and where the program keeps
    /// the view alive meanwhile, it draws it again. A wait that is over ends without a key.
    /// </summary>
    public void Tick()
    {
        if (Waiting == Ultima5Wait.None)
            throw new InvalidOperationException("The session is not waiting.");
        if (showsCursor)
            TurnCursor();
        if (Waiting == Ultima5Wait.Key && (State.Location < FirstDungeon || State.IsInFight))
            Redraw();
        idle?.Invoke();
        if (turnsLeft > 0 && --turnsLeft == 0)
            Resume(0);
    }

    private const byte FirstCursor = 5, CursorFrames = 4;
    /// <summary>The step of the turning cursor (540c).</summary>
    internal byte CursorStep { get; set; }
    private bool showsCursor;
    private int turnsLeft;
    private Action? idle;
    /// <summary>Whether it waits a set time that a key only cuts short, and asks for nothing.</summary>
    public bool OnlyPauses => turnsLeft > 0 && !showsCursor;

    private void TurnCursor()
    {
        PutInPlace((byte)(FirstCursor + CursorStep));
        if (++CursorStep >= CursorFrames)
            CursorStep = 0;
    }

    private void Resume(ushort key)
    {
        var waiting = pendingKey!;
        pendingKey = null;
        Waiting = Ultima5Wait.None;
        waiting.SetResult(key);
        ThrowIfFailed();
    }

    private void ThrowIfFailed()
    {
        if (running is { IsFaulted: true })
            running.GetAwaiter().GetResult();
    }

    public IReadOnlyList<Ultima5Event> TakeEvents()
    {
        Ultima5Event[] taken = [.. events];
        events.Clear();
        return taken;
    }

    private void Report(Ultima5Event value) => events.Enqueue(value);

    /// <summary>
    /// A key with the screen at rest (routine 1dda), or 0 after a number of turns if one is given. The loops that show
    /// something of their own while they wait give it as `meanwhile`.
    /// </summary>
    internal Task<ushort> ReadKey(Ultima5Input input = Ultima5Input.AnyKey, string keys = "", int turns = 0, bool cursor = true, Action? meanwhile = null)
    {
        (turnsLeft, showsCursor, idle) = (turns, cursor, meanwhile);
        return Wait(Ultima5Wait.StillKey, input, keys);
    }

    private Task<ushort> Wait(Ultima5Wait wait, Ultima5Input input, string keys)
    {
        pendingKey = new TaskCompletionSource<ushort>();
        (Waiting, Expects, ChoiceKeys) = (wait, input, keys);
        return pendingKey.Task;
    }

    /// <summary>
    /// A key while the view moves on (routine 266c), as a capital. The arrows give 1 to 4, and the control characters with those
    /// codes give FB to FE.
    /// </summary>
    internal async Task<int> ReadCommandKey(Ultima5Input input, string keys = "")
    {
        (turnsLeft, showsCursor, idle) = (0, true, null);
        // Its slower screen spares the Tandy the creatures in the first redraw of each wait.
        if (Adapter == Ultima5Adapter.Tandy)
            State.Animates = 0xFF;
        var key = Ultima5Keys.UpperCase(await Wait(Ultima5Wait.Key, input, keys));
        const int control = 0xFA;
        if (key < Ultima5Keys.Block)
            return key < 5 ? key + control : key;
        return (byte)key switch
        {
            (byte)'1' => 0xD4,
            (byte)'2' => South,
            (byte)'3' => 0xD6,
            (byte)'4' => West,
            (byte)'6' => East,
            (byte)'7' => 0xD3,
            (byte)'8' => North,
            (byte)'9' => 0xD5,
            var code => code
        };
    }

    /// <summary>Escape, for <see cref="ChoiceKeys"/>.</summary>
    private const string EscapeKey = "\u001b";
    internal const int West = 1, East = 2, North = 3, South = 4;
    internal const byte FirstDungeon = 0x21, FirstFight = 0x80;

    /// <summary>Waits a number of the timer's ticks (routine 20fa).</summary>
    private void Pause(int ticks) => Report(new Ultima5PauseEvent(ticks));
    /// <summary>Waits by counting (routine 20c8).</summary>
    private void Count(int count, int shift = 1) => Report(new Ultima5CountEvent(count, shift));

    /// <summary>A seed from the time of day (routine 2056).</summary>
    internal ushort TimeSeed()
    {
        var time = Clock();
        var late = (time.Second << 3 & 0xFF) << 8 | time.Millisecond / 10;
        var early = (time.Hour << 1 & 0xFF) << 8 | time.Minute << 2 & 0xFF;
        return (ushort)((late + early ^ 0x91EB) & 0xFFF);
    }

    /// <summary>
    /// Random pitches (routine 223c). They come from a generator of their own, which moves on whether the sound is on or
    /// not.
    /// </summary>
    internal void Noise(int highest, int length, int step)
    {
        Report(new Ultima5NoiseEvent(highest, length, step, NoiseState, SoundOn));
        for (var passed = 0; passed < length; passed += step)
            NoiseState = Ultima5Random.Stir(NoiseState);
    }

    /// <summary>A tone of changing width (routine 2192).</summary>
    internal void Sweep(int step, int start, int count, int delay, int added) =>
        Report(new Ultima5SweepEvent(step, start, count, delay, added, SoundOn));

    private void StartTone(int frequency)
    {
        if (SoundOn)
            Report(new Ultima5ToneEvent(frequency));
    }

    private void EndTone() => Report(new Ultima5SilenceEvent());

    /// <summary>A tone for a time (routine 22c0).</summary>
    private void Tone(int time, int frequency)
    {
        StartTone(frequency);
        Count(time);
        EndTone();
    }

    /// <summary>A tone that slides from one frequency to another (routine 43ae).</summary>
    private void Slide(int from, int to, int step, int length)
    {
        var change = (short)(to - from) * step;
        for (var passed = 0; passed < length; passed += step)
        {
            StartTone(from);
            Count(step);
            from += (short)change / length;
        }
        EndTone();
    }

    /// <summary>Steps of the party (routine 433e).</summary>
    private void SoundSteps()
    {
        Noise(1000, 25, 1);
        Count(20);
        Noise(1500, 25, 1);
    }

    /// <summary>Three short tones and a long one (routine 4368).</summary>
    private void SoundFanfare()
    {
        for (var i = 0; i < 3; i++)
            Sweep(6, 300, 0x2A30, 1, 0x11F8);
        Sweep(3, 300, 0x5460, 1, 0x17D4);
    }
}
