using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

// The PC-9801 edition's timing of the surface, settlement and planet views.
internal sealed partial class Ultima2Game
{
    private TimeSpan pc98NextPoll = Ultima2Pc98SurfaceAnimation.InputWait;

    private bool ShowsPc98Surface => pc98Art is not null && page == Page.Play && game is
        { Interior: null, Space: null, IsDead: false, IsVictorious: false } &&
        game.SharedPrompt is null && !diskTransition;

    /// <summary>The input loop's passes while the player decides, including at direction, digit and yes/no prompts.</summary>
    private void AnimatePc98Surface()
    {
        if (!ShowsPc98Surface || game!.IsFlying)
            return;
        while (elapsed >= pc98NextPoll)
            pc98NextPoll += Ultima2Pc98SurfaceAnimation.InputWait + PollPc98Surface();
    }

    /// <summary>One pass of the input loop. A key press makes a pass too.</summary>
    private TimeSpan PollPc98Surface(TimeSpan redraw = default)
    {
        if (!ShowsPc98Surface)
            return TimeSpan.Zero;
        dirty = true;
        var time = canvas.Pc98SurfaceAnimation!.Poll(game!.SurfaceView());
        // The engine runs once a pass, in the air or on the ground. In the air the passes follow one another, and each
        // buffer lasts as long as its pass, so that frames and device periods don't make the engine stumble.
        if (game.IsFlying)
            PlayPc98Stars([], redraw + time);
        else if (game.Vehicle == Ultima2Vehicle.Plane)
            PlayPc98Stars([], Ultima2Pc98Effects.Duration(Ultima2Pc98Effect.Engine), stream: false);
        return time;
    }

    /// <summary>The redraw at the end of a turn. Prompts leave the view alone, and flight goes straight on.</summary>
    private void RedrawPc98Surface(IReadOnlyList<byte> view)
    {
        if (canvas.Pc98SurfaceAnimation is not { } animation || game!.WaitingForDirection || HasPrompt)
            return;
        var time = animation.Redraw(view);
        if (game.IsFlying)
            time += PollPc98Surface(time);
        if (game.IsFlying || game.Space?.Phase == Ultima2SpacePhase.Landing)
            movingRedrawInterval = time;
    }
}
