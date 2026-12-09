using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public class Ultima1IigsPlaybackTests
{
    [Fact]
    public void LowRateSampleIsResampledToSignedPcmAtSupportedRate()
    {
        var playback = new Ultima1IigsPlayback(new Dictionary<uint, Ultima1IigsSample>
        {
            [3] = new(5500, new byte[] { 0, 255 })
        });

        var result = Assert.IsType<Ultima1SoundSample>(playback.GetSample(Ultima1SoundCue.BlockedMove));

        Assert.Equal(8000, result.SampleRate);
        Assert.Equal(6, result.Pcm.Length);
        Assert.Equal(short.MinValue, BinaryPrimitives.ReadInt16LittleEndian(result.Pcm));
        Assert.Equal((short)12112, BinaryPrimitives.ReadInt16LittleEndian(result.Pcm.AsSpan(2)));
        Assert.Equal((short)32512, BinaryPrimitives.ReadInt16LittleEndian(result.Pcm.AsSpan(4)));
        Assert.Null(playback.GetSample(Ultima1SoundCue.Allocation));
    }

    [Fact]
    public void SoundCuesThatShareAnOriginalSampleReuseTheConvertedWaveform()
    {
        var playback = new Ultima1IigsPlayback(new Dictionary<uint, Ultima1IigsSample>
        {
            [9] = new(10000, new byte[] { 128, 129 })
        });

        var hit = Assert.IsType<Ultima1SoundSample>(playback.GetSample(Ultima1SoundCue.AttackHit));
        var damaged = Assert.IsType<Ultima1SoundSample>(playback.GetSample(Ultima1SoundCue.PlayerDamaged));

        Assert.Same(hit.Pcm, damaged.Pcm);
        Assert.Equal(10000, hit.SampleRate);
        Assert.Equal(new byte[] { 0, 0, 0, 1 }, hit.Pcm);
    }

    [Theory]
    [InlineData((int)Ultima1SoundCue.GuardAttack, 1u)]
    [InlineData((int)Ultima1SoundCue.Rejection, 13u)]
    [InlineData((int)Ultima1SoundCue.PromptTimeout, 3u)]
    [InlineData((int)Ultima1SoundCue.AlienFired, 6u)]
    [InlineData((int)Ultima1SoundCue.Donation, 8u)]
    [InlineData((int)Ultima1SoundCue.Resurrection, 8u)]
    [InlineData((int)Ultima1SoundCue.Reward, 8u)]
    [InlineData((int)Ultima1SoundCue.PlayerDamaged, 9u)]
    [InlineData((int)Ultima1SoundCue.ContainerOpened, 10u)]
    [InlineData((int)Ultima1SoundCue.Trap, 14u)]
    [InlineData((int)Ultima1SoundCue.CoffinAmbush, 17u)]
    [InlineData((int)Ultima1SoundCue.SpellFailed, 2u)]
    [InlineData((int)Ultima1SoundCue.BlockedMove, 3u)]
    [InlineData((int)Ultima1SoundCue.Collision, 4u)]
    [InlineData((int)Ultima1SoundCue.Thrust, 5u)]
    [InlineData((int)Ultima1SoundCue.Landed, 5u)]
    [InlineData((int)Ultima1SoundCue.AttackMissed, 7u)]
    [InlineData((int)Ultima1SoundCue.SpellCast, 8u)]
    [InlineData((int)Ultima1SoundCue.AttackHit, 9u)]
    [InlineData((int)Ultima1SoundCue.ShipHit, 9u)]
    [InlineData((int)Ultima1SoundCue.Docked, 11u)]
    [InlineData((int)Ultima1SoundCue.ShipFired, 12u)]
    [InlineData((int)Ultima1SoundCue.EnemyDestroyed, 14u)]
    [InlineData((int)Ultima1SoundCue.Incinerated, 14u)]
    [InlineData((int)Ultima1SoundCue.HyperJump, 15u)]
    [InlineData((int)Ultima1SoundCue.ChamberKill, 16u)]
    [InlineData((int)Ultima1SoundCue.QuestCompleted, 18u)]
    public void EachCueUsesTheSampleTheOriginalPlaysForThatEvent(int cueValue, uint sample)
    {
        var cue = (Ultima1SoundCue)cueValue;
        var samples = Enumerable.Range(1, 18).ToDictionary(id => (uint)id,
            id => new Ultima1IigsSample(8000 + id * 100, new byte[] { 128 }));
        var playback = new Ultima1IigsPlayback(samples);

        Assert.Equal(8000 + (int)sample * 100, Assert.IsType<Ultima1SoundSample>(playback.GetSample(cue)).SampleRate);
    }

    [Fact]
    public void EffectsTheOriginalWaitsAroundAreQueued()
    {
        var samples = Enumerable.Range(1, 18).ToDictionary(id => (uint)id,
            id => new Ultima1IigsSample(8000, new byte[] { 128 }));
        var playback = new Ultima1IigsPlayback(samples);

        Assert.True(playback.GetSample(Ultima1SoundCue.PlayerDamaged)!.Value.Queued);
        Assert.True(playback.GetSample(Ultima1SoundCue.CoffinAmbush)!.Value.Queued);
        Assert.True(playback.GetSample(Ultima1SoundCue.AttackHit)!.Value.Queued);
        Assert.False(playback.GetSample(Ultima1SoundCue.AttackMissed)!.Value.Queued);
        Assert.False(playback.GetSample(Ultima1SoundCue.GuardAttack)!.Value.Queued);
        Assert.Null(playback.GetSample(Ultima1SoundCue.DungeonQuest));
        Assert.Null(playback.GetSample(Ultima1SoundCue.SignpostQuest));
    }
}
