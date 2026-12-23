using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// Plays the title and the game at the program's pace: what the session reports is shown and sounded in turn, and only then does play
/// go on. It needs no window. See docs/re/ultima5/sound.md for the times.
/// </summary>
internal sealed class Ultima5Host
{
    /// <summary>The timer's tick. A pause lasts until so many ticks have come, so its first one is short.</summary>
    internal const double Tick = 65536 / 1193181.8;
    /// <summary>
    /// The program counts how often a loop runs in a tick and makes its pauses by counting last about a millisecond a count on any computer.
    /// This is what they last on the AT of 10 MHz that Ultima IV is measured on: 20 counts take 16.39 ms.
    /// </summary>
    internal const double Count = 0.01639 / 20;
    /// <summary>A tone of the noise and a step of the sweep are parts of a count.</summary>
    private const double NoiseStep = Count / 16, SweepStep = Count / 24;
    /// <summary>A key cuts what appears dot by dot. The noise has a tone for every second dot.</summary>
    private const int DotsPerStep = 256, DotsPerTone = 2, FirstDotPitch = 240;
    private const int CracklePitch = 1500, CrackleTones = 25, CrackleWait = 45, FlameWait = 50;
    /// <summary>
    /// Drawing on that computer: a dot pair of what appears, what the flames take besides their wait, a picture of the turning logo, the tiles that
    /// move, and a turn in a dungeon's corridor, which lasts four ticks.
    /// </summary>
    private const double DotPair = 0.00028, FlameDrawing = 0.16, SpinDrawing = 0.0269, TilesMoving = 0.0235, CorridorTurn = 0.19;
    private const int CorridorTop = 14, CorridorBottom = 178;
    /// <summary>DOS keeps fifteen keys typed ahead.</summary>
    private const int KeyBufferSize = 15;

    private readonly Ultima5DosModule module;
    private readonly IUltima5Files files;
    private readonly Ultima5Display display;
    private readonly Action<IReadOnlyList<Ultima5Sound>> play;
    private readonly Queue<Action> work = new();
    private readonly Queue<ushort> keys = new();
    private readonly List<Ultima5Sound> passage = [];
    private double now, freeAt;
    private int tone;
    private ushort noise = 0x7664;

    /// <param name="play">Sounds what the speaker does.</param>
    internal Ultima5Host(Ultima5DosModule module, IUltima5Files files, Ultima5Display display, Action<IReadOnlyList<Ultima5Sound>> play)
    {
        (this.module, this.files, this.display, this.play) = (module, files, display, play);
        Restart();
    }

    internal Ultima5Session Session { get; private set; } = null!;
    /// <summary>Why the game could not go on. What was saved is still there.</summary>
    internal string? Failure { get; private set; }
    /// <summary>The program has come to its end and shows its last screen.</summary>
    internal bool HasEnded => Failure is null && Session.Waiting == Ultima5Wait.None && work.Count == 0;
    /// <summary>The cell of the view that directions start from.</summary>
    internal (int Row, int Column) StandingCell => Session.StandingCell;
    internal bool HasKeys => keys.Count > 0;
    /// <summary>Whether what was reported is still being shown.</summary>
    internal bool IsBusy => work.Count > 0 || now < freeAt;

    /// <summary>Starts the program. What is saved stays. A key given to it at once goes on with the saved game.</summary>
    internal void Restart(ushort? key = null)
    {
        (Failure, freeAt, tone) = (null, now, Ultima5Sound.Off);
        work.Clear();
        keys.Clear();
        if (key is { } typed)
            keys.Enqueue(typed);
        Session = module.CreateSession(files, (ushort)Random.Shared.Next(0x10000), display.Adapter);
        Run(Session.Begin);
    }

    internal void LoadGame() => Restart('J');

    internal void Type(ushort key)
    {
        if (keys.Count < KeyBufferSize)
            keys.Enqueue(key);
    }

    /// <summary>Lets time pass and does what the program does in it.</summary>
    internal void Advance(double seconds)
    {
        now += seconds;
        while (now >= freeAt && Step()) { }
    }

    /// <summary>The next piece of work. False when the program is over.</summary>
    private bool Step()
    {
        if (work.TryDequeue(out var next))
        {
            next();
            Sound();
            return true;
        }
        if (Failure is not null)
            return false;
        switch (Session.Waiting)
        {
            case not Ultima5Wait.None when keys.TryDequeue(out var key):
                // The program throws away what was typed ahead, unless the player wants it kept.
                if (!Session.KeepsKeys)
                    keys.Clear();
                Run(() => Session.Press(key));
                return true;
            case Ultima5Wait.Look:
                Run(Session.Tick);
                return true;
            case Ultima5Wait.None:
                return false;
            default:
                WaitTicks(1);
                Sound();
                work.Enqueue(() => Run(Session.Tick));
                return true;
        }
    }

    /// <summary>
    /// A file that cannot be read or saved ends this run of the game, and so does whatever a damaged saved game leads to: the player may bring one from DOS.
    /// </summary>
    private void Run(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Failure = exception.Message;
        }
        foreach (var value in Session.TakeEvents())
            work.Enqueue(() => Show(value));
    }

    private void Show(Ultima5Event value)
    {
        switch (value)
        {
            case Ultima5PauseEvent pause: WaitTicks(pause.Ticks); break;
            case Ultima5CountEvent count: Spend(count.Count * Count, tone); break;
            case Ultima5ToneEvent sound: tone = Ultima5Speaker.ClocksOf(sound.Frequency); break;
            case Ultima5SilenceEvent: tone = Ultima5Sound.Off; break;
            case Ultima5NoiseEvent sound: Noise(sound); break;
            case Ultima5SweepEvent sound: Sweep(sound); break;
            case Ultima5ViewEvent view: DoFirst(DrawRows(view)); break;
            case Ultima5DrawEvent { Operation: Ultima5Drawing.Dissolve, Numbers: [var left, var top, var right, var bottom, 0] }:
                DoFirst(Dissolve(left, top, right, bottom));
                break;
            case Ultima5DrawEvent { Operation: Ultima5Drawing.Flames, Numbers: [not 0, var picture] }:
                DoFirst(BurnIn(picture));
                break;
            default:
                display.Show(value);
                Spend(DrawingTime(value), tone);
                break;
        }
    }

    /// <summary>
    /// What drawing takes. The program makes up for it by waiting for whole ticks. A redraw of 64 to 67 ms makes every wait two ticks long.
    /// </summary>
    private static double DrawingTime(Ultima5Event value)
    {
        const double tile = 0.036 / 121, character = 0.000105, area = 0.0000004;
        return value switch
        {
            Ultima5ViewEvent view => view.Cells.Count(cell => cell != Ultima5ViewEvent.Hidden) * tile,
            Ultima5CharacterEvent => character,
            Ultima5DrawEvent { Operation: Ultima5Drawing.Spin } => SpinDrawing,
            Ultima5DrawEvent { Operation: Ultima5Drawing.Flow, Numbers: [] } => TilesMoving,
            Ultima5DrawEvent { Operation: Ultima5Drawing.CopyArea, Numbers: [_, CorridorTop, _, CorridorBottom, ..] } => CorridorTurn,
            Ultima5DrawEvent { Operation: Ultima5Drawing.Tile } => tile,
            Ultima5DrawEvent { Operation: Ultima5Drawing.CopyArea, Numbers: var n } => (n[2] - n[0] + 1) * (n[3] - n[1] + 1) * area,
            Ultima5DrawEvent { Operation: Ultima5Drawing.CopyPage } => Ultima5Screen.Width * Ultima5Screen.Height * area,
            _ => 0
        };
    }

    private void Spend(double seconds, int sound)
    {
        // It starts from now if the last work ended while nothing was going on, and otherwise follows on.
        freeAt = Math.Max(freeAt, now - 1.0 / 30) + seconds;
        if (seconds > 0)
            passage.Add(new(sound, seconds));
    }

    private void WaitTicks(int ticks)
    {
        var start = Math.Max(freeAt, now - 1.0 / 30);
        Spend((Math.Floor(start / Tick + 1e-6) + ticks) * Tick - start, tone);
    }

    private void Noise(Ultima5NoiseEvent sound)
    {
        var state = sound.Seed;
        for (var passed = 0; passed < sound.Length; passed += sound.Step)
            Spend(sound.Step * NoiseStep, sound.IsHeard ? NextPitch(ref state, sound.Highest) : tone);
        tone = Ultima5Sound.Off;
    }

    private static int NextPitch(ref ushort state, int highest)
    {
        const int lowest = 100;
        state = Ultima5Random.Stir(state);
        return Ultima5Speaker.ClocksOf(state % Math.Max(highest - lowest + 1, 1) + lowest);
    }

    /// <summary>The carrier is on while one number that grows is above another, so its share of the time changes.</summary>
    private void Sweep(Ultima5SweepEvent sound)
    {
        ushort value = 0, threshold = (ushort)sound.Start;
        for (var i = 0; i < (sound.Count == 0 ? 0x10000 : sound.Count); i++)
        {
            value += (ushort)sound.Added;
            var isOn = sound.IsHeard && value > threshold;
            threshold += (ushort)sound.Step;
            Spend((ushort)sound.Delay * SweepStep, isOn ? Ultima5Sound.Carrier : Ultima5Sound.Off);
        }
        tone = Ultima5Sound.Off;
    }

    /// <summary>
    /// The view is drawn in sight, row by row. What lies over it, as the sight of an aim, stays until its rows are drawn again.
    /// </summary>
    private IEnumerable<Action> DrawRows(Ultima5ViewEvent view)
    {
        for (var row = 0; row < Ultima5ViewEvent.Size; row++)
        {
            var cells = new ushort[view.Cells.Length];
            Array.Fill(cells, Ultima5ViewEvent.Hidden);
            var (start, length) = (row * Ultima5ViewEvent.Size, Ultima5ViewEvent.Size);
            view.Cells.AsSpan(start, length).CopyTo(cells.AsSpan(start));
            var part = new Ultima5ViewEvent(cells);
            yield return () =>
            {
                display.Show(part);
                Spend(DrawingTime(part), tone);
            };
        }
    }

    /// <summary>What appears dot by dot stops at a key, which stays typed.</summary>
    private IEnumerable<Action> Dissolve(int left, int top, int right, int bottom)
    {
        int width = right - left + 1, pitch = FirstDotPitch;
        var dots = Ultima5Screen.DissolveOrder(width * (bottom - top + 1)).Chunk(DotsPerStep).GetEnumerator();
        while (keys.Count == 0 && dots.MoveNext())
        {
            var some = dots.Current;
            yield return () =>
            {
                foreach (var dot in some)
                    display.Screen.Reveal(left, top, width, dot);
                for (var i = 0; i < some.Length / DotsPerTone; i++)
                    Spend(DotPair, Session.SoundOn ? NextPitch(ref noise, pitch++ / 2) : Ultima5Sound.Off);
            };
        }
        yield return () => tone = Ultima5Sound.Off;
    }

    private IEnumerable<Action> BurnIn(int picture)
    {
        using var burning = display.BurnIn(picture).GetEnumerator();
        while (keys.Count == 0 && burning.MoveNext())
        {
            var threshold = burning.Current;
            yield return () =>
            {
                const int nineBits = 0x1FF;
                var crackles = Random.Shared.Next(nineBits + 1) < threshold;
                if (crackles)
                    for (var i = 0; i < CrackleTones; i++)
                        Spend(NoiseStep, NextPitch(ref noise, CracklePitch));
                Spend((crackles ? CrackleWait : FlameWait) * Count + FlameDrawing, Ultima5Sound.Off);
            };
        }
    }

    /// <summary>Takes a routine's steps one at a time, before all other work.</summary>
    private void DoFirst(IEnumerable<Action> steps)
    {
        Action[] rest = [.. work];
        work.Clear();
        var step = steps.GetEnumerator();
        work.Enqueue(Next);

        void Next()
        {
            if (step.MoveNext())
            {
                step.Current();
                work.Enqueue(Next);
                return;
            }
            step.Dispose();
            foreach (var action in rest)
                work.Enqueue(action);
        }
    }

    /// <summary>Gives the speaker what it does until the next piece of work.</summary>
    private void Sound()
    {
        if (passage.Count > 0)
            play([.. passage]);
        passage.Clear();
    }
}
