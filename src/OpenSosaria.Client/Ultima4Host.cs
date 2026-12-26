using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// Plays the title and the game at the pace of a 10 MHz AT: what they report is shown and sounded in turn, and only then does
/// play go on. It needs no window. See docs/re/ultima4/screen.md.
/// </summary>
internal sealed class Ultima4Host
{
    /// <summary>
    /// A turn of the loop that waits for a key, besides what is drawn in it; in a dungeon, where a redraw in which nothing changes
    /// still takes time; and of the shorter loop that only looks at the keyboard while a page or a map is shown. These times
    /// and the next were measured: docs/re/ultima4/measuring.md.
    /// </summary>
    private const double LoopTime = 0.0006, DungeonLoopTime = 0.0045, QuietLoopTime = 0.000263;
    private const int Speed = 8;
    /// <summary>The rows of a view that shakes. Each may switch the speaker.</summary>
    internal const int ShakeRows = 173;
    private const byte NoPartyCue = 8;
    private const int NoPartyRow = 8, NoPartyColumn = 12, NoPartySeconds = 3;
    /// <summary>A PC keeps fifteen keys typed ahead.</summary>
    private const int KeyBufferSize = 15;

    private readonly Ultima4DosModule module;
    private readonly IUltima4Files files;
    private readonly IUltima4Display display;
    private readonly Func<int[], TimeSpan> play;
    private readonly Func<byte[]> seed;
    private readonly Func<byte> random;
    private readonly Ultima4AmigaSound? amiga;
    private readonly Queue<Action> work = new();
    private readonly Queue<ushort> keys = new();
    private bool waiting, cutDelay;
    private double now, freeAt, lastTick;

    /// <param name="play">Sounds periods of the speaker and tells how long they last.</param>
    /// <param name="seed">Gives the sixteen bytes of the clock that a program starts its generator with.</param>
    /// <param name="random">The display driver's own generator.</param>
    /// <param name="amiga">The Amiga edition's music and effects, instead of the speaker.</param>
    internal Ultima4Host(Ultima4DosModule module, IUltima4Files files, Ultima4Screen screen, Func<int[], TimeSpan> play,
        Func<byte[]> seed, Func<byte> random, Ultima4AmigaSound? amiga = null) :
        this(module, files, new Ultima4DosDisplay(screen, module, random), play, seed, random, amiga) { }

    internal Ultima4Host(Ultima4DosModule module, IUltima4Files files, IUltima4Display display, Func<int[], TimeSpan> play,
        Func<byte[]> seed, Func<byte> random, Ultima4AmigaSound? amiga = null)
    {
        (this.module, this.files, this.display, this.play, this.seed, this.random) = (module, files, display, play, seed, random);
        this.amiga = amiga;
        ShowTitle();
    }

    /// <summary>The map of what is seen, or null.</summary>
    internal Automap? Automap
    {
        get;
        set
        {
            field = value;
            Title?.Automap = value;
            Session?.UseAutomap(value);
        }
    }

    /// <summary>The title while it runs, and otherwise null.</summary>
    internal Ultima4TitleSession? Title { get; private set; }
    /// <summary>The game while it runs. It stays after a <see cref="Failure"/>.</summary>
    internal Ultima4Session? Session { get; private set; }
    /// <summary>Why the game could not go on. What was saved is still there.</summary>
    internal string? Failure { get; private set; }
    /// <summary>The game has come to its end and shows its last screen.</summary>
    internal bool HasEnded => Session is { Waiting: Ultima4Wait.None } && work.Count == 0;
    /// <summary>
    /// A key is waited for, while the view moves on, or nothing more comes. While something else is shown or sounded, or a delay runs, the player
    /// waits for the program.
    /// </summary>
    internal bool KeepsTime => Failure is not null || (Title is { } title ? title.Waiting == Ultima4TitleWait.Key :
        HasEnded || waiting && Session is { Waiting: not Ultima4Wait.Delay });
    /// <summary>The cell of the view that directions start from: the middle, or in a fight the character whose turn it is.</summary>
    internal (int Row, int Column) StandingCell =>
        Session is { Scene: Ultima4Scene.Combat or Ultima4Scene.Camp or Ultima4Scene.DungeonRoom } && display.Marked is { } marked ?
            marked : (Ultima4Screen.ViewSize / 2, Ultima4Screen.ViewSize / 2);
    /// <summary>Whether keys are typed ahead.</summary>
    internal bool HasKeys => keys.Count > 0;

    /// <summary>Starts TITLE.EXE. What is saved stays.</summary>
    internal void ShowTitle()
    {
        Reset();
        display.BeginTitle();
        Title = module.CreateTitle(files, seed());
        Title.ReportsMoments = amiga is not null;
        Title.Automap = Automap;
        Try(Title.Play);
        TakeTitleEvents();
    }

    /// <summary>Starts AVATAR.EXE, which goes on with the saved game.</summary>
    internal void LoadGame()
    {
        Reset();
        display.BeginGame();
        Try(() => Session = module.CreateSession(files, seed()));
        if (Session is not { } session)
            return;
        session.ReportsMusic = amiga is not null;
        if (session.HasParty)
        {
            session.UseAutomap(Automap);
            Try(session.Play);
            TakeEvents();
            return;
        }
        Session = null;
        display.Clear();
        var row = NoPartyRow;
        foreach (var line in module.GameText()["no-party"].Split('\n'))
            display.Show(new Ultima4TextEvent(row++, NoPartyColumn, line));
        Play(new(NoPartyCue));
        work.Enqueue(() => Spend(NoPartySeconds));
        work.Enqueue(ShowTitle);
    }

    private void Reset()
    {
        (Title, Session, Failure) = (null, null, null);
        Automap?.Close();
        (waiting, cutDelay, freeAt) = (false, false, now);
        work.Clear();
        keys.Clear();
        display.Clear();
        amiga?.StopMusic();
    }

    internal void Type(ushort key)
    {
        if (Title is not null)
            Title.Press(key);
        else if (Session is not null && keys.Count < KeyBufferSize)
            keys.Enqueue(key);
    }

    /// <summary>Lets time pass and does what the program does in it.</summary>
    internal void Advance(double seconds)
    {
        now += seconds;
        display.Advance(seconds);
        while (now >= freeAt && Step()) { }
    }

    /// <summary>Starts from now if the last work ended while nothing was going on, and otherwise follows on.</summary>
    private void Spend(double seconds) => freeAt = Math.Max(freeAt, now - 1.0 / 30) + seconds;

    private void Play(Ultima4SoundEvent sound)
    {
        if (amiga is not null)
        {
            Spend(amiga.Play(sound));
            return;
        }
        var next = 0;
        Spend(play(Ultima4Speaker.Periods(sound.Cue, sound.Argument, Speed, () => sound.Pitches[next++])).TotalSeconds);
    }

    /// <summary>The next piece of work. False when there is none before more time or a key.</summary>
    private bool Step()
    {
        if (work.TryDequeue(out var next))
        {
            next();
            return true;
        }
        if (Failure is not null)
            return false;
        if (Title is { } title)
        {
            if (title.Outcome != Ultima4TitleOutcome.None)
                LoadGame();
            else
            {
                Try(title.Continue);
                TakeTitleEvents();
            }
            return true;
        }
        return Session is { Waiting: not Ultima4Wait.None } session && Wait(session);
    }

    private bool Wait(Ultima4Session session)
    {
        if (!waiting)
        {
            // The program empties the keyboard before a turn and before it waits for any key.
            if (session.Waiting is Ultima4Wait.Command or Ultima4Wait.AnyKey && !cutDelay)
                keys.Clear();
            Spend(0);
            (waiting, cutDelay, lastTick) = (true, false, freeAt);
        }
        if (keys.Count > 0)
        {
            if (session.Waiting != Ultima4Wait.Delay)
            {
                var key = keys.Dequeue();
                Run(() => session.Press(key));
                return true;
            }
            if (session.DelayEndsOnKey)
            {
                cutDelay = true;
                Run(session.CutDelay);
                return true;
            }
        }
        // The redraws of the last turn have been waited for, so the time since it is what a turn really takes.
        Spend(session.IsQuiet ? QuietLoopTime : session.Scene == Ultima4Scene.Dungeon ? DungeonLoopTime : LoopTime);
        var seconds = freeAt - lastTick;
        lastTick = freeAt;
        display.Blink();
        Try(() => waiting = !session.TickEndsWait(seconds));
        TakeEvents();
        return true;
    }

    private void Run(Action action)
    {
        waiting = false;
        Try(action);
        TakeEvents();
    }

    /// <summary>A routine that is not written, or a file that cannot be read or saved, ends this run of the game.</summary>
    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (exception is NotSupportedException or IOException or InvalidDataException or
            UnauthorizedAccessException)
        {
            Failure = exception.Message;
        }
    }

    private void TakeTitleEvents()
    {
        var title = Title!;
        foreach (var value in title.TakeEvents())
            work.Enqueue(() => ShowInTitle(value));
        var pause = title.Pause.TotalSeconds;
        work.Enqueue(() => Spend(pause));
    }

    private void ShowInTitle(Ultima4Event value)
    {
        switch (value)
        {
            case Ultima4SoundEvent sound: Play(sound); break;
            case Ultima4TitleMomentEvent moment: amiga?.Play(moment.Moment); break;
        }
        display.ShowInTitle(value);
        // The title counts the time of the dissolve itself.
        if (value is Ultima4TitleDissolveEvent && amiga is null)
            play(Ultima4Speaker.Rattle(display.Hiss, display.DissolveUnitTime));
    }

    private void TakeEvents()
    {
        foreach (var value in Session!.TakeEvents())
            work.Enqueue(() => Show(value));
    }

    private void Show(Ultima4Event value)
    {
        switch (value)
        {
            case Ultima4SoundEvent sound: Play(sound); break;
            case Ultima4MusicEvent change: amiga?.Play(change); break;
            case Ultima4DoorEvent: amiga?.PlayDoor(); break;
            case Ultima4ShakeEvent: Shake(); break;
            case Ultima4PictureEvent { Revealed: true } picture: Reveal(picture.Name); break;
            default:
                display.Show(value);
                Spend(Ultima4DrawingTime.Of(value, Session?.Scene ?? default, display.ViewTime));
                break;
        }
    }

    /// <summary>The view goes up and down again some times (095e). What follows waits.</summary>
    private void Shake() => DoFirst(display.ShakePreparation, Enumerable.Range(0, display.ShakeSteps).Select(step => (Action)(() =>
    {
        display.Shake(step);
        if (amiga is not null)
        {
            if (step == 0 && Session!.SoundOn)
                amiga.PlayShake();
            Spend(display.ShakeStepTime(step));
            return;
        }
        // Even without sound the routine takes its time.
        var toggles = Enumerable.Range(0, ShakeRows).Select(_ => Session!.SoundOn && (random() & 1) != 0).ToArray();
        play(Ultima4Speaker.Rattle(toggles, display.ShakeStepTime(step) * 1_000_000 / ShakeRows));
        Spend(display.ShakeStepTime(step));
    })));

    /// <summary>A picture that appears in steps.</summary>
    private void Reveal(string picture) => DoFirst(display.RevealPreparation, Enumerable.Range(1, display.RevealSteps).Select(step => (Action)(() =>
    {
        display.Reveal(picture, step);
        Spend(display.RevealStepTime(step));
    })));

    private void DoFirst(double preparation, IEnumerable<Action> steps)
    {
        Action[] rest = [.. work];
        work.Clear();
        if (preparation > 0)
            work.Enqueue(() => Spend(preparation));
        foreach (var step in steps.Concat(rest))
            work.Enqueue(step);
    }
}
