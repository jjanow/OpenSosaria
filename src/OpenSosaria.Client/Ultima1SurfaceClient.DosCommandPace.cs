using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// How long the DOS flight loop is held by the work of a poll or a command (docs/re/ultima1/space-flight.md,
/// "Pace"): the speaker cues block it while they play, each message line costs its BIOS printing and the
/// window's scroll, spent fuel redraws the counter, Fire draws and erases its lasers, a key read draws the cursor
/// again, V redraws the view, docking redraws the counters, and the launch draws the chart and the home sector. Times are from the
/// cycle-exact 8088 model (MartyPC) running SPACE's own routines with the IBM PC BIOS and a CGA card.
/// </summary>
internal sealed partial class Ultima1SurfaceClient
{
    // 5b4c: the line through the BIOS's teletype, the window's scroll (5c82, 10.06 ms) and the cursor; 24.60 ms for
    // 5 characters, 41.30 for 11, 55.15 for 16.
    private static readonly TimeSpan LineTime = TimeSpan.FromMilliseconds(10.70);
    private static readonly TimeSpan LineCharacterTime = TimeSpan.FromMilliseconds(2.78);
    // 95f: the fuel spent and its counter redrawn (0682).
    private static readonly TimeSpan FuelCounterTime = TimeSpan.FromMilliseconds(11.9);
    // 2252 beyond its line, its fuel and its cues: drawing and erasing the two lasers, the alien ship's redraw
    // when one is shown, and after a hit the experience counter and the next approach.
    private static readonly TimeSpan FireTime = TimeSpan.FromMilliseconds(93.2);
    private static readonly TimeSpan FireAtAlienTime = TimeSpan.FromMilliseconds(101.2);
    private static readonly TimeSpan FireHitTime = TimeSpan.FromMilliseconds(113.5);
    // A front-view loop pass without a key between two retrace waits (the step 3330 without its wait, the read 6a3f
    // with its cursor and PC DOS's empty check, 5627), on the cycle-exact model: without an alien ship by its star
    // frame, 56.31 + 0.2264 per star erased - 0.4573 per star plotted (a star given a new offset costs more than one
    // plotted), 0.87 ms less with Noise off (the frame's two clicks skipped); with an alien ship 59.45 (57.1 to 62.6).
    private const double PassBaseMs = 56.31;
    private const double PassErasedMs = 0.2264;
    private const double PassPlottedMs = 0.4573;
    private const double PassQuietMs = 0.87;
    private static readonly TimeSpan AlienPassWork = TimeSpan.FromMilliseconds(59.45);
    // A key makes 6a3f's read longer than the idle one: the prompt cursor drawn once more (9.18 ms) and DOS's read of
    // the key (1.35 ms more than its empty check, PC DOS 3.30). In the top view the read comes before the two-tick wait.
    private static readonly TimeSpan KeyReadTime = TimeSpan.FromMilliseconds(10.53);
    // V (10b3) past its "View" line, then the command loop's redraw of the new view (259e): the front view whole, the
    // top view as its background and the player's ship's slot loop plus each thing in the sector.
    private static readonly TimeSpan ViewToFrontTime = TimeSpan.FromMilliseconds(2.17);
    private static readonly TimeSpan ViewToTopTime = TimeSpan.FromMilliseconds(1.01);
    private static readonly TimeSpan FrontViewDrawTime = TimeSpan.FromMilliseconds(128.94);
    private static readonly TimeSpan TopViewDrawTime = TimeSpan.FromMilliseconds(97.81);
    private static readonly TimeSpan StarDrawTime = TimeSpan.FromMilliseconds(61.65);
    private static readonly TimeSpan StationDrawTime = TimeSpan.FromMilliseconds(59.23);
    private static readonly TimeSpan PlanetDrawTime = TimeSpan.FromMilliseconds(121.83);
    private static readonly TimeSpan ShipDrawTime = TimeSpan.FromMilliseconds(5.10);
    // Docking's plain path (3567) past its line: the refill and the shield, fuel and coin counters.
    private static readonly TimeSpan DockingTime = TimeSpan.FromMilliseconds(44.27);
    // The launch after the countdown's last tick, besides drawing the home sector: the lift-off lines, the status
    // labels, the chart (0d88), the star field (1dda), the counters and PC DOS's time of day (5bd3).
    private static readonly TimeSpan LaunchTime = TimeSpan.FromMilliseconds(297.0);

    // Cues the flight played since the poll began; null outside a poll.
    private List<Ultima1SoundCue>? flightCues;
    private (int Lines, int Fuel, bool Target) pollStart;
    // Whether the poll read a key (6a3f found one).
    private bool flightKeyRead;

    /// <summary>The speaker routine's time in 0411, sound on (the call included).</summary>
    internal static TimeSpan CueTime(Ultima1SoundCue cue) => PcSpeaker.Routine(cue) switch
    {
        Ultima1DosSpeakerCue.Bump => TimeSpan.FromMilliseconds(80.93),
        Ultima1DosSpeakerCue.Refusal => TimeSpan.FromMilliseconds(86.81),
        Ultima1DosSpeakerCue.Hit => TimeSpan.FromMilliseconds(153.24),
        Ultima1DosSpeakerCue.Attacked => TimeSpan.FromMilliseconds(194.12),
        Ultima1DosSpeakerCue.Step => TimeSpan.FromMilliseconds(7.14),
        Ultima1DosSpeakerCue.Magic => TimeSpan.FromMilliseconds(1774.96),
        Ultima1DosSpeakerCue.Fizzle => TimeSpan.FromMilliseconds(66.64),
        Ultima1DosSpeakerCue.Swing => TimeSpan.FromMilliseconds(488.77),
        Ultima1DosSpeakerCue.Gunfire => TimeSpan.FromMilliseconds(192.53),
        // The frame clicks belong to the step's own drawing time.
        _ => TimeSpan.Zero
    };

    private void PlayFlightCue(Ultima1SoundCue cue)
    {
        flightCues?.Add(cue);
        playCue(cue);
    }

    private bool HoldsFlightWork => DosPresentation && FlightLines is not null;

    private void BeginFlightWork(Ultima1SpaceFlight flight)
    {
        flightCues = HoldsFlightWork ? [] : null;
        pollStart = (messages.Count, flight.Ship.Fuel, flight.Target is not null);
        flightKeyRead = false;
    }

    private void MarkFlightKeyRead() => flightKeyRead = true;

    /// <summary>The DOS launch's hold after the countdown's last tick, or nothing outside the DOS pack or before the
    /// flight starts: the launch's own work and the home sector drawn in the top view.</summary>
    private TimeSpan LaunchHold(Ultima1SpaceFlight flight) =>
        HoldsFlightWork && flight.Stage == Ultima1SpaceStage.Flight ? LaunchWork(flight) : TimeSpan.Zero;

    internal static TimeSpan LaunchWork(Ultima1SpaceFlight flight) =>
        LaunchTime + ViewDrawTime(flight, Ultima1SpaceView.Top);

    /// <summary>The time 259e takes to draw a view of the current sector.</summary>
    internal static TimeSpan ViewDrawTime(Ultima1SpaceFlight flight, Ultima1SpaceView view)
    {
        if (view == Ultima1SpaceView.Front)
            return FrontViewDrawTime;
        var sector = flight.InspectSector(flight.SectorPosition.X, flight.SectorPosition.Y);
        var time = TopViewDrawTime + ShipDrawTime * sector.Vessels.Count;
        if (sector.Star is not null)
            time += StarDrawTime;
        if (sector.Station is not null)
            time += StationDrawTime;
        if (sector.HasHomePlanet)
            time += PlanetDrawTime;
        return time;
    }

    /// <summary>
    /// The time the poll's work adds before the next poll, on the timer or the retrace it locks to: whole timer ticks
    /// in the top view (its wait for two ticks comes before the command), and in the front view the retrace periods
    /// the next frame's drawing is pushed into.
    /// </summary>
    private TimeSpan EndFlightWork(Ultima1SpaceFlight flight, Ultima1SpaceCommand? command, Ultima1SpaceView view)
    {
        var cues = flightCues;
        flightCues = null;
        if (cues is null || flight.Stage != Ultima1SpaceStage.Flight || flight.LastJump is not null)
            return TimeSpan.Zero;
        var work = cues.Aggregate(TimeSpan.Zero, (sum, cue) => sum + CueTime(cue));
        foreach (var line in messages.Skip(pollStart.Lines))
            work += LineTime + LineCharacterTime * line.Length;
        var fuelSpent = flight.Ship.Fuel < pollStart.Fuel;
        if (fuelSpent)
            work += FuelCounterTime;
        if (flightKeyRead && view == Ultima1SpaceView.Front)
            work += KeyReadTime;
        if (command == Ultima1SpaceCommand.ChangeView && flight.View != view)
            work += (flight.View == Ultima1SpaceView.Front ? ViewToFrontTime : ViewToTopTime) +
                    ViewDrawTime(flight, flight.View);
        if (flight.StepEvent == Ultima1SpaceEvent.Docked)
            work += DockingTime;
        if (command == Ultima1SpaceCommand.Fire && view == Ultima1SpaceView.Front && fuelSpent)
            work += flight.CommandEvent is Ultima1SpaceEvent.EnemyDestroyed or Ultima1SpaceEvent.SpaceAce
                ? FireHitTime
                : pollStart.Target ? FireAtAlienTime : FireTime;
        // The poll's period assumed three retrace periods for a pass without an alien ship and four with one; the
        // pass drawn in the front view takes what its own work spans.
        var pass = FrontPassWork(flight.LastStarFrame, pollStart.Target, flight.Character.SoundEnabled);
        var ownPass = view == Ultima1SpaceView.Front && flight.View == Ultima1SpaceView.Front
            ? Retrace * (FrontPassRetraces(pass) - (pollStart.Target ? FrontFrameRetracesWithTarget : FrontFrameRetraces))
            : TimeSpan.Zero;
        return ownPass + FlightWorkHold(flight.View, pass, work);
    }

    /// <summary>A front-view loop pass's own work without a key: by the star frame just drawn, or the alien ship's.</summary>
    internal static TimeSpan FrontPassWork(Ultima1StarFrame frame, bool target, bool sound) =>
        target
            ? AlienPassWork
            : TimeSpan.FromMilliseconds(PassBaseMs + PassErasedMs * frame.Erased - PassPlottedMs * frame.Plotted -
                                        (sound ? 0 : PassQuietMs));

    /// <summary>The retrace periods a pass's work reaches into: three, or four past 50.06 ms.</summary>
    internal static int FrontPassRetraces(TimeSpan pass) =>
        Math.Max(FrontFrameRetraces, (int)Math.Ceiling(pass.Ticks / (double)Retrace.Ticks));

    /// <summary>The wait a poll's work adds: in the top view the whole timer ticks it spans, in the front view the
    /// retrace periods by which the pass's own work and it overrun the periods the pass takes alone.</summary>
    internal static TimeSpan FlightWorkHold(Ultima1SpaceView view, TimeSpan pass, TimeSpan work)
    {
        if (work <= TimeSpan.Zero)
            return TimeSpan.Zero;
        if (view == Ultima1SpaceView.Top)
            return TimerTick * (int)(work.Ticks / TimerTick.Ticks);
        var periods = (int)Math.Ceiling((pass + work).Ticks / (double)Retrace.Ticks);
        return Retrace * Math.Max(0, periods - FrontPassRetraces(pass));
    }
}
