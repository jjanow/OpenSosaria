using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>Sends the cues the DOS program sounds for each command result (docs/re/ultima1/dos-speaker.md).</summary>
/// <remarks>A presentation pack without a sample for a cue stays silent, so these cues only add sound.</remarks>
internal sealed partial class Ultima1SurfaceClient
{
    private bool lastAlive = true;

    private bool SoundOn => session.Character.SoundEnabled;

    private void CueMove(OverworldAction movement, OverworldOutcome result)
    {
        if (!SoundOn)
            return;
        var dungeon = session.AreaEntry is Ultima1DungeonEntry;
        var settlement = session.AreaEntry is Ultima1SettlementEntry;
        switch (result)
        {
            case OverworldOutcome.Moved when settlement || session.AreaEntry is null && session.TravelsOverland:
                playCue(Ultima1SoundCue.Step);
                break;
            case OverworldOutcome.ImpassableTerrain or OverworldOutcome.MapBoundary or OverworldOutcome.Occupied
                when settlement:
                playCue(Ultima1SoundCue.SettlementBlocked);
                break;
            case OverworldOutcome.ImpassableTerrain or OverworldOutcome.MapBoundary
                when dungeon && movement == OverworldAction.North:
                playCue(Ultima1SoundCue.DungeonBlocked);
                break;
            case OverworldOutcome.Occupied when session.AreaEntry is null:
                playCue(Ultima1SoundCue.Collision);
                break;
        }
    }

    private void CueAttack(Ultima1AttackResult result, bool vehicle)
    {
        if (!SoundOn)
            return;
        switch (result.Outcome)
        {
            case Ultima1AttackOutcome.UnavailableWeapon or Ultima1AttackOutcome.UnavailableVehicle:
                playCue(Ultima1SoundCue.Rejection);
                return;
            case Ultima1AttackOutcome.InvalidDirection:
                return;
        }
        playCue(vehicle ? Ultima1SoundCue.Gunfire : Ultima1SoundCue.Swing);
        if (result.Outcome is Ultima1AttackOutcome.Hit or Ultima1AttackOutcome.Killed)
            playCue(Ultima1SoundCue.TargetHit);
    }

    private void CueCast(Ultima1CastResult? result)
    {
        if (result is null || !SoundOn)
            return;
        switch (result.Outcome)
        {
            case Ultima1CastOutcome.InvalidDirection:
                return;
            case Ultima1CastOutcome.Exhausted or Ultima1CastOutcome.DungeonOnly or Ultima1CastOutcome.Failed or
                Ultima1CastOutcome.NoEffect or Ultima1CastOutcome.UnavailableHere:
                playCue(Ultima1SoundCue.SpellFizzled);
                return;
            case Ultima1CastOutcome.Projectile:
                var landed = result.Projectile?.Outcome is Ultima1AttackOutcome.Hit or Ultima1AttackOutcome.Killed;
                if (session.AreaEntry is Ultima1DungeonEntry)
                {
                    // The dungeon spell sounds only when it strikes, using the magic cue.
                    playCue(landed ? Ultima1SoundCue.SpellSucceeded : Ultima1SoundCue.SpellFizzled);
                    return;
                }
                // [?] The surface Kill spell may also sound the magic cue before its projectile.
                playCue(Ultima1SoundCue.Swing);
                if (landed)
                    playCue(Ultima1SoundCue.TargetHit);
                return;
            default:
                playCue(Ultima1SoundCue.SpellSucceeded);
                return;
        }
    }

    private void CueSignpost(Ultima1SignpostVisit visit)
    {
        if (!SoundOn)
            return;
        if (visit.QuestCompleted)
            playCue(Ultima1SoundCue.Reward);
        if (visit.RewardName is not null)
            playCue(Ultima1SoundCue.Reward);
        else if (visit.Effect == Ultima1SignpostEffect.NoEffect)
            playCue(Ultima1SoundCue.SpellFizzled);
    }

    /// <summary>Creature and guard attacks of the last turn, in order.</summary>
    private void CueTurnAttacks()
    {
        if (!SoundOn)
            return;
        foreach (var attack in session.LastHostileAttacks)
        {
            playCue(Ultima1SoundCue.CreatureAttack);
            if (attack.ReachedPlayer && attack.Damage > 0)
                playCue(Ultima1SoundCue.PlayerDamaged);
        }
        foreach (var attack in session.LastDungeonAttacks)
        {
            playCue(Ultima1SoundCue.CreatureAttack);
            if (attack.Damage > 0)
                playCue(Ultima1SoundCue.PlayerDamaged);
        }
        // [?] The guard's blow sounds the swing; the settlement turn does not report which blows landed.
        foreach (var _ in session.LastGuardAttacks)
            playCue(Ultima1SoundCue.Swing);
    }

    /// <summary>Death sounds the damage cue three times; resurrection ends with the magic cue.</summary>
    private void CueLife()
    {
        if (lastAlive == session.IsAlive)
            return;
        lastAlive = session.IsAlive;
        if (SoundOn)
            playCue(lastAlive ? Ultima1SoundCue.Resurrection : Ultima1SoundCue.Death);
    }

    private void CueSpace(Ultima1SpaceFlight flight, Ultima1SpaceCommand? command, Ultima1SpaceEvent flightEvent)
    {
        if (!flight.Character.SoundEnabled)
            return;
        if (flight.Stage == Ultima1SpaceStage.Flight || flightEvent != Ultima1SpaceEvent.None)
            playCue(Ultima1SoundCue.SpaceFrame);
        if (command == Ultima1SpaceCommand.Fire && flightEvent is Ultima1SpaceEvent.Missed or
                Ultima1SpaceEvent.EnemyDestroyed or Ultima1SpaceEvent.SpaceAce)
            playCue(Ultima1SoundCue.Gunfire);
        switch (flightEvent)
        {
            case Ultima1SpaceEvent.EnemyDestroyed or Ultima1SpaceEvent.SpaceAce:
                playCue(Ultima1SoundCue.TargetHit);
                break;
            case Ultima1SpaceEvent.ShieldHit:
                // [?] An alien shot that misses also sounds the gunfire cue; flight reports only hits.
                playCue(Ultima1SoundCue.Gunfire);
                playCue(Ultima1SoundCue.PlayerDamaged);
                break;
            // Collisions are cued once for both packs by PlaySpaceEventCue.
        }
    }

    private void CueChamber(Ultima1MondainEncounter mondain)
    {
        foreach (var sound in mondain.Sounds)
        {
            playCue(sound switch
            {
                Ultima1ChamberSound.Refusal => Ultima1SoundCue.Rejection,
                Ultima1ChamberSound.Step => Ultima1SoundCue.Step,
                Ultima1ChamberSound.Blocked => Ultima1SoundCue.BlockedMove,
                Ultima1ChamberSound.Hurt => Ultima1SoundCue.PlayerDamaged,
                Ultima1ChamberSound.Swing => Ultima1SoundCue.Swing,
                Ultima1ChamberSound.MondainHit => Ultima1SoundCue.TargetHit,
                Ultima1ChamberSound.MondainAttacks => Ultima1SoundCue.CreatureAttack,
                Ultima1ChamberSound.Magic when mondain.PlayKillSound => Ultima1SoundCue.ChamberKill,
                Ultima1ChamberSound.Magic => Ultima1SoundCue.SpellSucceeded,
                _ => Ultima1SoundCue.SpellFizzled
            });
        }
    }
}
