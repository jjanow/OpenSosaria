using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class PcSpeakerTests
{
    [Fact]
    public void SamplesAverageTheSpeakerLevelOverTheirSpan()
    {
        var pcm = PcSpeaker.Synthesize([249, 249, 249, 249]);

        var samples = Enumerable.Range(0, pcm.Length / sizeof(short)).Select(index =>
            BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(index * sizeof(short)))).ToArray();

        // Each interval lasts about 2.504 output samples and the line starts low.
        Assert.Equal(new short[] { 0, 0, 2031, 4096, 4096, 35, 0, 1996, 4096, 4096, 69 }, samples);
    }

    [Fact]
    public void KeepsTheEnergyOfPulsesShorterThanASample()
    {
        var pcm = PcSpeaker.Synthesize([100, 23, 100, 23]);

        var total = Enumerable.Range(0, pcm.Length / sizeof(short)).Sum(index =>
            BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(index * sizeof(short))));

        // 46 high clocks at 48 kHz carry about 1,895 sample units of level 4,096.
        Assert.InRange(total, 1893, 1897);
    }

    [Fact]
    public void SplitsAFinalRestorePulseAcrossTheSamplesItStraddles()
    {
        // A pulse-pair cue ends high for 94 clocks before the restore: here from clock 150 to 244, crossing the
        // boundary between samples 1 and 2 (99.43 clocks each). Each sample gets the share of the pulse it covers.
        var pcm = PcSpeaker.Synthesize([150, 94]);

        var samples = Enumerable.Range(0, pcm.Length / sizeof(short)).Select(index =>
            BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(index * sizeof(short)))).ToArray();

        Assert.Equal(new short[] { 0, 2013, 1859 }, samples);
        Assert.InRange(samples.Sum(sample => sample), 3871, 3873);
    }

    [Fact]
    public void MapsCuesToTheirLibraryRoutinesAndQueuesThem()
    {
        var cues = Enumerable.Range(0, Ultima1DosAudio.CueCount)
            .Select(index => Enumerable.Repeat(1000 + index, 2).ToArray()).ToArray();
        var speaker = new PcSpeaker(new Ultima1DosAudio(cues));

        Assert.Equal(Ultima1DosSpeakerCue.Refusal, PcSpeaker.Routine(Ultima1SoundCue.Rejection));
        Assert.Equal(Ultima1DosSpeakerCue.Refusal, PcSpeaker.Routine(Ultima1SoundCue.Allocation));
        Assert.Equal(Ultima1DosSpeakerCue.Hit, PcSpeaker.Routine(Ultima1SoundCue.Trap));
        Assert.Equal(Ultima1DosSpeakerCue.Magic, PcSpeaker.Routine(Ultima1SoundCue.Donation));
        Assert.Equal(Ultima1DosSpeakerCue.Magic, PcSpeaker.Routine(Ultima1SoundCue.ChamberKill));
        Assert.Null(speaker.GetSample(Ultima1SoundCue.AttackMissed));
        Assert.True(speaker.GetSample(Ultima1SoundCue.Step)!.Value.Queued);
        Assert.InRange(speaker.GetSample(Ultima1SoundCue.Death)!.Value.Pcm.Length,
            3 * speaker.GetSample(Ultima1SoundCue.TargetHit)!.Value.Pcm.Length - 4,
            3 * speaker.GetSample(Ultima1SoundCue.TargetHit)!.Value.Pcm.Length);
    }

    [Fact]
    public void EveryCueButTheVitesseOnlyCuesHasASpeakerRoutine()
    {
        // The Vitesse pack sends these for its own samples; the DOS pack hears the same events through its own cues.
        Ultima1SoundCue[] vitesseOnly =
        [
            Ultima1SoundCue.AttackMissed, Ultima1SoundCue.AttackHit, Ultima1SoundCue.GuardAttack,
            Ultima1SoundCue.SpellCast, Ultima1SoundCue.SpellFailed, Ultima1SoundCue.QuestCompleted,
            Ultima1SoundCue.ShipFired, Ultima1SoundCue.Thrust, Ultima1SoundCue.Docked, Ultima1SoundCue.EnemyDestroyed,
            Ultima1SoundCue.ShipHit, Ultima1SoundCue.Incinerated, Ultima1SoundCue.HyperJump, Ultima1SoundCue.Landed,
            Ultima1SoundCue.PromptTimeout, Ultima1SoundCue.ContainerOpened, Ultima1SoundCue.CoffinOpened,
        ];
        var silent = Enum.GetValues<Ultima1SoundCue>().Where(cue => PcSpeaker.Routine(cue) is null);

        Assert.Equal(vitesseOnly, silent);
        Assert.Equal(Ultima1DosSpeakerCue.Refusal, PcSpeaker.Routine(Ultima1SoundCue.SettlementBlocked));
        Assert.Equal(Ultima1DosSpeakerCue.Bump, PcSpeaker.Routine(Ultima1SoundCue.DungeonBlocked));
        Assert.Equal(Ultima1DosSpeakerCue.Frame, PcSpeaker.Routine(Ultima1SoundCue.SpaceFrame));
        Assert.Equal(Ultima1DosSpeakerCue.Gunfire, PcSpeaker.Routine(Ultima1SoundCue.AlienFired));
        Assert.Equal(Ultima1DosSpeakerCue.Magic, PcSpeaker.Routine(Ultima1SoundCue.DungeonQuest));
        Assert.Equal(Ultima1DosSpeakerCue.Magic, PcSpeaker.Routine(Ultima1SoundCue.SignpostQuest));
    }

    [Fact]
    public void ASpaceFrameClicksAtItsStartAndEnd()
    {
        var cues = Enumerable.Range(0, Ultima1DosAudio.CueCount)
            .Select(index => Enumerable.Repeat(1000 + index, 4).ToArray()).ToArray();
        var speaker = new PcSpeaker(new Ultima1DosAudio(cues));

        var frame = speaker.GetSample(Ultima1SoundCue.SpaceFrame)!.Value.Pcm;
        var click = cues[(int)Ultima1DosSpeakerCue.Frame];
        // The second click follows the front view's drawing time, with the line low.
        Assert.Equal(PcSpeaker.Synthesize([.. click, click[0] + PcSpeaker.FrameDrawClocks, .. click[1..]]), frame);
    }

    [Theory]
    [InlineData((int)Ultima1SoundCue.StreakFrame, PcSpeaker.StreakDrawClocks)]
    [InlineData((int)Ultima1SoundCue.WarpFrame, PcSpeaker.WarpDrawClocks)]
    public void TheJumpsStarFramesClickTheirOwnDrawingTimeApart(int cue, int drawing)
    {
        var cues = Enumerable.Range(0, Ultima1DosAudio.CueCount)
            .Select(index => Enumerable.Repeat(1000 + index, 4).ToArray()).ToArray();
        var speaker = new PcSpeaker(new Ultima1DosAudio(cues));
        var click = cues[(int)Ultima1DosSpeakerCue.Frame];

        Assert.Equal(PcSpeaker.Synthesize([.. click, click[0] + drawing, .. click[1..]]),
            speaker.GetSample((Ultima1SoundCue)cue)!.Value.Pcm);
    }

    [Fact]
    public void AFrameDrawsForTheCycleExactTime()
    {
        // MartyPC with a CGA card and the IBM BIOS (s160) logged each click's writes over 1,496 clocks and 187,136
        // clocks from a frame's first click to its second (median of 28 front-view frames): 39.5 ms between the clicks'
        // starts at 4.77 MHz.
        const int clickWrites = 1_496;

        Assert.InRange(PcSpeaker.FrameDrawClocks + clickWrites, 188_532, 188_732);
    }
}
