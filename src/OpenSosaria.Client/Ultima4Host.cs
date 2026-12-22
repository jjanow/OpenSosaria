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
    /// Turns a second of the loop that waits for a key. Each draws the view twice. A redraw takes about 26,000 instructions and
    /// 8,000 accesses to the screen's memory; the time is worked out from that. [~]
    /// </summary>
    internal const int TicksPerSecond = 28;
    private const double RedrawTime = 0.0175;
    private const int Speed = 8;
    /// <summary>Microseconds for each byte of the dissolving title and each row of a shaking view.</summary>
    private const double DissolveByteTime = 24, ShakeRowTime = 25;
    private const int ShakeRows = 173, Shakes = 4;
    /// <summary>One step of the slow picture, which waits 65,536 turns of a loop.</summary>
    private const double RevealTime = 0.065;
    private const string StartPicture = "START";
    private const byte NoPartyCue = 8;
    private const int NoPartyRow = 8, NoPartyColumn = 12, NoPartySeconds = 3;
    /// <summary>A PC keeps fifteen keys typed ahead.</summary>
    private const int KeyBufferSize = 15;

    private readonly Ultima4DosModule module;
    private readonly IUltima4Files files;
    private readonly Ultima4Screen screen;
    private readonly Func<int[], TimeSpan> play;
    private readonly Func<byte[]> seed;
    private readonly Func<byte> random;
    private readonly Ultima4Painter painter;
    private readonly Queue<Action> work = new();
    private readonly Queue<ushort> keys = new();
    private Ultima4TitleView titleView;
    private bool waiting, cutDelay;
    private double now, freeAt, nextTick;

    /// <param name="play">Sounds periods of the speaker and tells how long they last.</param>
    /// <param name="seed">Gives the sixteen bytes of the clock that a program starts its generator with.</param>
    /// <param name="random">The display driver's own generator.</param>
    internal Ultima4Host(Ultima4DosModule module, IUltima4Files files, Ultima4Screen screen, Func<int[], TimeSpan> play,
        Func<byte[]> seed, Func<byte> random)
    {
        (this.module, this.files, this.screen, this.play, this.seed, this.random) = (module, files, screen, play, seed, random);
        painter = new(screen, module, random);
        titleView = new(screen, module, random);
        ShowTitle();
    }

    /// <summary>The title while it runs, and otherwise null.</summary>
    internal Ultima4TitleSession? Title { get; private set; }
    /// <summary>The game while it runs. It stays after a <see cref="Failure"/>.</summary>
    internal Ultima4Session? Session { get; private set; }
    /// <summary>Why the game could not go on. What was saved is still there.</summary>
    internal string? Failure { get; private set; }
    /// <summary>The game has come to its end and shows its last screen.</summary>
    internal bool HasEnded => Session is { Waiting: Ultima4Wait.None } && work.Count == 0;
    /// <summary>The cell of the view that directions start from: the middle, or in a fight the character whose turn it is.</summary>
    internal (int Row, int Column) StandingCell =>
        Session is { Scene: Ultima4Scene.Combat or Ultima4Scene.Camp or Ultima4Scene.DungeonRoom } && painter.Marked is { } marked ?
            marked : (Ultima4Screen.ViewSize / 2, Ultima4Screen.ViewSize / 2);
    /// <summary>Whether keys are typed ahead.</summary>
    internal bool HasKeys => keys.Count > 0;

    /// <summary>Starts TITLE.EXE. What is saved stays.</summary>
    internal void ShowTitle()
    {
        Reset();
        titleView = new(screen, module, random);
        Title = module.CreateTitle(files, seed());
        Try(Title.Play);
        TakeTitleEvents();
    }

    /// <summary>Starts AVATAR.EXE, which goes on with the saved game.</summary>
    internal void LoadGame()
    {
        Reset();
        screen.AddPicture(painter.Picture(StartPicture));
        Try(() => Session = module.CreateSession(files, seed(), TicksPerSecond));
        if (Session is not { } session)
            return;
        if (session.HasParty)
        {
            Try(session.Play);
            TakeEvents();
            return;
        }
        Session = null;
        screen.Clear();
        var row = NoPartyRow;
        foreach (var line in module.GameText()["no-party"].Split('\n'))
            painter.Show(new Ultima4TextEvent(row++, NoPartyColumn, line));
        Play(new(NoPartyCue));
        work.Enqueue(() => Spend(NoPartySeconds));
        work.Enqueue(ShowTitle);
    }

    private void Reset()
    {
        (Title, Session, Failure) = (null, null, null);
        (waiting, cutDelay, freeAt) = (false, false, now);
        work.Clear();
        keys.Clear();
        screen.Clear();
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
        while (now >= freeAt && Step()) { }
    }

    /// <summary>Starts from now if the last work ended while nothing was going on, and otherwise follows on.</summary>
    private void Spend(double seconds) => freeAt = Math.Max(freeAt, now - 1.0 / 30) + seconds;

    private void Play(Ultima4SoundEvent sound)
    {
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
            (waiting, cutDelay, nextTick) = (true, false, Math.Max(freeAt, now - 1.0 / 30));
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
        if (now < nextTick)
            return false;
        nextTick = Math.Max(nextTick, now - 1.0 / 30) + 1.0 / TicksPerSecond;
        painter.Blink();
        Try(() => waiting = !session.TickEndsWait());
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
        if (value is Ultima4SoundEvent sound)
            Play(sound);
        titleView.Show(value);
        // The title counts the time of the dissolve itself.
        if (value is Ultima4TitleDissolveEvent)
            play(Ultima4Speaker.Rattle(titleView.Hiss, DissolveByteTime));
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
            case Ultima4ShakeEvent: Shake(); break;
            case Ultima4PictureEvent { Revealed: true } picture: Reveal(painter.Picture(picture.Name)); break;
            default:
                painter.Show(value);
                if (value is Ultima4ViewEvent or Ultima4DungeonViewEvent)
                    Spend(RedrawTime);
                break;
        }
    }

    /// <summary>The view goes up and down again four times (095e). What follows waits.</summary>
    private void Shake() => DoFirst(Enumerable.Range(0, 2 * Shakes).Select(step => (Action)(() =>
    {
        screen.Shake(isDown: step % 2 != 0);
        // Even without sound the routine takes its time.
        var toggles = Enumerable.Range(0, ShakeRows).Select(_ => Session!.SoundOn && (random() & 1) != 0).ToArray();
        play(Ultima4Speaker.Rattle(toggles, ShakeRowTime));
        Spend(ShakeRows * ShakeRowTime / 1_000_000);
    })));

    /// <summary>A picture that appears in steps.</summary>
    private void Reveal(byte[] picture) => DoFirst(Enumerable.Range(1, Ultima4Screen.RevealSteps).Select(step => (Action)(() =>
    {
        screen.Reveal(picture, step);
        Spend(RevealTime);
    })));

    private void DoFirst(IEnumerable<Action> steps)
    {
        Action[] rest = [.. work];
        work.Clear();
        foreach (var step in steps.Concat(rest))
            work.Enqueue(step);
    }
}
