using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>Raises the presentation cues for results that the Vitesse pack plays a sampled effect for.</summary>
internal sealed partial class Ultima1SurfaceClient
{
    private Ultima1CastResult? cuedCast;
    private Ultima1CastleAudienceResult? cuedAudience;
    private long cuedGuardTurn = -1;
    private Ultima1SpaceCommand? lastSpaceCommand;

    private void PlayResultCues()
    {
        if (!session.Character.SoundEnabled)
            return;

        if (session.LastCastResult is { } cast && !ReferenceEquals(cast, cuedCast))
        {
            cuedCast = cast;
            if (cast.Outcome is Ultima1CastOutcome.Failed or Ultima1CastOutcome.NoEffect)
                playCue(Ultima1SoundCue.SpellFailed);
            else if (cast.Outcome is not (Ultima1CastOutcome.Exhausted or Ultima1CastOutcome.DungeonOnly or
                     Ultima1CastOutcome.InvalidDirection or Ultima1CastOutcome.UnavailableHere))
                playCue(Ultima1SoundCue.SpellCast);
        }

        if (session.LastCastleAudienceResult is { } audience && !ReferenceEquals(audience, cuedAudience))
        {
            cuedAudience = audience;
            if (audience.Outcome == Ultima1CastleAudienceOutcome.QuestRewarded)
                playCue(Ultima1SoundCue.QuestCompleted);
        }

        if (session.LastGuardAttacks.Count > 0 && cuedGuardTurn != session.Turns)
        {
            cuedGuardTurn = session.Turns;
            playCue(Ultima1SoundCue.GuardAttack);
        }
    }

    private void PlaySpaceCommandCue(Ultima1SpaceFlight flight, Ultima1SpaceCommand? command)
    {
        lastSpaceCommand = command;
        if (!flight.Character.SoundEnabled || flight.Stage != Ultima1SpaceStage.Flight)
            return;
        if (command == Ultima1SpaceCommand.Fire)
            playCue(Ultima1SoundCue.ShipFired);
        else if (command == Ultima1SpaceCommand.Up && flight.View == Ultima1SpaceView.Top)
            playCue(Ultima1SoundCue.Thrust);
    }

    private void PlaySpaceEventCue(Ultima1SpaceEvent flightEvent)
    {
        if (session.Space is { Character.SoundEnabled: false })
            return;
        Ultima1SoundCue? cue = flightEvent switch
        {
            Ultima1SpaceEvent.Docked => Ultima1SoundCue.Docked,
            Ultima1SpaceEvent.EnemyDestroyed => Ultima1SoundCue.EnemyDestroyed,
            Ultima1SpaceEvent.ShieldHit or Ultima1SpaceEvent.ShieldsDepleted => Ultima1SoundCue.ShipHit,
            Ultima1SpaceEvent.Collision or Ultima1SpaceEvent.FatalViewCollision => Ultima1SoundCue.Collision,
            Ultima1SpaceEvent.Incinerated => Ultima1SoundCue.Incinerated,
            Ultima1SpaceEvent.Landed => Ultima1SoundCue.Landed,
            Ultima1SpaceEvent.SectorChanged when lastSpaceCommand == Ultima1SpaceCommand.HyperJump =>
                Ultima1SoundCue.HyperJump,
            _ => null
        };
        if (cue is { } play)
            playCue(play);
    }
}
