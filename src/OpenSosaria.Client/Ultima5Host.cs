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
    /// <summary>
    /// The sounds' own steps on that computer, from recordings: a unit of a noise's step and what each of its tones takes besides, a step of a sweep with
    /// the wave on and off, what a sweep takes to begin, and what each tone of a slide takes besides its count. They set the pitch of all sweeps.
    /// </summary>
    internal const double NoiseStep = 52.26e-6, NoiseTone = 14.9e-6, SweepOn = 42.23e-6, SweepOff = 43.53e-6, SweepStart = 20.9e-6, ToneStart = 29e-6;
    /// <summary>A key cuts what appears dot by dot. The noise has a tone for every second dot.</summary>
    private const int DotsPerStep = 256, DotsPerTone = 2, FirstDotPitch = 240;
    private const int CracklePitch = 1500, CrackleTones = 25, CrackleWait = 45, FlameWait = 50;
    private const double CrackleTone = 90e-6;
    /// <summary>What the program does with a key before anything is seen.</summary>
    private const double TakingKey = 0.0014;
    /// <summary>DOS keeps fifteen keys typed ahead.</summary>
    private const int KeyBufferSize = 15;

    private readonly Ultima5DosModule module;
    private readonly IUltima5Files files;
    private readonly IUltima5Display display;
    private readonly Ultima5Pace pace;
    private readonly Action<IReadOnlyList<Ultima5Sound>> play;
    private readonly Action<Ultima5Event>? hear;
    /// <summary>Since when the view is watched that no pause has followed yet, and when the last one ended, for an edition whose program does not pause.</summary>
    private double? viewBegan;
    private double viewEnded;
    /// <summary>Something arrives in the view, or something that flies was just drawn.</summary>
    private bool isArriving, hasFlown;
    /// <summary>The picture of a hit stands in the view until the next one is drawn over it.</summary>
    private bool showsHit;
    private readonly Queue<Action> work = new();
    private readonly Queue<ushort> keys = new();
    private readonly List<Ultima5Sound> passage = [];
    private double now, freeAt;
    private int tone;
    private bool waitsForKey;
    private ushort noise = 0x7664;
    /// <summary>The first letter that the driver draws switches the noise of what appears dot by dot off for good, so only the title has it.</summary>
    private bool dotsAreHeard;

    /// <param name="play">Sounds what the speaker does.</param>
    /// <param name="hear">Takes what is heard, music included, as it comes, for an edition with sounds of its own.</param>
    internal Ultima5Host(Ultima5DosModule module, IUltima5Files files, IUltima5Display display, Action<IReadOnlyList<Ultima5Sound>> play,
        Action<Ultima5Event>? hear = null)
    {
        (this.module, this.files, this.display, this.play, this.hear) = (module, files, display, play, hear);
        pace = new(display.Adapter, display.Picture);
        Restart();
    }

    internal Ultima5Session Session { get; private set; } = null!;
    /// <summary>The map of what is seen, or null.</summary>
    internal Automap? Automap
    {
        get;
        set
        {
            field = value;
            Session.UseAutomap(value);
        }
    }

    /// <summary>Why the game could not go on. What was saved is still there.</summary>
    internal string? Failure { get; private set; }
    /// <summary>The program has come to its end and shows its last screen.</summary>
    internal bool HasEnded => Failure is null && Session.Waiting == Ultima5Wait.None && work.Count == 0;
    /// <summary>The cell of the view that directions start from.</summary>
    internal (int Row, int Column) StandingCell => Session.StandingCell;
    internal bool HasKeys => keys.Count > 0;
    /// <summary>A key is waited for, or nothing more comes. While something is shown or sounded the player waits for the program.</summary>
    internal bool KeepsTime => waitsForKey || Failure is not null || HasEnded;
    /// <summary>Whether what was reported is still being shown.</summary>
    internal bool IsBusy => work.Count > 0 || now < freeAt;

    /// <summary>Starts the program. What is saved stays. A key given to it at once goes on with the saved game.</summary>
    internal void Restart(ushort? key = null)
    {
        (Failure, freeAt, tone, dotsAreHeard, waitsForKey) = (null, now, Ultima5Sound.Off, true, false);
        work.Clear();
        keys.Clear();
        display.Reset();
        hear?.Invoke(new Ultima5MusicEvent(Ultima5Music.Silence));
        if (key is { } typed)
            keys.Enqueue(typed);
        Session = module.CreateSession(files, (ushort)Random.Shared.Next(0x10000), display.Adapter, display.Layout);
        Session.HasDrawnPace = hear is not null && display.Layout == Ultima5Layout.FmTowns;
        Automap?.Close();
        Session.UseAutomap(Automap);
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
        display.Advance(seconds);
        while (now >= freeAt && Step()) { }
        Sound();
    }

    /// <summary>The next piece of work. False when the program is over.</summary>
    private bool Step()
    {
        if (work.TryDequeue(out var next))
        {
            next();
            return true;
        }
        if (Failure is not null)
            return false;
        switch (Session.Waiting)
        {
            case not (Ultima5Wait.None or Ultima5Wait.Look) when keys.Count > 0 && display.TakesKey():
                keys.Clear();
                return true;
            case not Ultima5Wait.None when keys.TryDequeue(out var key):
                // The program throws away what was typed ahead, unless the player wants it kept.
                if (!Session.KeepsKeys)
                    keys.Clear();
                waitsForKey = false;
                Spend(TakingKey, tone);
                Run(() => Session.Press(key));
                return true;
            case Ultima5Wait.Look:
                Run(Session.Tick);
                return true;
            case Ultima5Wait.None:
                return false;
            default:
                waitsForKey = !Session.OnlyPauses;
                WaitTicks(1);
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
        // Sounds that follow each other are given to the speaker together, so that no late frame parts them.
        List<Ultima5Event> sounds = [];
        foreach (var value in Session.TakeEvents())
        {
            if (value is Ultima5CueEvent or Ultima5CountEvent or Ultima5ToneEvent or Ultima5SilenceEvent or Ultima5NoiseEvent or Ultima5SweepEvent)
            {
                sounds.Add(value);
                continue;
            }
            AddSounds();
            work.Enqueue(() => Show(value));
        }
        AddSounds();

        void AddSounds()
        {
            if (sounds.Count == 0)
                return;
            Ultima5Event[] together = [.. sounds];
            work.Enqueue(() => Array.ForEach(together, Show));
            sounds.Clear();
        }
    }

    /// <summary>Has the session do something of its own and shows it, for tools that play single sounds.</summary>
    internal void Perform(Action<Ultima5Session> action) => Run(() => action(Session));

    private void Show(Ultima5Event value)
    {
        if (display.LeavesOut(value))
        {
            display.Show(value);
            return;
        }
        if (value is Ultima5MusicEvent or Ultima5CueEvent or Ultima5NoiseEvent or Ultima5SweepEvent)
            hear?.Invoke(value);
        if (hear is not null && display.DrawnPace is { } drawn && ShowDrawn(value, drawn))
            return;
        switch (value)
        {
            case Ultima5MusicEvent or Ultima5CueEvent: break;
            // A turn that passed by itself has something to show.
            case Ultima5PauseEvent pause:
                waitsForKey = false;
                WaitTicks(pause.Ticks);
                break;
            case Ultima5CountEvent count:
                waitsForKey = false;
                Spend(count.Count * Count, tone);
                break;
            case Ultima5ToneEvent sound:
                tone = Ultima5Speaker.ClocksOf(sound.Frequency);
                Spend(ToneStart, tone);
                break;
            case Ultima5SilenceEvent: Silence(); break;
            case Ultima5NoiseEvent sound: Noise(sound); break;
            case Ultima5SweepEvent sound: Sweep(sound); break;
            case Ultima5ViewEvent view: DoFirst(DrawRows(view)); break;
            case Ultima5DrawEvent { Operation: Ultima5Drawing.Dissolve, Numbers: [var left, var top, var right, var bottom, 0] }:
                DoFirst(Dissolve(left, top, right, bottom));
                break;
            case Ultima5DrawEvent { Operation: Ultima5Drawing.Flames, Numbers: [not 0, var picture] }:
                DoFirst(BurnIn(picture));
                break;
            case Ultima5DrawEvent { Operation: Ultima5Drawing.Spin }:
                display.Show(value);
                Spend(pace.Title.Spin, tone);
                break;
            default:
                if (value is Ultima5CharacterEvent)
                    dotsAreHeard = false;
                display.Show(value);
                Spend(pace.SecondsOf(value), tone);
                break;
        }
    }

    /// <summary>
    /// In an edition whose program neither pauses nor waits for the speaker, only drawing takes time. Views that are watched, a view turned over and what
    /// arrives take that edition's; all else keeps the pace of the DOS edition.
    /// </summary>
    /// <returns>Whether that was all there is to do for this.</returns>
    private bool ShowDrawn(Ultima5Event value, Ultima5DrawnPace drawn)
    {
        const int start = 8, end = 0xB7, lastStep = 0xFF, hit = 0;
        switch (value)
        {
            case Ultima5DrawEvent { Operation: Ultima5Drawing.Dissolve, Numbers: [_, _, _, var step, not 0] }:
                isArriving = step < lastStep;
                display.Show(value);
                Spend(drawn.Arrival / (lastStep + 1), tone);
                return true;
            // The game does not go on until all is there, so nothing is drawn between.
            case Ultima5ViewEvent or Ultima5WorkEvent or Ultima5DrawEvent when isArriving: return true;
            case Ultima5DrawEvent { Operation: Ultima5Drawing.Tile, Numbers: [_, hit] }:
                showsHit = true;
                return false;
            case Ultima5ViewEvent:
                if (showsHit)
                    // The view reaches a cell after half of its time, more or less.
                    Spend(drawn.View / 2, tone);
                showsHit = false;
                var begins = Math.Max(freeAt, now - 1.0 / 30);
                // What the program does before the next view is part of that one's time.
                viewBegan = begins - viewEnded < drawn.View / 4 ? viewEnded : begins;
                return false;
            case Ultima5PauseEvent:
                if (viewBegan is { } began && began + drawn.View - freeAt is > 0 and var rest)
                    Spend(rest, tone);
                if (viewBegan is not null)
                    viewEnded = freeAt;
                viewBegan = null;
                return true;
            case Ultima5CueEvent { Cue: Ultima5Cue.WaterFalls }:
                Spend(drawn.Falls, tone);
                return true;
            case Ultima5FlightEvent:
                hasFlown = true;
                return false;
            // Between two pictures of what flies the drawing itself takes time, and it could not be seen without.
            case Ultima5CountEvent when hasFlown:
                hasFlown = false;
                return false;
            case Ultima5CountEvent or Ultima5ToneEvent or Ultima5SilenceEvent or Ultima5NoiseEvent or Ultima5SweepEvent: return true;
            case Ultima5DrawEvent { Operation: Ultima5Drawing.Area, Numbers: [start, start, end, end, 1] }:
                display.Show(value);
                Spend(drawn.TurnedOver, tone);
                return true;
            default: return false;
        }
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

    /// <summary>Even a sound that follows at once begins with a wave of its own.</summary>
    private void Silence()
    {
        tone = Ultima5Sound.Off;
        passage.Add(new(tone, 0));
    }

    private void Noise(Ultima5NoiseEvent sound)
    {
        var state = sound.Seed;
        if (sound.IsHeard)
            passage.Add(new(Ultima5Sound.Last, 0));
        for (var passed = 0; passed < sound.Length; passed += sound.Step)
            Spend(sound.Step * NoiseStep + NoiseTone, sound.IsHeard ? NextPitch(ref state, sound.Highest) : tone);
        Silence();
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
        Spend(SweepStart, Ultima5Sound.Off);
        ushort value = 0, threshold = (ushort)sound.Start;
        for (var i = 0; i < (sound.Count == 0 ? 0x10000 : sound.Count); i++)
        {
            value += (ushort)sound.Added;
            var isOn = sound.IsHeard && value > threshold;
            threshold += (ushort)sound.Step;
            Spend(isOn ? SweepOn : SweepOff, isOn ? Ultima5Sound.Carrier : Ultima5Sound.Off);
        }
        Silence();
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
                Spend(pace.SecondsOf(part), tone);
            };
        }
    }

    /// <summary>What appears dot by dot with its noise stops at a key, which stays typed. Without the noise the driver does not look for one.</summary>
    private IEnumerable<Action> Dissolve(int left, int top, int right, int bottom)
    {
        int width = right - left + 1, pitch = FirstDotPitch;
        var dots = Ultima5Screen.DissolveOrder(width * (bottom - top + 1)).Chunk(DotsPerStep).GetEnumerator();
        while ((!dotsAreHeard || keys.Count == 0) && dots.MoveNext())
        {
            var some = dots.Current;
            yield return () =>
            {
                foreach (var dot in some)
                    display.Reveal(left, top, width, dot);
                for (var i = 0; i < some.Length / DotsPerTone; i++)
                    if (dotsAreHeard)
                        Spend(pace.Title.DotPair, Session.SoundOn ? NextPitch(ref noise, pitch++ / 2) : Ultima5Sound.Off);
                    else
                        Spend(pace.Title.SilentDotPair, tone);
            };
        }
        if (dotsAreHeard)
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
                {
                    passage.Add(new(Ultima5Sound.Last, 0));
                    for (var i = 0; i < CrackleTones; i++)
                        Spend(CrackleTone, NextPitch(ref noise, CracklePitch));
                    Silence();
                }
                Spend((crackles ? CrackleWait : FlameWait) * Count + pace.Title.Flames, Ultima5Sound.Off);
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

    /// <summary>Gives the speaker what it does until the next pieces of work. Many are shorter than a frame, so they go together.</summary>
    private void Sound()
    {
        if (passage.Count > 0)
            play([.. passage]);
        passage.Clear();
    }
}
