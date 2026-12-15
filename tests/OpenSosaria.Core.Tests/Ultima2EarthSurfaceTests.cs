using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

public sealed class Ultima2EarthSurfaceTests
{
    [Theory]
    [InlineData(Ultima2SurfaceCommand.East, 63, 20, 0, 20)]
    [InlineData(Ultima2SurfaceCommand.West, 0, 20, 63, 20)]
    [InlineData(Ultima2SurfaceCommand.North, 20, 0, 20, 63)]
    [InlineData(Ultima2SurfaceCommand.South, 20, 63, 20, 0)]
    public void MovementProbesTheOppositeEdge(Ultima2SurfaceCommand command, int x, int y, int nextX, int nextY)
    {
        var terrain = NewMap();
        terrain.SetCell(nextX, nextY, 0x10);
        var blocked = Start(terrain, x: x, y: y);
        Assert.Equal(Ultima2SurfaceResult.Blocked, blocked.Step(command));
        Assert.Equal((x, y), (blocked.X, blocked.Y));
        Assert.Equal(39_981, blocked.Food);

        terrain.SetCell(nextX, nextY, 0x04);
        var moved = Start(terrain, x: x, y: y);
        Assert.Equal(Ultima2SurfaceResult.Moved, moved.Step(command));
        Assert.Equal((nextX, nextY), (moved.X, moved.Y));
        Assert.Equal(395, moved.HitPoints);
        Assert.Equal(39_981, moved.Food);
    }

    [Theory]
    [InlineData(false, false, false, 20, false, 0xC0)]
    [InlineData(true, true, true, 10, true, 8)]
    public void EachManualChoiceChangesItsOwnBranch(bool chargeBoth, bool zeroKills, bool protectDoor,
        int remainingAfterLetter, bool diesAtZero, int doorTile)
    {
        var choices = new Ultima2SurfaceChoices(chargeBoth, zeroKills, protectDoor);
        var letter = Start(NewMap(), food: 20, choices: choices);
        Assert.Equal(Ultima2SurfaceResult.Passed, letter.Step(Ultima2SurfaceCommand.PassLetter));
        Assert.Equal(remainingAfterLetter, letter.Food);

        var space = Start(NewMap(), food: 10, choices: choices, ticks: 1);
        space.Step(Ultima2SurfaceCommand.Pass);
        Assert.Equal(diesAtZero, space.IsDead);
        Assert.Equal(0, space.Food);
        Assert.Equal(diesAtZero ? 1 : 8, space.DoorClock);

        var door = Start(NewMap(), ticks: 1, x: 21, y: 20, choices: choices);
        door.Step(Ultima2SurfaceCommand.Pass);
        Assert.Equal(doorTile, door.Map.Cell(21, 20));
        Assert.Equal(1, door.DoorIndex);
    }

    [Fact]
    public void TimeDoorRestoresItsOriginAndUpdatesTheDestination()
    {
        var origin = NewMap();
        var destination = NewMap();
        origin.SetCell(21, 20, 0xC0);
        var live = Start(origin, doorIndex: 1, doorGround: 0x0C, otherMap: destination);
        Assert.Equal(Ultima2SurfaceResult.Travelled, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal((1, 21, 20), (live.World, live.X, live.Y));
        Assert.Equal(0x0C, origin.Cell(21, 20));
        Assert.Equal(39_981, live.Food);
        Assert.Equal(255, live.DoorClock);
        Assert.Same(destination, live.Map);
    }

    [Fact]
    public void PassUpdatesActorPositionsAndSpawnsInTheHighestVacantSlot()
    {
        var terrain = NewMap();
        terrain.Actors[31] = new(24, 23, 11, 0x30, 8, 0, 0, 0);
        terrain.SetCell(24, 23, 0x30);
        var rolls = new Queue<byte>([30, 31]);
        var live = Start(terrain, random: rolls.Dequeue);
        Assert.Equal(Ultima2SurfaceResult.Passed, live.Step(Ultima2SurfaceCommand.Pass));
        Assert.Equal((25, 24, 12), ((int)terrain.Actors[31].X, terrain.Actors[31].Y, terrain.Actors[31].HitPoints));
        Assert.Equal(8, terrain.Cell(24, 23));
        Assert.Equal(0x30, terrain.Cell(25, 24));
        Assert.Equal((30, 31, 16), ((int)terrain.Actors[30].X, terrain.Actors[30].Y, terrain.Actors[30].HitPoints));
        Assert.Equal(0x30, terrain.Cell(30, 31));
        Assert.Equal(1, live.SpawnCounter);
    }

    [Fact]
    public void AnAttackUsesTheForestProbeFromBeforeMovement()
    {
        var terrain = NewMap();
        terrain.SetCell(20, 20, 0x0C);
        terrain.Actors[31] = new(22, 20, 36, 0x30, 8, 0, 0, 0);
        terrain.SetCell(22, 20, 0x30);
        var rolls = new Queue<byte>([255, 0, 255, 255]);
        var live = Start(terrain, random: rolls.Dequeue);
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(385, live.HitPoints);
    }

    private static Ultima2SurfaceMap NewMap() => new(Enumerable.Repeat((byte)8, 64 * 64).ToArray(),
        Enumerable.Repeat(new Ultima2SurfaceActor(0, 0, 0, 0, 0, 0, 0, 0), 32).ToArray());

    private static Ultima2Surface Start(Ultima2SurfaceMap map, int x = 20, int y = 20, int food = 40_000,
        byte ticks = 0, int doorIndex = 0, byte doorGround = 0, Ultima2SurfaceChoices choices = default,
        Func<byte>? random = null, Ultima2SurfaceMap? otherMap = null) =>
        new(2, x, y, 400, food, 0, new int[16], 0, doorIndex, ticks, doorGround, choices,
            era => era == 2 ? map : otherMap ?? throw new InvalidOperationException(),
            Enumerable.Repeat(new[] { (10, 10), (21, 20), (30, 30), (40, 40) }, 5).ToArray(), random ?? (() => 255));
}
