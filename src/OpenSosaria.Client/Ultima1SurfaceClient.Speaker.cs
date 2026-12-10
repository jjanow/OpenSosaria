using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>Sends the cues the DOS program sounds for each command result (docs/re/ultima1/dos-speaker.md).</summary>
/// <remarks>A presentation pack without a sample for a cue stays silent, so these cues only add sound.</remarks>
internal sealed partial class Ultima1SurfaceClient
{
    private bool lastAlive = true;
    // Frames of the jump to light speed still to click, one per front-view poll.
    private int pendingFrames;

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
        CueDungeonQuest(result);
    }

    /// <summary>A dungeon kill that completes a castle quest plays the magic cue after its notice.</summary>
    private void CueDungeonQuest(Ultima1AttackResult? result)
    {
        if (result?.Dungeon is { QuestCompleted: true })
            playCue(Ultima1SoundCue.DungeonQuest);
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
                    CueDungeonQuest(result.Projectile);
                    return;
                }
                // Outdoors, Magic Missile and Kill sound the magic cue, then launch like a weapon.
                playCue(Ultima1SoundCue.SpellSucceeded);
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
            playCue(Ultima1SoundCue.SignpostQuest);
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
        // People step first, then each guard announces its attack and swings, and a landed blow hurts.
        foreach (var sound in session.LastSettlementSounds)
        {
            switch (sound)
            {
                case Ultima1SettlementSound.PersonStep:
                    playCue(Ultima1SoundCue.Step);
                    break;
                case Ultima1SettlementSound.GuardSwing:
                    playCue(Ultima1SoundCue.GuardAttack);
                    playCue(Ultima1SoundCue.Swing);
                    break;
                case Ultima1SettlementSound.PlayerHurt:
                    playCue(Ultima1SoundCue.PlayerDamaged);
                    break;
            }
        }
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
        shieldHitCued = flight.LastSounds.Contains(Ultima1SpaceSound.ShieldHit);
        if (!flight.Character.SoundEnabled)
        {
            pendingFrames = 0;
            return;
        }
        // Only the front view draws frames. The jump to light speed draws hundreds in one command; the Client
        // clicks them one per front-view poll after the first, at the pace it draws flight frames.
        // [?] The original paces them by its own drawing time: on the XT a front-view poll took about 167 ms at the
        // prompt (docs/re/ultima1/dos-speaker.md, "Frame clicks"); the Client polls flight every 50 ms.
        var frames = 0;
        foreach (var sound in flight.LastSounds)
        {
            switch (sound)
            {
                case Ultima1SpaceSound.Frame when frames++ == 0:
                    playCue(Ultima1SoundCue.SpaceFrame);
                    if (pendingFrames > 0)
                        pendingFrames--;
                    break;
                case Ultima1SpaceSound.Frame:
                    pendingFrames++;
                    break;
                case Ultima1SpaceSound.AlienFired:
                    playCue(Ultima1SoundCue.AlienFired);
                    break;
                case Ultima1SpaceSound.ShieldHit:
                    playCue(Ultima1SoundCue.PlayerDamaged);
                    break;
            }
        }
        if (frames == 0 && (flight.View != Ultima1SpaceView.Front || flight.Stage != Ultima1SpaceStage.Flight))
            pendingFrames = 0;
        if (command == Ultima1SpaceCommand.Fire && flightEvent is Ultima1SpaceEvent.Missed or
                Ultima1SpaceEvent.EnemyDestroyed or Ultima1SpaceEvent.SpaceAce)
            playCue(Ultima1SoundCue.Gunfire);
        if (flightEvent is Ultima1SpaceEvent.EnemyDestroyed or Ultima1SpaceEvent.SpaceAce)
            playCue(Ultima1SoundCue.TargetHit);
        // Collisions are cued once for both packs by PlaySpaceEventCue.
    }

    private void CueChamber(Ultima1MondainEncounter mondain)
    {
        foreach (var sound in mondain.Sounds)
        {
            // The DOS speaker cue; an attack aimed at Mondain has none of its own.
            Ultima1SoundCue? cue = sound switch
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
                Ultima1ChamberSound.AimedAtMondain => null,
                _ => Ultima1SoundCue.SpellFizzled
            };
            if (cue is { } speaker)
                playCue(speaker);
            // The Vitesse samples for the same events; the DOS pack has no routine for these cues. The Vitesse
            // program plays its miss sample when a weapon attack is aimed along Mondain's line, before the roll.
            Ultima1SoundCue? sample = sound switch
            {
                Ultima1ChamberSound.MondainAttacks => Ultima1SoundCue.GuardAttack,
                Ultima1ChamberSound.MondainHit => Ultima1SoundCue.AttackHit,
                Ultima1ChamberSound.Magic when !mondain.PlayKillSound => Ultima1SoundCue.SpellCast,
                Ultima1ChamberSound.Fizzle => Ultima1SoundCue.SpellFailed,
                Ultima1ChamberSound.AimedAtMondain => Ultima1SoundCue.AttackMissed,
                _ => null
            };
            if (sample is { } companion)
                playCue(companion);
        }
    }
}
