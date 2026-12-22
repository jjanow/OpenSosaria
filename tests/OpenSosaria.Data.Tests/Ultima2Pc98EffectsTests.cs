using System.Buffers.Binary;
using OpenSosaria.Core;

namespace OpenSosaria.Data.Tests;

public class Ultima2Pc98EffectsTests
{
    /// <summary>Port 35h writes and the clocks from the first to the last, traced on an emulated PC-9801RS.</summary>
    [Theory]
    [InlineData(Ultima2Pc98Effect.Countdown, 17, 144_356)]
    [InlineData(Ultima2Pc98Effect.Refusal, 49, 154_756)]
    [InlineData(Ultima2Pc98Effect.Hit, 201, 235_961)]
    [InlineData(Ultima2Pc98Effect.MonsterAttack, 256, 299_361)]
    [InlineData(Ultima2Pc98Effect.Engine, 9, 9_689)]
    [InlineData(Ultima2Pc98Effect.Magic, 3121, 2_756_638)]
    [InlineData(Ultima2Pc98Effect.SpellFailed, 161, 117_682)]
    [InlineData(Ultima2Pc98Effect.PlayerAttack, 781, 759_151)]
    [InlineData(Ultima2Pc98Effect.Blast, 252, 298_690)]
    [InlineData(Ultima2Pc98Effect.Unused, 5, 493)]
    public void EffectsMatchTracedWriteCountsAndDurations(Ultima2Pc98Effect effect, int count, int clocks)
    {
        var writes = Ultima2Pc98Effects.Writes(effect);
        Assert.Equal(count, writes.Count);
        Assert.Equal(clocks, writes.Skip(1).Sum(write => write.DelayClocks));
        Assert.True(writes[0].Gate);
        Assert.False(writes[^1].Gate);
        // The original toggles; only a final restore can repeat the closed level.
        for (var index = 1; index < count - 1; index++)
            Assert.NotEqual(writes[index - 1].Gate, writes[index].Gate);
    }

    [Theory]
    [InlineData(Ultima2Pc98Effect.Countdown, 1, new[] { 9022, 9022 })]
    [InlineData(Ultima2Pc98Effect.Refusal, 47, new[] { 3224, 3228 })]
    [InlineData(Ultima2Pc98Effect.Hit, 1, new[] { 1246, 1291, 1336 })]
    [InlineData(Ultima2Pc98Effect.Engine, 6, new[] { 1471, 1516, 22 })]
    [InlineData(Ultima2Pc98Effect.Magic, 119, new[] { 20, 1750, 29, 1739 })]
    [InlineData(Ultima2Pc98Effect.SpellFailed, 1, new[] { 1451, 1442, 1433 })]
    [InlineData(Ultima2Pc98Effect.PlayerAttack, 778, new[] { 2144, 245, 31 })]
    [InlineData(Ultima2Pc98Effect.Blast, 1, new[] { 65, 74, 83 })]
    public void EffectsMatchTracedIntervals(Ultima2Pc98Effect effect, int first, int[] clocks) =>
        Assert.Equal(clocks, Ultima2Pc98Effects.Writes(effect).Skip(first).Take(clocks.Length).Select(write => write.DelayClocks));

    [Fact]
    public void RenderedGateCarriesTheFixedToneForTheWholeEffect()
    {
        var pcm = Ultima2Pc98Effects.Render(Ultima2Pc98Effect.Countdown);
        var samples = Enumerable.Range(0, pcm.Length / 2)
            .Select(index => BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(index * 2))).ToArray();
        Assert.Equal(Math.Ceiling(144_356.0 * Ultima2Pc98Effects.SampleRate / Ultima2Pc98Effects.CpuClockRate), samples.Length);
        // The gate opens for 565 us. The 2 kHz tone is high for the first 12 samples and low for the next 12.
        Assert.All(samples[..12], sample => Assert.Equal(27_000, sample));
        Assert.All(samples[12..24], sample => Assert.Equal(0, sample));
        Assert.All(samples[28..48], sample => Assert.Equal(0, sample));
    }

    [Fact]
    public void EveryEventHasEffectsAndItsRenderedLengthIsItsDuration()
    {
        foreach (var soundEvent in Enum.GetValues<Ultima2Pc98SoundEvent>())
        {
            Assert.NotEmpty(Ultima2Pc98Effects.Steps(soundEvent));
            var seconds = Ultima2Pc98Effects.Render(soundEvent).Length / 2.0 / Ultima2Pc98Effects.SampleRate;
            Assert.Equal(Ultima2Pc98Effects.Duration(soundEvent).TotalSeconds, seconds, 0.001);
        }
    }

    [Fact]
    public void MutedPlayWaitsOnlyWhereTheOriginalSubstitutesATimer()
    {
        Assert.Equal(54.945, Ultima2Pc98Effects.WaitCount.TotalMilliseconds, 0.01);
        Assert.Equal(45 * Ultima2Pc98Effects.WaitCount, Ultima2Pc98Effects.Duration(Ultima2Pc98SoundEvent.Trap, muted: true));
        Assert.Equal(TimeSpan.Zero, Ultima2Pc98Effects.Duration(Ultima2Pc98SoundEvent.CommandRefused, muted: true));
    }

    [Fact]
    public void DosTrapDamageAndInteriorSwingAreSilentButOtherDamageSounds()
    {
        Ultima2SoundCue[] cues = [Ultima2SoundCue.Attack, Ultima2SoundCue.Impact, Ultima2SoundCue.Trap,
            Ultima2SoundCue.Damage, Ultima2SoundCue.Damage, Ultima2SoundCue.Damage, Ultima2SoundCue.Damage,
            Ultima2SoundCue.Damage, Ultima2SoundCue.MonsterApproach, Ultima2SoundCue.Cast, Ultima2SoundCue.SpellRefused];
        Assert.Equal(new Ultima2Pc98SoundEvent?[] { null, Ultima2Pc98SoundEvent.TargetHit, Ultima2Pc98SoundEvent.Trap,
            null, null, null, null, Ultima2Pc98SoundEvent.InteriorPlayerHit, Ultima2Pc98SoundEvent.MonsterAttack,
            Ultima2Pc98SoundEvent.Magic, Ultima2Pc98SoundEvent.SpellFailed }, Ultima2Pc98Effects.FromDos(cues));
    }

    [Theory]
    [InlineData(0, 1, Ultima2EarthArea.Surface, 2)]
    [InlineData(1, 1, Ultima2EarthArea.Surface, 8)]
    [InlineData(2, 2, Ultima2EarthArea.Surface, 8)]
    [InlineData(3, 3, Ultima2EarthArea.Surface, 9)]
    [InlineData(9, 9, Ultima2EarthArea.Surface, 9)]
    [InlineData(0, 3, Ultima2EarthArea.Village, 4)]
    [InlineData(4, 4, Ultima2EarthArea.Town, 4)]
    [InlineData(0, 0, Ultima2EarthArea.Castle, 10)]
    [InlineData(0, 3, Ultima2EarthArea.Castle, 3)]
    [InlineData(9, 9, Ultima2EarthArea.Castle, 3)]
    [InlineData(0, 2, Ultima2EarthArea.Dungeon, 5)]
    [InlineData(5, 5, Ultima2EarthArea.Tower, 6)]
    public void PlaySongsFollowPlanetEraAndArea(int planet, int world, Ultima2EarthArea area, int song) =>
        Assert.Equal(song, Ultima2Pc98SongChoice.For(new(Ultima2Pc98MusicScene.Play, planet, world, area)));

    [Theory]
    [InlineData(Ultima2Pc98MusicScene.Title, 1)]
    [InlineData(Ultima2Pc98MusicScene.StartMenu, 0)]
    [InlineData(Ultima2Pc98MusicScene.Creation, 0)]
    [InlineData(Ultima2Pc98MusicScene.Space, 0)]
    [InlineData(Ultima2Pc98MusicScene.Dead, 0)]
    [InlineData(Ultima2Pc98MusicScene.MinaxDefeated, 0)]
    [InlineData(Ultima2Pc98MusicScene.Ending, 7)]
    public void OtherScenesHaveOneSongOrSilence(Ultima2Pc98MusicScene scene, int song) =>
        Assert.Equal(song, Ultima2Pc98SongChoice.For(new(scene)));

    [Fact]
    public void AChangeOfPlaceRestartsEvenTheSameSong()
    {
        var medieval = new Ultima2Pc98MusicPlace(Ultima2Pc98MusicScene.Play, 0, 2);
        Assert.False(Ultima2Pc98SongChoice.Restarts(medieval, medieval));
        Assert.True(Ultima2Pc98SongChoice.Restarts(medieval, medieval with { World = 3 }));
        Assert.False(Ultima2Pc98SongChoice.Restarts(medieval, new(Ultima2Pc98MusicScene.Space)));
        Assert.True(Ultima2Pc98SongChoice.Restarts(new(Ultima2Pc98MusicScene.Space), medieval));
    }
}
