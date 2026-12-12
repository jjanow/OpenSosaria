using OpenSosaria.Core;

namespace OpenSosaria.Client.Tests;

/// <summary>The Vitesse pack's flight pace (docs/re/ultima1/space-flight.md, "Vitesse pace").</summary>
public sealed class Ultima1VitessePaceTests
{
    private static readonly TimeSpan HeartbeatTick = TimeSpan.FromTicks(166_667);
    private static readonly TimeSpan Millisecond = TimeSpan.FromMilliseconds(1);

    [Fact]
    public void TheViewsStepOnHeartbeatCounts()
    {
        Assert.Equal(HeartbeatTick * 4, Ultima1SurfaceClient.VitesseStepPeriod(Ultima1SpaceView.Front));
        Assert.Equal(HeartbeatTick * 6, Ultima1SurfaceClient.VitesseStepPeriod(Ultima1SpaceView.Top));
    }

    [Theory]
    [InlineData(1, 0x80)]
    [InlineData(5, 0x40)]
    [InlineData(8, 0x10)]
    public void ASpeedStoresItsTableValue(int speed, int value) =>
        Assert.Equal(value, Ultima1SurfaceClient.VitesseSpeedValue(speed));

    [Theory]
    // KEGS, s160, music off, from the key to " complete.": 3.98-4.00 s from speed 8, 6.24-6.25 s from speed 1,
    // 4.08-4.09 s and 6.39 s with an alien ship, 3.78-3.80 s from speed 8 with the sound off.
    [InlineData(8, false, true, 3.99)]
    [InlineData(1, false, true, 6.23)]
    [InlineData(8, true, true, 4.08)]
    [InlineData(1, true, true, 6.37)]
    [InlineData(8, false, false, 3.78)]
    public void TheJumpLastsAsInKegs(int speed, bool alien, bool sound, double seconds)
    {
        var (_, complete) = Ultima1SurfaceClient.VitesseJumpTimes(speed, alien, sound);
        Assert.InRange(complete.TotalSeconds, seconds * 0.99, seconds * 1.01);
    }

    [Fact]
    public void MusicLengthensTheJump()
    {
        // KEGS, s160: four jumps from speed 8 with the song playing took 4.69-5.42 s.
        var (_, complete) = Ultima1SurfaceClient.VitesseJumpTimes(8, false, music: true);
        Assert.InRange(complete.TotalSeconds, 4.69, 5.42);
    }

    [Fact]
    public void TheJumpLowersTheSpeedBeforeLightSpeed()
    {
        // "..." then 15 erasing steps from speed 8 (10h), 127 from speed 1; KEGS 153 ms and 1,278 ms.
        Assert.Equal(TimeSpan.FromTicks(24_000 + 15 * 100_500),
            Ultima1SurfaceClient.VitesseJumpTimes(8, false).LightSpeed);
        Assert.Equal(TimeSpan.FromTicks(24_000 + 127 * 102_700),
            Ultima1SurfaceClient.VitesseJumpTimes(1, true).LightSpeed);
    }

    [Fact]
    public void TheTopViewTakesAKeyAtTheNextStepEverySixTicks()
    {
        var client = Aligned(Flying());
        AssertNextStepAfter(client, HeartbeatTick * 6);
    }

    [Theory]
    [InlineData('1')]
    [InlineData('8')]
    public void TheFrontViewStepsEveryFourTicksAtAnySpeed(char speed)
    {
        var client = Flying();
        foreach (var key in new[] { 'v', speed })
        {
            client.Input(key);
            client.Advance(0, TimeSpan.FromSeconds(1));
        }
        Assert.Equal(speed - '0', client.Session.Space!.Speed);

        AssertNextStepAfter(Aligned(client), HeartbeatTick * 4);
    }

    [Fact]
    public void ThrustRunsAtOnceAndRestartsTheTopViewCount()
    {
        var client = Aligned(Flying());
        client.Advance(0, HeartbeatTick * 3);
        var drift = client.Session.Space!.Drift;

        client.Input('\0', OverworldAction.North);
        Assert.NotEqual(drift, client.Session.Space!.Drift);

        // The next key waits the thrust's hold (sound on), then a whole six ticks.
        Assert.True(client.Session.Space!.Character.SoundEnabled);
        AssertNextStepAfter(client, TimeSpan.FromMilliseconds(89.7) + HeartbeatTick * 6);
    }

    [Fact]
    public void TheDosPackKeepsThrustForItsPoll()
    {
        var client = Aligned(Flying(dos: true));
        var drift = client.Session.Space!.Drift;
        client.Input('\0', OverworldAction.North);
        Assert.Equal(drift, client.Session.Space!.Drift);
    }

    [Fact]
    public void TheJumpHoldsTheFlightThenStepsAtOnceWithItsSampleAfterTheLowering()
    {
        var cues = new List<Ultima1SoundCue>();
        var client = Flying(cue: cues.Add);
        foreach (var key in new[] { 'v', '8' })
        {
            client.Input(key);
            client.Advance(0, TimeSpan.FromSeconds(1));
        }
        var flight = client.Session.Space!;
        // Aligning turns the test character's sound on.
        Aligned(client);
        Assert.True(flight.Character.SoundEnabled);
        var alien = flight.InspectSector(flight.SectorPosition.X, flight.SectorPosition.Y).Enemies > 0;
        var (lightSpeed, complete) = Ultima1SurfaceClient.VitesseJumpTimes(8, alien);

        var sector = flight.SectorPosition;
        client.Input('h');
        client.Advance(0, HeartbeatTick * 4);
        Assert.NotEqual(sector, flight.SectorPosition);
        cues.Clear();
        client.Input('i');

        // The key that started the jump was taken at the step that ended the four ticks above.
        client.Advance(0, lightSpeed - Millisecond);
        Assert.DoesNotContain(Ultima1SoundCue.HyperJump, cues);
        client.Advance(0, Millisecond * 2);
        Assert.Contains(Ultima1SoundCue.HyperJump, cues);
        client.Advance(0, complete - lightSpeed - Millisecond * 3);
        Assert.Equal(Ultima1SpaceStage.Flight, flight.Stage);
        client.Advance(0, Millisecond * 2);
        Assert.Equal(Ultima1SpaceStage.SectorScan, flight.Stage);
    }

    [Theory]
    // KEGS, s160, sound on, music off.
    [InlineData(Ultima1SpaceCommand.Up, Ultima1SpaceView.Top, true, 89.7)]
    [InlineData(Ultima1SpaceCommand.Left, Ultima1SpaceView.Top, true, 28)]
    [InlineData(Ultima1SpaceCommand.Fire, Ultima1SpaceView.Top, true, 125.6)]
    [InlineData(Ultima1SpaceCommand.Fire, Ultima1SpaceView.Top, false, 37.6)]
    [InlineData(Ultima1SpaceCommand.Speed3, Ultima1SpaceView.Top, true, 104)]
    [InlineData(Ultima1SpaceCommand.ChangeView, Ultima1SpaceView.Top, true, 102.2)]
    [InlineData(Ultima1SpaceCommand.Fire, Ultima1SpaceView.Front, true, 65.7)]
    [InlineData(Ultima1SpaceCommand.ChangeView, Ultima1SpaceView.Front, true, 127.1)]
    [InlineData(Ultima1SpaceCommand.Speed3, Ultima1SpaceView.Front, true, 0)]
    [InlineData(Ultima1SpaceCommand.HyperJump, Ultima1SpaceView.Top, true, 178)]
    [InlineData(Ultima1SpaceCommand.HyperJump, Ultima1SpaceView.Top, false, 76)]
    public void CommandsHoldTheLoopAsInKegs(Ultima1SpaceCommand command, Ultima1SpaceView view, bool sound, double ms) =>
        Assert.Equal(TimeSpan.FromMilliseconds(ms),
            Ultima1SurfaceClient.VitesseCommandHold(command, view, sound));

    [Fact]
    public void FrontViewRefusedWhileEnemiesRemainHoldsForItsLine() =>
        // KEGS, s160: the enemies-remain refusal, 52.5 ms, no sample.
        Assert.Equal(TimeSpan.FromMilliseconds(52.5),
            Ultima1SurfaceClient.VitesseCommandHold(Ultima1SpaceCommand.ChangeView, Ultima1SpaceView.Front, false,
                changed: false));

    [Theory]
    // KEGS, s160: the docked View refusal, 176.9 ms, 74.9 with the sound off.
    [InlineData(true, 176.9)]
    [InlineData(false, 74.9)]
    public void ViewInTheDockHoldsForItsRefusal(bool sound, double ms) =>
        Assert.Equal(TimeSpan.FromMilliseconds(ms),
            Ultima1SurfaceClient.VitesseCommandHold(Ultima1SpaceCommand.ChangeView, Ultima1SpaceView.Top, sound,
                changed: false));

    [Theory]
    // KEGS, s160: a hit and its kill 638.5 ms, 455 with the sound off.
    [InlineData(true, 638.5)]
    [InlineData(false, 455)]
    public void AHitHoldsForTheExplosionAndTheKill(bool sound, double ms) =>
        Assert.Equal(TimeSpan.FromMilliseconds(ms),
            Ultima1SurfaceClient.VitesseCommandHold(Ultima1SpaceCommand.Fire, Ultima1SpaceView.Front, sound, hit: true));

    [Theory]
    // KEGS, s160, music on: the mean of the tries.
    [InlineData(Ultima1SpaceCommand.Up, Ultima1SpaceView.Top, 91.5)]
    [InlineData(Ultima1SpaceCommand.Fire, Ultima1SpaceView.Top, 136.8)]
    [InlineData(Ultima1SpaceCommand.ChangeView, Ultima1SpaceView.Front, 153.9)]
    public void MusicLengthensTheHolds(Ultima1SpaceCommand command, Ultima1SpaceView view, double ms) =>
        Assert.Equal(TimeSpan.FromMilliseconds(ms),
            Ultima1SurfaceClient.VitesseCommandHold(command, view, true, music: true));

    [Theory]
    [InlineData('z', Ultima1SpaceStage.Status, 269)]
    [InlineData('i', Ultima1SpaceStage.SectorScan, 218)]
    public void ZtatsAndTheScanPageAppearOnceDrawn(char key, Ultima1SpaceStage stage, double ms)
    {
        var client = Aligned(Flying());
        var flight = client.Session.Space!;
        client.Input(key);
        client.Advance(0, HeartbeatTick * 6);
        Assert.Equal(stage, flight.Stage);
        Assert.True(client.VitessePageDrawing);
        // A key typed while the page is drawn is kept for it: Space leaves the page once it is up.
        client.Input(' ');
        client.Advance(0, TimeSpan.FromMilliseconds(ms) - Millisecond * 2);
        Assert.True(client.VitessePageDrawing);
        Assert.Equal(stage, flight.Stage);
        client.Advance(0, Millisecond * 2);
        Assert.False(client.VitessePageDrawing);
        Assert.Equal(Ultima1SpaceStage.Flight, flight.Stage);
    }

    [Fact]
    public void ViewWithNoDriftHoldsForThePushFirst() =>
        Assert.Equal(TimeSpan.FromMilliseconds(208),
            Ultima1SurfaceClient.VitesseCommandHold(Ultima1SpaceCommand.ChangeView, Ultima1SpaceView.Top, true,
                still: true));

    [Fact]
    public void ATopViewRefusalOutlastsTheStepAndLosesKeysTypedDuringIt()
    {
        var client = Aligned(Flying());
        var flight = client.Session.Space!;
        var sound = flight.Character.SoundEnabled;
        client.Input('f');
        client.Advance(0, HeartbeatTick * 6);
        // The refusal was taken; a Noise key typed during its hold is lost.
        client.Input('n');
        client.Advance(0, TimeSpan.FromSeconds(1));
        Assert.Equal(sound, flight.Character.SoundEnabled);
    }

    [Fact]
    public void LeavingTheFrontViewHoldsForTheRedraw()
    {
        var client = Flying();
        client.Input('v');
        client.Advance(0, TimeSpan.FromSeconds(1));
        Assert.Equal(Ultima1SpaceView.Front, client.Session.Space!.View);
        Aligned(client);
        client.Input('v');
        client.Advance(0, HeartbeatTick * 4);
        Assert.Equal(Ultima1SpaceView.Top, client.Session.Space!.View);
        AssertNextStepAfter(client, TimeSpan.FromMilliseconds(127.1));
    }

    [Fact]
    public void AFrontViewHitHoldsForTheExplosionAndTheKill()
    {
        // The test needs an active target after the jump, with enough shields to survive the approach.
        var client = Flying(Ultima1FlightMessageTests.Session(shields: 1000, clock: new CombatClock()));
        var flight = client.Session.Space!;
        client.Input('v');
        client.Advance(0, TimeSpan.FromSeconds(1));
        for (var jump = 0; jump < 8 && flight.Target is null; jump++)
        {
            client.Input('h');
            client.Advance(0, TimeSpan.FromSeconds(10));
        }
        Assert.NotNull(flight.Target);
        // Aligning turns the test character's sound on; the test rules' aim covers the whole view.
        Aligned(client);
        var sector = flight.SectorPosition;
        var before = flight.InspectSector(sector.X, sector.Y).Enemies;
        client.Input('f');
        client.Advance(0, HeartbeatTick * 4);
        Assert.Equal(before - 1, flight.InspectSector(sector.X, sector.Y).Enemies);
        // KEGS, s160: a hit and its kill hold the loop 638.5 ms.
        AssertNextStepAfter(client, TimeSpan.FromMilliseconds(638.5));
    }

    // Board, skip the countdown and run one step; the shuttle starts in top view.
    private static Ultima1SurfaceClient Flying(bool dos = false, Action<Ultima1SoundCue>? cue = null) =>
        Flying(Ultima1FlightMessageTests.Session(shields: 50), dos, cue);

    private static Ultima1SurfaceClient Flying(Ultima1Session session, bool dos = false,
        Action<Ultima1SoundCue>? cue = null)
    {
        var client = new Ultima1SurfaceClient(session, cue ?? (_ => { }))
        {
            DosPresentation = dos
        };
        client.Input('b');
        client.Input(' ');
        client.Advance(0, TimeSpan.FromMilliseconds(110));
        Assert.Equal(Ultima1SpaceStage.Flight, client.Session.Space!.Stage);
        return client;
    }

    // Runs to the step that takes a Noise key, so the next step is a whole period away (less under a millisecond).
    private static Ultima1SurfaceClient Aligned(Ultima1SurfaceClient client)
    {
        var flight = client.Session.Space!;
        var sound = flight.Character.SoundEnabled;
        client.Input('n');
        for (var i = 0; i < 200 && flight.Character.SoundEnabled == sound; i++)
            client.Advance(0, Millisecond);
        Assert.NotEqual(sound, flight.Character.SoundEnabled);
        return client;
    }

    // A Noise key typed now is taken by the step one period away, not before.
    private static void AssertNextStepAfter(Ultima1SurfaceClient client, TimeSpan period)
    {
        var flight = client.Session.Space!;
        var sound = flight.Character.SoundEnabled;
        client.Input('n');
        client.Advance(0, period - Millisecond * 2);
        Assert.Equal(sound, flight.Character.SoundEnabled);
        client.Advance(0, Millisecond * 3);
        Assert.NotEqual(sound, flight.Character.SoundEnabled);
    }

    private sealed class CombatClock : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 12, 0, 20, 0, TimeSpan.Zero);
    }
}
