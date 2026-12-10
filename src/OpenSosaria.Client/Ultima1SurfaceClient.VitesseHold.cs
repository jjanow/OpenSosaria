using OpenSosaria.Core;

namespace OpenSosaria.Client;

internal sealed partial class Ultima1SurfaceClient
{
    // Vitesse command holds (docs/re/ultima1/space-flight.md, "Vitesse pace"), KEGS at 2.8 MHz, s160: from the key's
    // dispatch to the loop's next pass, the sample's resource already in memory (a disk load is the player's drive,
    // not the program, and is not charged). Pairs are (music off, music on: the mean of the tries); the song's
    // interrupts lengthen each hold by a share that depends on its notes. Where music on was not timed, both match.
    private static readonly (double Off, double On) VitesseThrustHold = (89.7, 91.5);
    private static readonly (double Off, double On) VitesseRetroHold = (89.7, 103.6);
    private static readonly (double Off, double On) VitesseQuietThrustHold = (28.6, 41.7);
    private static readonly (double Off, double On) VitesseQuietRetroHold = (37.5, 40.1);
    private static readonly (double Off, double On) VitesseTurnHold = (28, 37.9);
    private static readonly (double Off, double On) VitesseRefusalHold = (125.6, 136.8);
    private static readonly (double Off, double On) VitesseQuietRefusalHold = (37.6, 36.0);
    private static readonly (double Off, double On) VitesseHuhHold = (104, 140.1);
    // Sound off, retimed in one session (s160): 24.3-28.3 ms with music off, 35.6-39.8 with music on.
    private static readonly (double Off, double On) VitesseQuietHuhHold = (25.9, 37.1);
    private static readonly (double Off, double On) VitesseFrontHuhHold = (3.3, 3.3);
    private static readonly (double Off, double On) VitesseJumpRefusalHold = (178, 223.2);
    private static readonly (double Off, double On) VitesseQuietJumpRefusalHold = (76, 78.9);
    private static readonly (double Off, double On) VitesseDockViewHold = (176.9, 222.7);
    private static readonly (double Off, double On) VitesseQuietDockViewHold = (74.9, 96.8);
    // View both ways and the front Fire miss: both columns retimed in one session, 3-8 tries each (s160).
    private static readonly (double Off, double On) VitesseToFrontHold = (102.2, 120.3);
    private static readonly (double Off, double On) VitessePushToFrontHold = (208, 208);
    private static readonly (double Off, double On) VitesseToTopHold = (127.1, 153.9);
    private static readonly (double Off, double On) VitesseEnemiesViewHold = (52.5, 57.6);
    private static readonly (double Off, double On) VitesseFireHold = (65.7, 72.2);
    private static readonly (double Off, double On) VitesseQuietFireHold = (55, 55);
    // A hit (7e11): sample 14, six explosion frames 4 ticks apart, "Hit!!!" and the kill every hit makes (7e60).
    private static readonly (double Off, double On) VitesseHitHold = (638.5, 649.8);
    private static readonly (double Off, double On) VitesseQuietHitHold = (455, 455);
    private static readonly TimeSpan VitesseStatusDismissHold = TimeSpan.FromMilliseconds(129);
    private static readonly TimeSpan VitesseScanDismissHold = TimeSpan.FromMilliseconds(178);
    // From the key to the whole Ztats page (269 ms) and scan page (200-237 ms, the mean) in KEGS.
    internal static readonly TimeSpan VitesseStatusDrawTime = TimeSpan.FromMilliseconds(269);
    internal static readonly TimeSpan VitesseScanDrawTime = TimeSpan.FromMilliseconds(218);

    // The hold of the key just run, for the step after it.
    private TimeSpan vitesseHold;
    // Time left in a refusal that empties the event queue when it ends (0b0a): keys typed meanwhile are lost.
    private TimeSpan vitesseFlushLeft;
    // Time left while the Ztats or scan page is drawn; the flight view stays until then.
    private TimeSpan vitessePageLeft;
    // Keys typed while the page is drawn wait in the event queue for it.
    private readonly Queue<(char Key, OverworldAction? Direction)> vitessePageKeys = new();

    /// <summary>Whether the Vitesse Ztats or scan page is still being drawn (the flight view stays on the screen).</summary>
    internal bool VitessePageDrawing => vitessePageLeft > TimeSpan.Zero;

    /// <summary>
    /// How long a Vitesse flight command holds the loop. <paramref name="command"/> is null for "Huh?";
    /// <paramref name="still"/> marks a top-view View with no drift, which pushes the ship first (7a94);
    /// <paramref name="changed"/> is whether View changed the view; <paramref name="hit"/> a front Fire that hit.
    /// </summary>
    internal static TimeSpan VitesseCommandHold(Ultima1SpaceCommand? command, Ultima1SpaceView view, bool sound,
        bool still = false, bool changed = true, bool hit = false, bool music = false)
    {
        var hold = view == Ultima1SpaceView.Front
            ? command switch
            {
                null => VitesseFrontHuhHold,
                Ultima1SpaceCommand.Fire when hit => sound ? VitesseHitHold : VitesseQuietHitHold,
                Ultima1SpaceCommand.Fire => sound ? VitesseFireHold : VitesseQuietFireHold,
                Ultima1SpaceCommand.ChangeView when changed => VitesseToTopHold,
                // The line refusing the jump while enemies remain, with no sample.
                Ultima1SpaceCommand.ChangeView => VitesseEnemiesViewHold,
                _ => default
            }
            : command switch
            {
                // The digits are not in the top view's key table: "Huh?".
                null or >= Ultima1SpaceCommand.Speed1 => sound ? VitesseHuhHold : VitesseQuietHuhHold,
                Ultima1SpaceCommand.Up => sound ? VitesseThrustHold : VitesseQuietThrustHold,
                Ultima1SpaceCommand.Down => sound ? VitesseRetroHold : VitesseQuietRetroHold,
                Ultima1SpaceCommand.Left or Ultima1SpaceCommand.Right => VitesseTurnHold,
                Ultima1SpaceCommand.Fire => sound ? VitesseRefusalHold : VitesseQuietRefusalHold,
                Ultima1SpaceCommand.HyperJump => sound ? VitesseJumpRefusalHold : VitesseQuietJumpRefusalHold,
                Ultima1SpaceCommand.ChangeView when changed => still ? VitessePushToFrontHold : VitesseToFrontHold,
                // View in the dock: the line refusing a view change while docked (7a3e).
                Ultima1SpaceCommand.ChangeView => sound ? VitesseDockViewHold : VitesseQuietDockViewHold,
                _ => default
            };
        return TimeSpan.FromMilliseconds(music ? hold.On : hold.Off);
    }

    // The refusals that start sample 13 (b342, b34b) and then empty the event queue.
    private static bool VitesseFlushes(Ultima1SpaceCommand? command, Ultima1SpaceView view, bool changed) =>
        command is null || view == Ultima1SpaceView.Top && (command is Ultima1SpaceCommand.Fire or
            Ultima1SpaceCommand.HyperJump or >= Ultima1SpaceCommand.Speed1 ||
            command == Ultima1SpaceCommand.ChangeView && !changed);

    private void HoldVitesseCommand(Ultima1SpaceFlight flight, Ultima1SpaceCommand? command, Ultima1SpaceView view,
        bool still)
    {
        if (DosPresentation || flight.Stage != Ultima1SpaceStage.Flight)
            return;
        var changed = flight.View != view;
        var hit = command == Ultima1SpaceCommand.Fire &&
                  flight.CommandEvent is Ultima1SpaceEvent.EnemyDestroyed or Ultima1SpaceEvent.SpaceAce;
        vitesseHold = VitesseCommandHold(command, view, flight.Character.SoundEnabled, still, changed, hit,
            VitesseMusic());
        if (VitesseFlushes(command, view, changed))
            vitesseFlushLeft = vitesseHold;
    }

    private void HoldVitesseRefusal(Ultima1SpaceFlight flight)
    {
        if (DosPresentation)
            return;
        vitesseHold = VitesseCommandHold(null, flight.View, flight.Character.SoundEnabled, music: VitesseMusic());
        vitesseFlushLeft = vitesseHold;
    }

    // Keys typed while a refusal holds the loop are emptied from the queue when it ends.
    private bool DropsVitesseKey() => !DosPresentation && vitesseFlushLeft > TimeSpan.Zero;

    // Leaving Ztats or the scan redraws the view before the loop resumes (80b5); the step counter ran out meanwhile.
    private void HoldVitesseDismissal(Ultima1SpaceFlight flight, Ultima1SpaceStage stageBefore)
    {
        if (DosPresentation || flight.Stage != Ultima1SpaceStage.Flight ||
            stageBefore is not (Ultima1SpaceStage.Status or Ultima1SpaceStage.SectorScan))
            return;
        var hold = stageBefore == Ultima1SpaceStage.Status ? VitesseStatusDismissHold : VitesseScanDismissHold;
        if (flightWait < hold)
            flightWait = hold;
    }

    // Ztats and the scan page take their drawing time to appear (KEGS); the flight view stays meanwhile.
    private void DrawVitessePage(Ultima1SpaceFlight flight, Ultima1SpaceStage stageBefore)
    {
        if (DosPresentation || stageBefore != Ultima1SpaceStage.Flight)
            return;
        vitessePageLeft = flight.Stage switch
        {
            Ultima1SpaceStage.Status => VitesseStatusDrawTime,
            Ultima1SpaceStage.SectorScan => VitesseScanDrawTime,
            _ => TimeSpan.Zero
        };
    }

    // Keeps a key typed while the page is drawn; false once the page is up.
    private bool KeepVitessePageKey(char key, OverworldAction? direction)
    {
        if (!VitessePageDrawing)
            return false;
        vitessePageKeys.Enqueue((key, direction));
        return true;
    }

    // Counts down the page's drawing; once it is up, the keys kept meanwhile reach it in order.
    private bool AdvanceVitessePage(Ultima1SpaceFlight flight, TimeSpan elapsed)
    {
        if (!VitessePageDrawing)
            return false;
        vitessePageLeft -= elapsed;
        if (VitessePageDrawing)
            return false;
        while (vitessePageKeys.TryDequeue(out var pending))
            InputSpace(flight, pending.Key, pending.Direction);
        return true;
    }
}
