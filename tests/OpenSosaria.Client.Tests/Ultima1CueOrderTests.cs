using System.Buffers.Binary;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>Drives the Client's surface session through commands and checks the speaker cues it sends
/// (docs/re/ultima1/dos-speaker.md#opensosaria).</summary>
public sealed class Ultima1CueOrderTests
{
    private const ushort Creature = 27;

    [Fact]
    public void AKillingBlowSwingsThenHits()
    {
        var (client, cues) = Start(Duel(sound: true));

        client.Input('a');
        Assert.Empty(cues);
        client.Input('\0', OverworldAction.East);

        Assert.Equal([Ultima1SoundCue.Swing, Ultima1SoundCue.TargetHit, Ultima1SoundCue.AttackHit], cues);
        Assert.Equal([Ultima1DosSpeakerCue.Swing, Ultima1DosSpeakerCue.Hit], Routines(cues));
    }

    [Fact]
    public void ARefusalSoundsBeforeTheCreatureAttacksOfItsTurn()
    {
        var (client, cues) = Start(Ambush(sound: true));
        client.Input(' ');
        cues.Clear();

        client.Input('j');

        Assert.Contains(client.Session.LastHostileAttacks, attack => attack.ReachedPlayer && attack.Damage > 0);
        Assert.Equal([Ultima1SoundCue.Rejection, .. TurnAttackCues(client.Session)], cues);
        Assert.Equal(Ultima1DosSpeakerCue.Refusal, Routines(cues)[0]);
        Assert.Equal([Ultima1DosSpeakerCue.Attacked, Ultima1DosSpeakerCue.Hit], Routines(cues)[1..3]);
    }

    /// <summary>Each creature attack of the last turn: its attack cue, then the damage cue if it hurt.</summary>
    private static List<Ultima1SoundCue> TurnAttackCues(Ultima1Session session)
    {
        Assert.NotEmpty(session.LastHostileAttacks);
        List<Ultima1SoundCue> cues = [];
        foreach (var attack in session.LastHostileAttacks)
        {
            cues.Add(Ultima1SoundCue.CreatureAttack);
            if (attack.ReachedPlayer && attack.Damage > 0)
                cues.Add(Ultima1SoundCue.PlayerDamaged);
        }
        return cues;
    }

    [Fact]
    public void NoiseSilencesEveryCueUntilItIsSwitchedBackOn()
    {
        var (client, cues) = Start(Ambush(sound: true));
        client.Input(' ');
        cues.Clear();

        client.Input('n');
        Assert.False(client.Session.Character.SoundEnabled);
        Assert.Equal(new List<Ultima1SoundCue>(), cues);
        client.Input('j');
        Assert.Equal(new List<Ultima1SoundCue>(), cues);
        client.Input('a');
        client.Input('\0', OverworldAction.East);
        client.Input('\0', OverworldAction.North);
        Assert.Empty(cues);

        // Noise spends a turn: the creature's attack in the turn that switches sound back on is heard.
        client.Input('n');
        Assert.True(client.Session.Character.SoundEnabled);
        Assert.Equal(TurnAttackCues(client.Session), cues);
        Assert.NotEmpty(cues);
        cues.Clear();
        client.Input('j');
        Assert.Equal([Ultima1SoundCue.Rejection, .. TurnAttackCues(client.Session)], cues);
    }

    [Fact]
    public void ASavedSoundSwitchThatIsOffKeepsTheSessionSilent()
    {
        var (client, cues) = Start(Ambush(sound: false));

        client.Input(' ');
        client.Input('j');
        client.Input('a');
        client.Input('\0', OverworldAction.East);

        Assert.NotEmpty(client.Session.LastHostileAttacks);
        Assert.Empty(cues);
    }

    [Fact]
    public void SpeakerCuesPlayOneAfterAnotherInTheOrderSent()
    {
        var (client, cues) = Start(Ambush(sound: true));
        client.Input(' ');
        client.Input('j');
        client.Input('a');
        client.Input('\0', OverworldAction.East);
        Assert.True(cues.Count >= 5);

        // The DOS pack's routines block the original program, so each waits for the one before it.
        var speaker = new PcSpeaker(new Ultima1DosAudio(Enumerable.Range(0, Ultima1DosAudio.CueCount)
            .Select(index => Enumerable.Repeat(1000 + index, 4).ToArray()).ToArray()));
        var started = new List<Ultima1SoundCue>();
        var playing = false;
        var queue = new Ultima1CueQueue<Ultima1SoundCue>(cue => { started.Add(cue); playing = true; }, () => playing);
        var sent = new List<Ultima1SoundCue>();
        foreach (var cue in cues)
        {
            if (speaker.GetSample(cue) is not { } sample)
                continue;
            Assert.True(sample.Queued);
            sent.Add(cue);
            queue.Play(cue, sample.Queued);
        }

        Assert.Equal([sent[0]], started);
        Assert.Equal(sent.Count - 1, queue.Waiting);
        queue.Update();
        Assert.Single(started);
        while (queue.Waiting > 0)
        {
            playing = false;
            queue.Update();
        }
        Assert.Equal(sent, started);
        Assert.DoesNotContain(Ultima1SoundCue.AttackHit, sent);
    }

    [Fact]
    public void AReplacingSampleStillWaitsBehindQueuedSpeakerCues()
    {
        var started = new List<string>();
        var playing = false;
        var queue = new Ultima1CueQueue<string>(name => { started.Add(name); playing = true; }, () => playing);

        queue.Play("refusal", queued: true);
        queue.Play("vitesse effect", queued: false);
        queue.Play("hit", queued: true);
        playing = false;
        queue.Update();
        playing = false;
        queue.Update();

        Assert.Equal(["refusal", "vitesse effect", "hit"], started);
    }

    private static Ultima1DosSpeakerCue[] Routines(IEnumerable<Ultima1SoundCue> cues) =>
        [.. cues.Select(PcSpeaker.Routine).OfType<Ultima1DosSpeakerCue>()];

    private static (Ultima1SurfaceClient Client, List<Ultima1SoundCue> Cues) Start(Ultima1Session session)
    {
        var cues = new List<Ultima1SoundCue>();
        return (new Ultima1SurfaceClient(session, cues.Add), cues);
    }

    /// <summary>A dagger wielder beside a weak creature it kills in one blow.</summary>
    private static Ultima1Session Duel(bool sound)
    {
        var slot = Slot(sound, x: 1, y: 0);
        SetWord(slot, 0x18, 20);
        SetWord(slot, 0x1a, 100);
        PutObject(slot, 1, Creature, x: 2, y: 0, hits: 24);
        return Session(new(4, 1, [1, 1, 1, 1]), slot, monsterDamage: [0, 0, 0, 0, 2]);
    }

    /// <summary>A creature that strikes the player each turn and survives one dagger blow.</summary>
    private static Ultima1Session Ambush(bool sound)
    {
        var slot = Slot(sound, x: 1, y: 1);
        SetWord(slot, 0x28, 200);
        PutObject(slot, 1, Creature, x: 2, y: 1, hits: 250);
        return Session(new(3, 3, Enumerable.Repeat((byte)1, 9).ToArray()), slot,
            monsterDamage: Enumerable.Repeat((ushort)4, 15).ToArray());
    }

    private static Ultima1Session Session(OverworldMap<byte> map, byte[] slot, ushort[] monsterDamage)
    {
        var text = new Ultima1TextCatalogue(id => id.ToString(), (list, index) => $"{list} {index}", (_, _) => []);
        var rules = new Ultima1Rules([0], new ushort[15], monsterDamage, [0, 1],
            [100, 0, 0, 0, 0, 0, 0, 0], [2, 1, 2, 3, 4, 3, 1, 0]) { Text = text };
        using var stream = new MemoryStream(slot);
        return new(map, Ultima1DosSave.Read(stream), _ => { }, rules, default);
    }

    private static byte[] Slot(bool sound, ushort x, ushort y)
    {
        var slot = new byte[Ultima1DosSave.RecordLength];
        "Rill"u8.CopyTo(slot);
        SetWord(slot, 0x16, 120);
        SetWord(slot, 0x28, 8);
        SetWord(slot, 0x2a, 1);
        SetWord(slot, 0x38, (ushort)(sound ? 1 : 0));
        SetWord(slot, 0x34, x);
        SetWord(slot, 0x36, y);
        PutObject(slot, 0, 10, x, y, hits: 0);
        return slot;
    }

    private static void PutObject(byte[] slot, ushort index, ushort frame, ushort x, ushort y, ushort hits)
    {
        SetWord(slot, 0xaa, index);
        var offset = 0xb4 + 16 * index;
        SetWord(slot, offset, frame);
        SetWord(slot, offset + 4, x);
        SetWord(slot, offset + 6, y);
        SetWord(slot, offset + 8, hits);
    }

    private static void SetWord(byte[] slot, int offset, ushort value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(slot.AsSpan(offset), value);
}
