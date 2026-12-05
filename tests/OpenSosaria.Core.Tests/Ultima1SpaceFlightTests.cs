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
        Assert.Equal(Ultima1SpaceEvent.EnemyShipsRemain, flight.Press(Ultima1SpaceCommand.ChangeView));
        var sector = flight.SectorPosition;
        var before = flight.InspectSector(sector.X, sector.Y).Enemies;

        Assert.Equal(Ultima1SpaceEvent.SpaceAce, flight.Press(Ultima1SpaceCommand.Fire));
        Assert.True(flight.IsSpaceAce);
        Assert.Equal((ushort)100, flight.Character.Experience);
        Assert.Equal(before - 1, flight.InspectSector(sector.X, sector.Y).Enemies);
        Assert.Equal((ushort)20, flight.Character.EnemyVesselsDestroyed);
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

    private static Ultima1SpaceFlight Flight(ushort fuel = 1000, ushort shields = 1000, ushort kills = 0,
        Action<Ultima1DosSave>? returned = null)
    {
        var bytes = new byte[Ultima1DosSave.RecordLength];
        bytes[0] = (byte)'A';
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x16), 100);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x28), 10);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x30), 6);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0xa6), kills);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0xb0), fuel);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0xb2), shields);
        using var stream = new MemoryStream(bytes);
        var placeholder = new Ultima1SpaceShape(1, 1, [0]);
        var rules = new Ultima1SpaceRules(new (int, int)[4, 3],
            Enumerable.Repeat(new Ultima1SpaceAimBounds(-320, 320, -200, 200), 7).ToArray(),
            placeholder, placeholder, placeholder, new byte[12 * 4 * 32 * 19]);
        return new(Ultima1DosSave.Read(stream), rules, new FixedClock(),
            returned ?? (_ => throw new InvalidOperationException("Unexpected return to the surface.")));
    }

    private sealed class FixedClock : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch;
    }
}
