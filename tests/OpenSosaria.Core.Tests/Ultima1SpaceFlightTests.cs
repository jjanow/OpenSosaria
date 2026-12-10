using System.Buffers.Binary;
using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

public sealed class Ultima1SpaceFlightTests
{
    [Fact]
    public void FlightUsesFuelAndMovesTheReticleBeforeTheNextCommand()
    {
        var flight = Flight();
        Assert.Equal(10, flight.Countdown);
        flight.AdvanceLiftOff(18);
        Assert.Equal(9, flight.Countdown);
        flight.Press(Ultima1SpaceCommand.Center);
        Assert.Equal(((3, 3), (260, 90), 1000), (flight.SectorPosition, flight.Ship.Position, flight.Ship.Fuel));
        flight.Press(Ultima1SpaceCommand.Up);
        flight.Poll();
        Assert.Equal(((259, 90), 995), (flight.Ship.Position, flight.Ship.Fuel));
        flight.Press(Ultima1SpaceCommand.Down);
        Assert.Equal(((258, 90), (0, 0), 990), (flight.Ship.Position, flight.Drift, flight.Ship.Fuel));

        flight.Press(Ultima1SpaceCommand.ChangeView);
        flight.Press(Ultima1SpaceCommand.Speed3);
        flight.Press(Ultima1SpaceCommand.Up);
        flight.Poll();
        Assert.Equal((Ultima1SpaceView.Front, (159, 75), 3, 980),
            (flight.View, flight.Reticle, flight.Speed, flight.Ship.Fuel));

        Assert.Equal(Ultima1SpaceEvent.SectorChanged, flight.Press(Ultima1SpaceCommand.HyperJump));
        Assert.Equal(((2, 3), (260, 90), 880), (flight.SectorPosition, flight.Ship.Position, flight.Ship.Fuel));
    }

    [Fact]
    public void FrontViewKillUsesLiveRecordAndAwardsSpaceAce()
    {
        var flight = Flight(kills: 19);
        flight.AdvanceLiftOff(180);
        flight.Press(Ultima1SpaceCommand.ChangeView);
        for (var jump = 0; jump < 6 && flight.Target is null; jump++)
        {
            flight.Press(Ultima1SpaceCommand.HyperJump);
            flight.Poll();
        }
        Assert.NotNull(flight.Target);
        flight.Press(Ultima1SpaceCommand.Speed8);
        Assert.Equal(Ultima1SpaceEvent.EnemyShipsRemain, flight.Press(Ultima1SpaceCommand.ChangeView));
        Assert.Equal((Ultima1SpaceView.Front, Ultima1SpaceStage.Flight), (flight.View, flight.Stage));
        var sector = flight.SectorPosition;
        var before = flight.InspectSector(sector.X, sector.Y).Enemies;

        Assert.Equal(Ultima1SpaceEvent.SpaceAce, flight.Press(Ultima1SpaceCommand.Fire));
        Assert.True(flight.IsSpaceAce);
        Assert.Equal((ushort)100, flight.Character.Experience);
        Assert.Equal(before - 1, flight.InspectSector(sector.X, sector.Y).Enemies);
        Assert.Equal((ushort)20, flight.Character.EnemyVesselsDestroyed);
    }

    [Fact]
    public void FrontViewFramesAndTheLightSpeedJumpReportTheirFrameClicks()
    {
        var flight = Flight();
        flight.AdvanceLiftOff(180);
        flight.Poll();
        Assert.Empty(flight.LastSounds);

        flight.Press(Ultima1SpaceCommand.ChangeView);
        flight.Press(Ultima1SpaceCommand.Speed3);
        flight.Poll();
        Assert.Equal([Ultima1SpaceSound.Frame], flight.LastSounds);

        // One flight frame, then six speed-up phases of 11 frames, 201 and 200 frames, and five slow-down phases.
        Assert.Equal(Ultima1SpaceEvent.SectorChanged, flight.Press(Ultima1SpaceCommand.HyperJump));
        Assert.Equal(1 + 6 * 11 + 201 + 200 + 5 * 11, flight.LastSounds.Count(sound => sound == Ultima1SpaceSound.Frame));
    }

    [Fact]
    public void TheJumpsPictureMatchesTheOriginalFrameForFrame()
    {
        // DOSBox-X (s160): SPACE's clock helper patched to return 01BAh, as at 00:20:00.01, so the warp's seed is
        // BBBBh; the jump from the front view at speed 1 with the reticle centred, SPACE stopped after the streaks
        // (2147), the warp (216c) and the slow-down (21ae). Each set is the view's lit pixels, sorted, as a digest.
        var flight = Flight(clock: new FixedClock(new TimeSpan(0, 0, 20, 0, 10)));
        flight.AdvanceLiftOff(180);
        flight.Press(Ultima1SpaceCommand.ChangeView);
        Assert.Equal(1, flight.Speed);
        flight.Press(Ultima1SpaceCommand.HyperJump);
        var film = flight.LastJump!;
        Assert.Equal(900, flight.Ship.Fuel);
        Assert.Equal(1000, film.Fuel);
        Assert.Equal(8 * 11, film.Frames.Count(frame => frame.Stage == Ultima1JumpStage.SpeedUp));

        var lit = new HashSet<(int X, int Y)>([.. film.StartStars, .. film.ReticleCross()]);
        var checkpoints = new List<(int Count, string Digest)>();
        Ultima1JumpStage? previous = null;
        foreach (var frame in film.Frames)
        {
            if (previous is { } stage && stage != frame.Stage && stage >= Ultima1JumpStage.Streaks)
                checkpoints.Add(Digest(lit));
            if (frame.Stage is Ultima1JumpStage.Streaks or Ultima1JumpStage.Warp)
                lit.ExceptWith(film.ReticleCross());
            foreach (var pixel in frame.Pixels)
            {
                if (pixel.Lit)
                    lit.Add((pixel.X, pixel.Y));
                else
                    lit.Remove((pixel.X, pixel.Y));
            }
            previous = frame.Stage;
        }
        checkpoints.Add(Digest(lit));

        Assert.Equal(201, film.Frames.Count(frame => frame.Stage == Ultima1JumpStage.Streaks));
        Assert.Equal(200, film.Frames.Count(frame => frame.Stage == Ultima1JumpStage.Warp));
        Assert.Equal(77, film.Frames.Count(frame => frame.Stage == Ultima1JumpStage.SlowDown));
        Assert.Equal([(4574, "36bbe96cdd567040"), (42, "b90fbd8d4b77b4e5"), (35, "ba240af9c2fd6e5e")], checkpoints);

        static (int, string) Digest(IEnumerable<(int X, int Y)> pixels)
        {
            var text = string.Concat(pixels.OrderBy(p => p.X).ThenBy(p => p.Y).Select(p => $"{p.X},{p.Y};"));
            var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(text));
            return (pixels.Count(), Convert.ToHexStringLower(hash)[..16]);
        }
    }

    [Fact]
    public void AlienShotsSoundBeforeTheirHitRollAndOnlyHitsDrainShields()
    {
        var flight = Flight();
        flight.AdvanceLiftOff(180);
        flight.Press(Ultima1SpaceCommand.ChangeView);
        for (var jump = 0; jump < 6 && flight.Target is null; jump++)
        {
            flight.Press(Ultima1SpaceCommand.HyperJump);
            flight.Poll();
        }
        Assert.NotNull(flight.Target);

        var (shots, hits) = (0, 0);
        for (var poll = 0; poll < 20_000 && flight.Stage == Ultima1SpaceStage.Flight && (shots == hits || hits == 0); poll++)
        {
            var shields = flight.Ship.Shields;
            flight.Poll();
            var sounds = flight.LastSounds;
            Assert.Equal(Ultima1SpaceSound.Frame, sounds[0]);
            var fired = sounds.Contains(Ultima1SpaceSound.AlienFired);
            var hit = sounds.Contains(Ultima1SpaceSound.ShieldHit);
            Assert.True(!hit || fired);
            Assert.Equal(hit, flight.Ship.Shields < shields || flight.Stage != Ultima1SpaceStage.Flight);
            shots += fired ? 1 : 0;
            hits += hit ? 1 : 0;
        }
        Assert.True(hits > 0 && shots > hits, $"{shots} shots, {hits} hits");
    }

    [Fact]
    public void FrontToTopAtSpeedSixRescalesDrift()
    {
        var flight = Flight();
        flight.AdvanceLiftOff(180);
        flight.Press(Ultima1SpaceCommand.ChangeView);
        flight.Press(Ultima1SpaceCommand.Speed6);

        Assert.Equal(Ultima1SpaceEvent.None, flight.Press(Ultima1SpaceCommand.ChangeView));
        Assert.Equal((Ultima1SpaceView.Top, Ultima1SpaceStage.Flight, (-6, 0)),
            (flight.View, flight.Stage, flight.Drift));
    }

    [Theory]
    [InlineData(Ultima1SpaceCommand.Speed7)]
    [InlineData(Ultima1SpaceCommand.Speed8)]
    public void HighSpeedFrontToTopInAnEmptySectorReturnsADefeatedCharacter(Ultima1SpaceCommand speed)
    {
        var returned = new List<Ultima1DosSave>();
        var flight = Flight(returned: returned.Add, kills: 19);
        flight.AdvanceLiftOff(180);
        flight.Press(Ultima1SpaceCommand.ChangeView);
        flight.Press(speed);

        Assert.Equal(Ultima1SpaceEvent.FatalViewCollision, flight.Press(Ultima1SpaceCommand.ChangeView));
        Assert.Equal(Ultima1SpaceStage.Returned, flight.Stage);
        Assert.Equal((0, 0), (flight.Ship.Fuel, flight.Ship.Shields));
        var record = Assert.Single(returned);
        Assert.Equal((0, 0, 0, 0, 6, 19), ((int)record.HitPoints, (int)record.Food,
            (int)record.ShuttleFuel, (int)record.ShuttleShields, (int)record.TransportIndex,
            (int)record.EnemyVesselsDestroyed));
    }

    [Fact]
    public void ZeroFuelLeavesTheShipDrifting()
    {
        var flight = Flight(fuel: 1);
        flight.AdvanceLiftOff(180);
        flight.Press(Ultima1SpaceCommand.Up);
        Assert.Equal(0, flight.Ship.Fuel);

        Assert.Equal(Ultima1SpaceEvent.Drifting, flight.Press(Ultima1SpaceCommand.Down));
        Assert.Equal(((259, 90), (-1, 0)), (flight.Ship.Position, flight.Drift));
        Assert.Equal(Ultima1SpaceEvent.NotEnoughFuel, flight.Press(Ultima1SpaceCommand.ChangeView));
        Assert.Equal(Ultima1SpaceView.Top, flight.View);
    }

    [Fact]
    public void ViewChangeAtBerthDoesNotReportARefillOrChangeSupplies()
    {
        var flight = Flight(coin: 500, armour: 4);
        flight.AdvanceLiftOff(180);
        flight.Press(Ultima1SpaceCommand.Left);
        flight.Press(Ultima1SpaceCommand.Up);
        for (var step = 0; step < 9; step++)
            flight.Poll();
        flight.Press(Ultima1SpaceCommand.Down);
        flight.Press(Ultima1SpaceCommand.Right);
        flight.Press(Ultima1SpaceCommand.Up);
        for (var step = 0; step < 60; step++)
            flight.Poll();

        Assert.Equal(Ultima1SpaceEvent.Docked, flight.LastEvent);
        Assert.Equal(Ultima1SpaceStage.ShipChoice, flight.Stage);
        flight.Press(Ultima1SpaceCommand.Right);
        Assert.Equal(Ultima1SpaceEvent.Collision, flight.Press(Ultima1SpaceCommand.Up));

        Assert.Equal(Ultima1SpaceEvent.ViewBlockedAtBerth, flight.Press(Ultima1SpaceCommand.ChangeView));
        Assert.Equal((Ultima1SpaceView.Top, 1000, 745), (flight.View, flight.Ship.Fuel, flight.Ship.Shields));
    }

    [Fact]
    public void ExhaustedShieldsReturnTheCharacterForSurfaceResurrection()
    {
        Ultima1DosSave? returned = null;
        var flight = Flight(shields: 0, returned: record => returned = record);

        Assert.Equal(Ultima1SpaceEvent.ShieldsDepleted, flight.Press(Ultima1SpaceCommand.Center));
        Assert.Equal(Ultima1SpaceStage.Returned, flight.Stage);
        Assert.Equal((0, 0), (flight.Ship.Fuel, flight.Ship.Shields));
        Assert.NotNull(returned);
        Assert.Equal(((ushort)0, (ushort)0, (ushort)0, (ushort)0, (ushort)6),
            (returned.HitPoints, returned.Food, returned.ShuttleFuel, returned.ShuttleShields, returned.TransportIndex));
    }

    [Fact]
    public void FlightInventoryPausesDriftAndAdvancesOnlyOnAcknowledgment()
    {
        var flight = Flight(coin: 500, stocked: true);
        flight.AdvanceLiftOff(180);
        flight.Press(Ultima1SpaceCommand.Up);
        flight.Press(Ultima1SpaceCommand.Status);

        var ship = flight.Ship;
        var first = Assert.IsType<Ultima1ZtatsPage>(flight.ZtatsPage);
        Assert.Equal("ZtatsHeading", first.Heading);
        Assert.Contains(first.Entries, entry => entry == new Ultima1ZtatsEntry("ZtatsGold", 5));
        Assert.NotNull(first.MoreLabel);
        flight.Poll();
        flight.Press(Ultima1SpaceCommand.Fire);
        Assert.Same(first, flight.ZtatsPage);
        Assert.Equal(ship, flight.Ship);

        flight.Press(Ultima1SpaceCommand.Center);
        Assert.Null(Assert.IsType<Ultima1ZtatsPage>(flight.ZtatsPage).MoreLabel);
        Assert.Equal(Ultima1SpaceStage.Status, flight.Stage);
        flight.Press(Ultima1SpaceCommand.Center);
        Assert.Null(flight.ZtatsPage);
        Assert.Equal(Ultima1SpaceStage.Flight, flight.Stage);
        Assert.Equal(ship, flight.Ship);
        flight.Poll();
        Assert.NotEqual(ship.Position, flight.Ship.Position);
    }

    private static Ultima1SpaceFlight Flight(ushort fuel = 1000, ushort shields = 1000, ushort kills = 0,
        Action<Ultima1DosSave>? returned = null, ushort coin = 0, ushort armour = 0, bool stocked = false,
        TimeProvider? clock = null)
    {
        var bytes = new byte[Ultima1DosSave.RecordLength];
        bytes[0] = (byte)'A';
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x16), 100);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x24), coin);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x28), 10);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x2e), armour);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x30), 6);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0xa6), kills);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0xb0), fuel);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0xb2), shields);
        if (stocked)
        {
            for (var offset = 0x56; offset < 0x96; offset += 2)
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), 1);
        }
        using var stream = new MemoryStream(bytes);
        var placeholder = new Ultima1SpaceShape(1, 1, [0]);
        var berths = new (int, int)[,]
        {
            { (-15, 0), (-15, 0), (-15, 0) },
            { (0, 0), (0, 0), (0, 0) },
            { (0, -15), (0, -15), (0, -15) },
            { (0, 15), (0, 15), (0, 15) }
        };
        var rules = new Ultima1SpaceRules(berths,
            Enumerable.Repeat(new Ultima1SpaceAimBounds(-320, 320, -200, 200), 7).ToArray(),
            placeholder, placeholder, placeholder, new byte[12 * 4 * 32 * 19]);
        var text = new Ultima1TextCatalogue(id => id.ToString(), (list, index) => $"{list} {index}", (_, _) => []);
        return new(Ultima1DosSave.Read(stream), rules, new Ultima1InventoryRules(text), clock ?? new FixedClock(),
            returned ?? (_ => throw new InvalidOperationException("Unexpected return to the surface.")));
    }

    private sealed class FixedClock(TimeSpan time = default) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch + time;
    }
}
