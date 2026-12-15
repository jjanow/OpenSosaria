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

    [Theory]
    [InlineData(Ultima2SurfaceCommand.North, 62)]
    [InlineData(Ultima2SurfaceCommand.South, 1)]
    [InlineData(Ultima2SurfaceCommand.East, 32)]
    [InlineData(Ultima2SurfaceCommand.West, 31)]
    public void WalkingOffAnySettlementEdgeReturnsToTheSurface(Ultima2SurfaceCommand direction, int steps)
    {
        var surface = NewMap();
        surface.SetCell(20, 20, 0x14);
        var settlement = NewMap();
        var live = Start(surface, food: steps * 19 + 1, ticks: 5, settlement: settlement);

        Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
        for (var step = 0; step < steps; step++)
            Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(direction));
        Assert.Equal(5, live.DoorClock);

        Assert.Equal(Ultima2SurfaceResult.Left, live.Step(direction));
        Assert.Equal((20, 20), (live.X, live.Y));
        Assert.Same(surface, live.Map);
        Assert.Equal(1, live.Food);
        Assert.Equal(4, live.DoorClock);
    }

    [Theory]
    [InlineData(0x08, Ultima2SurfaceResult.Blocked)]
    [InlineData(0x2B, Ultima2SurfaceResult.ReadSign)]
    public void EnterWithoutASettlementStillRunsTheSurfaceTurn(byte tile, Ultima2SurfaceResult result)
    {
        var surface = NewMap();
        surface.SetCell(20, 20, tile);
        var live = Start(surface, ticks: 5);

        Assert.Equal(result, live.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal((20, 20), (live.X, live.Y));
        Assert.Equal(40_000, live.Food);
        Assert.Equal(4, live.DoorClock);
    }

    [Fact]
    public void EnterRunsTheSettlementActorTurnAndReloadsActorsOnReentry()
    {
        var surface = NewMap();
        surface.SetCell(20, 20, 0x20);
        var settlement = NewMap();
        var wanderer = new Ultima2SurfaceActor(20, 40, 10, 96, 8, 3, 1, 1);
        var approaching = new Ultima2SurfaceActor(30, 62, 10, 104, 8, 2, 0, 0);
        settlement.Actors[0] = wanderer;
        settlement.Actors[1] = approaching;
        settlement.SetCell(20, 40, wanderer.Tile);
        settlement.SetCell(30, 62, approaching.Tile);
        var live = Start(surface, settlement: settlement);

        for (var visit = 0; visit < 2; visit++)
        {
            Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
            Assert.Equal(wanderer with { X = 21, Y = 41 }, live.Map.Actors[0]);
            Assert.Equal(approaching with { HitPoints = 11 }, live.Map.Actors[1]);
            Assert.Equal(8, live.Map.Cell(20, 40));
            Assert.Equal(96, live.Map.Cell(21, 41));
            Assert.Equal(400, live.HitPoints);
            Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.South));
            Assert.Equal(Ultima2SurfaceResult.Left, live.Step(Ultima2SurfaceCommand.South));
        }
    }

    [Fact]
    public void TransactOnlyRunsTheSettlementTurnAfterADirection()
    {
        var surface = NewMap();
        surface.SetCell(20, 20, 0x20);
        var settlement = NewMap();
        var wanderer = new Ultima2SurfaceActor(20, 40, 10, 96, 8, 3, 1, 1);
        settlement.Actors[0] = new(31, 61, 10, 96, 8, 129, 0, 0, "Reserved slot.");
        settlement.Actors[1] = wanderer;
        settlement.SetCell(20, 40, wanderer.Tile);
        var live = Start(surface, settlement: settlement);

        Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Transact));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Pass));
        Assert.Equal(wanderer with { X = 21, Y = 41 }, live.Map.Actors[1]);

        Assert.Equal(Ultima2SurfaceResult.NoResponse, live.Step(Ultima2SurfaceCommand.North));
        Assert.Null(live.LastDialogue);
        Assert.Equal(wanderer with { X = 22, Y = 42 }, live.Map.Actors[1]);
        Assert.Equal((31, 62), (live.X, live.Y));
        Assert.Equal(40_000, live.Food);
    }

    [Fact]
    public void MerchantPromptsHoldTheSettlementTurnUntilTheTransactionEnds()
    {
        var surface = NewMap();
        surface.SetCell(20, 20, 0x18);
        var settlement = NewMap();
        settlement.SetCell(31, 61, 0x7C);
        settlement.SetCell(31, 60, 0x68);
        var wanderer = new Ultima2SurfaceActor(20, 40, 10, 96, 8, 3, 1, 1);
        settlement.Actors[1] = wanderer;
        settlement.SetCell(20, 40, wanderer.Tile);
        var trade = new Ultima2TradeState(5, 0, 0, 0);
        var live = Start(surface, settlement: settlement, trade: trade);

        Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Transact));
        Assert.Equal(Ultima2SurfaceResult.AwaitingMerchantInput, live.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(Ultima2SurfaceResult.AwaitingMerchantInput, live.PressMerchantKey('2'));
        Assert.Equal(Ultima2MerchantInput.Tip, live.MerchantPrompt!.Input);
        Assert.Equal(Ultima2SurfaceResult.AwaitingMerchantInput, live.PressMerchantKey('!'));
        Assert.Equal(wanderer with { X = 21, Y = 41 }, live.Map.Actors[1]);
        Assert.Equal(5, trade.Gold);

        Assert.Equal(Ultima2SurfaceResult.MerchantResolved, live.PressMerchantKey('5'));
        Assert.Equal(Ultima2MerchantOutcome.Purchased, live.LastMerchantOutcome);
        Assert.Equal(wanderer with { X = 22, Y = 42 }, live.Map.Actors[1]);
        Assert.Equal(0, trade.Gold);
        Assert.Equal(40_000, live.Food);
    }

    private static Ultima2SurfaceMap NewMap() => new(Enumerable.Repeat((byte)8, 64 * 64).ToArray(),
        Enumerable.Repeat(new Ultima2SurfaceActor(0, 0, 0, 0, 0, 0, 0, 0), 32).ToArray());

    private static Ultima2Surface Start(Ultima2SurfaceMap map, int x = 20, int y = 20, int food = 40_000,
        byte ticks = 0, int doorIndex = 0, byte doorGround = 0, Ultima2SurfaceChoices choices = default,
        Func<byte>? random = null, Ultima2SurfaceMap? otherMap = null, Ultima2SurfaceMap? settlement = null,
        Ultima2TradeState? trade = null) =>
        new(2, x, y, 400, food, 0, new int[16], 0, doorIndex, ticks, doorGround, choices,
            (era, area) => area == Ultima2EarthArea.Surface
                ? era == 2 ? map : otherMap ?? throw new InvalidOperationException()
                : new((byte[])settlement!.Cells.Clone(), (Ultima2SurfaceActor[])settlement.Actors.Clone()),
            Enumerable.Repeat(new[] { (10, 10), (21, 20), (30, 30), (40, 40) }, 5).ToArray(), random ?? (() => 255), trade);
}
