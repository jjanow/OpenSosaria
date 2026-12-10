using OpenSosaria.Core;

namespace OpenSosaria.Client;

internal sealed partial class Ultima1SurfaceClient
{
    // Vitesse flight pace (docs/re/ultima1/space-flight.md, "Vitesse pace"). The program steps the flight on counters
    // its 60 Hz heartbeat counts down, whatever the speed: the front view every 4 ticks (c545, 7c27), the top view
    // every 6 (c547, 7328). The DOS pack keeps SPACE's own pace (FlightPollPeriod).
    private static readonly TimeSpan VitesseTick = TimeSpan.FromTicks(166_667);
    private const int VitesseFrontStepTicks = 4;
    private const int VitesseTopStepTicks = 6;
    // The jump (7f5a) runs the star step (7c44) with no wait. KEGS figures at 2.8 MHz, s160, phase by phase: "..."
    // (7f5a), an erasing step (lowering, clearing and raising), a streak step (8739 at 1: no erase; the light-speed
    // sample plays meanwhile), " light speed!" with the sample's start, fuel and table copy (7f7f), and what the
    // alien ship's own step adds while the sector holds one. Music on lengthens the steps by the song's interrupts.
    private static readonly TimeSpan VitesseJumpDots = TimeSpan.FromMilliseconds(2.4);
    private static readonly TimeSpan VitesseErasingStep = TimeSpan.FromMilliseconds(10.05);
    private static readonly TimeSpan VitesseStreakStep = TimeSpan.FromMilliseconds(7.74);
    private static readonly TimeSpan VitesseQuietStreakStep = TimeSpan.FromMilliseconds(7.35);
    private static readonly TimeSpan VitesseLightSpeedLine = TimeSpan.FromMilliseconds(124);
    private static readonly TimeSpan VitesseQuietLightSpeedLine = TimeSpan.FromMilliseconds(7);
    private static readonly TimeSpan VitesseMusicErasingStep = TimeSpan.FromMilliseconds(13.3);
    private static readonly TimeSpan VitesseMusicStreakStep = TimeSpan.FromMilliseconds(9.8);
    private static readonly TimeSpan VitesseMusicLightSpeedLine = TimeSpan.FromMilliseconds(128);
    private static readonly TimeSpan VitesseAlienStep = TimeSpan.FromMilliseconds(0.22);
    // 200 streak steps (7fbb), then 200 erasing steps over the same paths (7fd8).
    private const int VitesseStreakSteps = 200;
    private const int VitesseClearingSteps = 200;

    /// <summary>Whether a Vitesse song is playing, which lengthens the holds and the jump (set by the game).</summary>
    internal Func<bool> VitesseMusic { get; init; } = () => false;

    // Set when a Vitesse key leaves the step counter run out: the jump, and entering the top view (72bd).
    private bool vitesseStepAtOnce;

    /// <summary>The time between two Vitesse flight steps in a view: 4 heartbeat ticks in front, 6 on top.</summary>
    internal static TimeSpan VitesseStepPeriod(Ultima1SpaceView view) =>
        VitesseTick * (view == Ultima1SpaceView.Front ? VitesseFrontStepTicks : VitesseTopStepTicks);

    /// <summary>The value a speed digit stores at 8739 (table 85bd): 80h for speed 1 down to 10h for speed 8.</summary>
    internal static int VitesseSpeedValue(int speed) => 16 * (9 - speed);

    /// <summary>
    /// When the jump starts its sample (after the steps that lower 8739 to 1) and when it ends: then " light speed!",
    /// 200 streak steps, 200 erasing steps and the steps that raise 8739 back to the old value.
    /// </summary>
    internal static (TimeSpan LightSpeed, TimeSpan Complete) VitesseJumpTimes(int speed, bool alien, bool sound = true,
        bool music = false)
    {
        var value = VitesseSpeedValue(speed);
        var extra = alien ? VitesseAlienStep : TimeSpan.Zero;
        var erasing = (music ? VitesseMusicErasingStep : VitesseErasingStep) + extra;
        var streak = (music ? VitesseMusicStreakStep : sound ? VitesseStreakStep : VitesseQuietStreakStep) + extra;
        var line = !sound ? VitesseQuietLightSpeedLine : music ? VitesseMusicLightSpeedLine : VitesseLightSpeedLine;
        var lowering = VitesseJumpDots + erasing * (value - 1);
        var rest = line + streak * VitesseStreakSteps + erasing * (VitesseClearingSteps + value - 2);
        return (lowering, lowering + rest);
    }

    // The flight pace of the active pack after a key taken at a step.
    private TimeSpan FlightStepAfterKey(Ultima1SpaceView viewBefore, TimeSpan period)
    {
        if (DosPresentation || session.Space is not { } flight)
            return period;
        var atOnce = vitesseStepAtOnce ||
                     viewBefore == Ultima1SpaceView.Front && flight.View == Ultima1SpaceView.Top;
        vitesseStepAtOnce = false;
        var hold = vitesseHold;
        vitesseHold = TimeSpan.Zero;
        // The step counter keeps running while the command holds the loop: the next step comes when it runs out or
        // when the command ends, whichever is later.
        var step = atOnce ? TimeSpan.Zero : VitesseStepPeriod(flight.View);
        return step > hold ? step : hold;
    }

    // Top-view thrust, retro thrust and the turns run as soon as they are pressed (77db, 783f, 7856, 7873 zero the
    // step counter) unless an earlier key waits or a command holds the flight; the 6 ticks start again from them.
    private bool TakeVitesseMoveAtOnce(Ultima1SpaceFlight flight, char key, OverworldAction? direction)
    {
        if (DosPresentation || flight.View != Ultima1SpaceView.Top || flightKeys.Count > 0 || flightMarks.Count > 0 ||
            flightWait > VitesseStepPeriod(Ultima1SpaceView.Top) ||
            SpaceCommand(key, direction) is not (Ultima1SpaceCommand.Up or Ultima1SpaceCommand.Down or
                Ultima1SpaceCommand.Left or Ultima1SpaceCommand.Right))
            return false;
        RunFlightKey(flight, key, direction);
        // The move zeroes the counter, so its step follows the move's own hold, and the 6 ticks start from there.
        flightWait = vitesseHold + VitesseStepPeriod(flight.View);
        vitesseHold = TimeSpan.Zero;
        return true;
    }

    /// <summary>
    /// Holds the flight for the Vitesse jump (7f5a) after the key that started it; the LightSpeed sample starts once
    /// the speed is lowered, and the next step follows the jump at once.
    /// </summary>
    private void ScheduleVitesseJump(Ultima1SpaceFlight flight, int startSpeed, bool alien)
    {
        var (lightSpeed, complete) = VitesseJumpTimes(startSpeed, alien, flight.Character.SoundEnabled, VitesseMusic());
        vitesseStepAtOnce = true;
        // The open HyperJump line gains " light speed!" with the sample and ends as "HyperJump complete." (07f7f,
        // 07ff1).
        ExtendFlightCommand(complete, [(lightSpeed, () =>
        {
            if (flight.Character.SoundEnabled)
                playCue(Ultima1SoundCue.HyperJump);
            if (LightspeedLine is { } line)
                ReplaceOpenLine(line);
        }), (complete, () =>
        {
            if (HyperJumpCompletedLine is { } line)
                ReplaceOpenLine(line);
        })]);
    }
}
