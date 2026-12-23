namespace OpenSosaria.Core;

/// <summary>Where play takes place, by the program's own number (946a).</summary>
public enum Ultima4Scene { Picture, Outdoors, Building, Dungeon, Combat, Camp, DungeonRoom, Shrine }

/// <summary>
/// Ultima IV's rules. Each command is written in order, as one routine that awaits its keys. Continuations run on the
/// host's thread. Addresses in comments are in the program map, docs/re/ultima4/program-map.md.
/// </summary>
public sealed partial class Ultima4Session
{
    /// <summary>The DOS key words, scan code above character. Idle passes use Space.</summary>
    public const ushort IdleKey = 0x3920;
    public const int IdleSeconds = 25;
    internal const ushort Escape = 0x011B, Enter = 0x1C0D, Space = 0x3920, Backspace = 0x0E08, ControlBackspace = 0x0E7F,
        Up = 0x4800, Down = 0x5000, Right = 0x4D00, Left = 0x4B00;
    private readonly Queue<Ultima4Event> events = new();
    private readonly IUltima4Files files;
    private readonly Ultima4Text text;
    private readonly Ultima4Rules rules;
    private TaskCompletionSource<ushort>? pendingKey;
    private Task? running;

    internal Ultima4Session(IUltima4Files files, Ultima4Text text, Ultima4Rules rules, Ultima4Random random)
    {
        (this.files, this.text, this.rules, Random) = (files, text, rules, random);
        britannia = files.Read("WORLD.MAP");
        Party = new(files.Read("PARTY.SAV"));
        Objects = new(files.Read("MONSTERS.SAV"));
    }

    /// <summary>
    /// Leaves out the rules that were decided for the manual and against the program, so that a replay of the program
    /// can be compared. See docs/differences.
    /// </summary>
    internal bool PlaysAsProgram { get; init; }
    internal Ultima4Random Random { get; }
    public Ultima4Party Party { get; }
    public Ultima4Objects Objects { get; internal set; }
    public Ultima4Scene Scene { get; internal set; } = Ultima4Scene.Outdoors;
    public bool SoundOn { get; internal set; } = true;
    /// <summary>The letter of the spell at work, or the font's blank mark (95a4), and its turns left (946e).</summary>
    public byte Aura { get; internal set; } = NoAura;
    internal const byte NoAura = 7;
    internal ushort AuraTurns { get; set; }
    /// <summary>The wind's direction, 0 west to 3 south (96f2).</summary>
    public int Wind { get; internal set; } = 1;
    /// <summary>The 11 by 11 tiles last built for the view (94b0).</summary>
    public byte[] View { get; } = new byte[121];
    public Ultima4Wait Waiting { get; private set; }
    public Ultima4Input Expects { get; private set; }
    /// <summary>The letters and digits a choice takes.</summary>
    public string ChoiceKeys { get; private set; } = "";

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
        if (Waiting is Ultima4Wait.None or Ultima4Wait.Delay)
            throw new InvalidOperationException("The session is not waiting for a key.");
        // The program looks once for each loop that notices the key: three times for a command, once elsewhere.
        for (var looks = Waiting == Ultima4Wait.Command ? 3 : 1; looks > 0; looks--)
            Look();
        if (!waitsQuietly && (Waiting == Ultima4Wait.Command || !beforeFirstLook))
            HidePointer();
        Resume(key);
    }

    /// <summary>
    /// Tells a delay that a key is down, if <see cref="DelayEndsOnKey"/>. The key stays for the next wait.
    /// </summary>
    public void CutDelay()
    {
        if (Waiting != Ultima4Wait.Delay || !DelayEndsOnKey)
            throw new InvalidOperationException("A key does not end this wait.");
        Look();
        HidePointer();
        Resume(0);
    }

    private void Resume(ushort key)
    {
        var waiting = pendingKey!;
        pendingKey = null;
        Waiting = Ultima4Wait.None;
        waiting.SetResult(key);
        ThrowIfFailed();
    }

    public IReadOnlyList<Ultima4Event> TakeEvents()
    {
        Ultima4Event[] taken = [.. events];
        events.Clear();
        return taken;
    }

    /// <summary>How often a second the host calls <see cref="Tick"/>, which is how delays are counted.</summary>
    public int TicksPerSecond { get; init; } = 18;
    /// <summary>The program's measure of the machine (8728). Animation and the moons' pace depend on it.</summary>
    public ushort Speed { get; init; } = 8;
    private double secondsLeft, tickSeconds;
    private bool isTimed;

    /// <summary>
    /// One turn of the loop that waits for a key or for time to pass (routine 16cd). It uses up random numbers, moves
    /// the moons and animates the view. A delay that is over ends, and a command that was awaited too long passes.
    /// </summary>
    public void Tick() => Tick(1.0 / TicksPerSecond);

    /// <param name="seconds">How long this turn of the loop takes, for a host whose turns differ in length.</param>
    public void Tick(double seconds)
    {
        tickSeconds = seconds;
        if (Waiting == Ultima4Wait.None)
            throw new InvalidOperationException("The session is not waiting.");
        if (waitsQuietly)
        {
            Drain();
            return;
        }
        var watchesKeys = Waiting != Ultima4Wait.Delay || DelayEndsOnKey;
        if (watchesKeys)
            Drain();
        // Without a time limit the loop looks twice before it draws again by itself.
        if (beforeFirstLook)
        {
            beforeFirstLook = false;
            return;
        }
        Redraw();
        if (watchesKeys)
            TurnPointer();
        const double rounding = 1e-6;
        if (!isTimed || (secondsLeft -= tickSeconds) > rounding)
            return;
        if (watchesKeys)
            HidePointer();
        if (Waiting == Ultima4Wait.Command)
            Drain();
        Resume(IdleKey);
    }

    private const int PointerFrames = 4, PictureRest = 0xE9;
    private const char FirstPointer = '\u001c';
    private bool beforeFirstLook;
    private int pointerWait, pointerRest, drawingRest;
    private byte pointerFrame;

    /// <summary>
    /// Turns the pointer at the cursor. Its pace is kept by the redraws, of which a picture has none that take time, so
    /// it rests longer there (0672).
    /// </summary>
    private void TurnPointer()
    {
        if (pointerRest == drawingRest)
        {
            if (--pointerWait != 0)
                return;
            pointerFrame = (byte)(pointerFrame - 1 & PointerFrames - 1);
            Report(new Ultima4TextEvent(Row, Column, ((char)(FirstPointer + pointerFrame)).ToString()));
        }
        pointerWait = (drawingRest + 1) * Speed;
        pointerRest = drawingRest;
    }

    private void HidePointer() => Report(new Ultima4TextEvent(Row, Column, " "));

    /// <summary>A look at the keyboard (routine 17c5): a number is used up and time passes.</summary>
    internal void Look()
    {
        Random.Next();
        Party.Polls++;
    }

    /// <summary>Empties the keyboard (routine 1804). The look that finds nothing draws the screen again.</summary>
    private void Drain()
    {
        Look();
        Redraw();
    }

    public int DelaySeconds { get; private set; }
    public bool DelayEndsOnKey { get; private set; }

    internal Task<ushort> ReadKey(Ultima4Input input, string keys = "", Ultima4Wait wait = Ultima4Wait.Key)
    {
        pendingKey = new TaskCompletionSource<ushort>();
        (Waiting, Expects, ChoiceKeys) = (wait, input, keys);
        beforeFirstLook = wait is Ultima4Wait.Key or Ultima4Wait.AnyKey;
        (pointerWait, pointerRest) = (1, drawingRest);
        secondsLeft = wait switch
        {
            Ultima4Wait.Command => IdleSeconds,
            Ultima4Wait.Delay => DelaySeconds,
            _ => 0
        };
        isTimed = secondsLeft > 0;
        return pendingKey.Task;
    }

    private bool waitsQuietly;

    /// <summary>
    /// Waits for a key without the pointer, while a page or a map is shown. These loops look at the keyboard by
    /// themselves, and once more to take the key.
    /// </summary>
    private async Task<ushort> ReadKeyQuietly()
    {
        var read = ReadKey(Ultima4Input.AnyKey, wait: Ultima4Wait.AnyKey);
        waitsQuietly = true;
        var key = await read;
        waitsQuietly = false;
        Look();
        return key;
    }

    private void Report(Ultima4Event value) => events.Enqueue(value);

    /// <summary>
    /// Reports a sound unless the player turned them off (routine 1d47). The noises take their pitches from the game's own
    /// generator, so that what follows depends on whether the sound is on.
    /// </summary>
    private void Sound(byte cue, int argument = 0, Ultima4Occasion occasion = Ultima4Occasion.AsCue)
    {
        const byte hurt = 6, noise = 7, hits = 10;
        if (!SoundOn)
            return;
        var pitches = new byte[cue switch
        {
            hurt or noise => 255,
            hits => (byte)argument == 0 ? 256 : (byte)argument,
            _ => 0
        }];
        for (var i = 0; i < pitches.Length; i++)
            pitches[i] = Random.Next();
        Report(new Ultima4SoundEvent(cue, (ushort)argument) { Pitches = pitches, Occasion = occasion });
    }

    /// <summary>
    /// Whether <see cref="Ultima4MusicEvent"/> and <see cref="Ultima4DoorEvent"/> are reported. The DOS edition has neither, so only a host with that of another
    /// edition wants to know.
    /// </summary>
    public bool ReportsMusic { get; set; }

    private void Play(Ultima4Music music)
    {
        if (ReportsMusic)
            Report(new Ultima4MusicEvent(music, Party.Location));
    }

    private void RestartMusic(Ultima4Music music)
    {
        Play(Ultima4Music.Silence);
        Play(music);
    }

    /// <summary>
    /// Waits a number of seconds, drawing meanwhile (routine 16cd). Its result is <see cref="IdleKey"/> when the time is over.
    /// </summary>
    private Task<ushort> Delay(int seconds, bool anyKeyEnds = false)
    {
        (DelaySeconds, DelayEndsOnKey) = (seconds, anyKeyEnds);
        return ReadKey(Ultima4Input.AnyKey, wait: Ultima4Wait.Delay);
    }

    private void ThrowIfFailed()
    {
        if (running is { IsFaulted: true })
            running.GetAwaiter().GetResult();
    }

    /// <summary>
    /// Draws the scene again (routine 3dc8). It uses up random numbers, so rules must call it where the program does.
    /// </summary>
    internal void Redraw()
    {
        drawingRest = Scene == Ultima4Scene.Picture ? PictureRest : 0;
        switch (Scene)
        {
            case Ultima4Scene.Picture: break;
            case Ultima4Scene.Outdoors: RedrawOutdoors(); break;
            case Ultima4Scene.Building: RedrawBuilding(); break;
            case Ultima4Scene.Dungeon:
                if (StandIn?.Invoke("dungeon view", 0) is null)
                    RedrawDungeon();
                break;
            case Ultima4Scene.Shrine: RedrawShrine(); break;
            default: RedrawBattle(); break;
        }
    }

    partial void RedrawDungeon();
    partial void RedrawBattle();
}
