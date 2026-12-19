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

    [Fact]
    public void PurchasedHorseCarriesThePlayerOutOfTownAndCanBeBoardedAgain()
    {
        var surface = NewMap();
        surface.SetCell(20, 20, 0x18);
        var town = NewMap();
        town.SetCell(32, 61, 0x7C);
        town.SetCell(32, 60, 0x68);
        var trade = new Ultima2TradeState(9999, 0, 0, 0);
        var live = Start(surface, settlement: town, trade: trade);

        Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Transact));
        Assert.Equal(Ultima2SurfaceResult.AwaitingMerchantInput, live.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(Ultima2Merchant.Horse, live.MerchantPrompt!.Merchant);
        var price = live.MerchantPrompt!.Price!.Value;
        Assert.Equal(Ultima2SurfaceResult.MerchantResolved, live.PressMerchantKey('Y'));
        Assert.True(live.IsMounted);
        Assert.Equal(9999 - price, trade.Gold);
        Assert.Equal(39_981, live.Food);

        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.South));
        Assert.Equal(39_943, live.Food);
        Assert.Equal(Ultima2SurfaceResult.Left, live.Step(Ultima2SurfaceCommand.South));
        Assert.True(live.IsMounted);
        Assert.Equal((20, 20), (live.X, live.Y));
        Assert.Equal(39_943, live.Food);
        Assert.False(live.CanSave);
        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.Xit));
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(Ultima2SurfaceResult.Dismounted, live.Step(Ultima2SurfaceCommand.Xit));
        Assert.Equal(0x44, live.Map.Cell(21, 20));
        Assert.True(live.CanSave);
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(8, live.Map.Cell(21, 20));
        Assert.True(live.IsMounted);
        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(39_905, live.Food);
    }

    [Theory]
    [InlineData(false, Ultima2SurfaceResult.Blocked, 20)]
    [InlineData(true, Ultima2SurfaceResult.Moved, 21)]
    public void MountedSwampAttemptsChargeFoodAndDamageBeforeTheTerrainDecision(bool allow,
        Ultima2SurfaceResult expected, int x)
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x47);
        map.SetCell(21, 20, 0x04);
        var live = Start(map, choices: new(false, false, false, allow));

        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(expected, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal((x, 20), (live.X, live.Y));
        Assert.Equal(39_962, live.Food);
        Assert.Equal(395, live.HitPoints);
    }

    [Fact]
    public void MountedSwampRejectionAcrossTheSeamRetainsTheValidSquare()
    {
        var map = NewMap();
        map.SetCell(63, 20, 0x44);
        map.SetCell(0, 20, 0x04);
        var live = Start(map, x: 63);
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal((63, 20), (live.X, live.Y));
        Assert.Equal(395, live.HitPoints);
        Assert.Equal(39_962, live.Food);
        Assert.Equal(Ultima2SurfaceResult.Dismounted, live.Step(Ultima2SurfaceCommand.Xit));
    }

    [Fact]
    public void MountedTravelCrossesTimeDoorsAndKeepsTheHorse()
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x44);
        map.SetCell(21, 20, 0xC0);
        var otherMap = NewMap();
        var live = Start(map, doorIndex: 1, doorGround: 8, otherMap: otherMap);

        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(Ultima2SurfaceResult.Travelled, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(1, live.World);
        Assert.Equal((21, 20), (live.X, live.Y));
        Assert.True(live.IsMounted);
        Assert.Equal(39_962, live.Food);
        Assert.Equal(8, map.Cell(21, 20));
        Assert.Equal(Ultima2SurfaceResult.Dismounted, live.Step(Ultima2SurfaceCommand.Xit));
        Assert.Equal(0x44, otherMap.Cell(21, 20));
    }

    [Theory]
    [InlineData(37, false, Ultima2SurfaceResult.Died)]
    [InlineData(38, false, Ultima2SurfaceResult.Moved)]
    [InlineData(38, true, Ultima2SurfaceResult.Died)]
    public void MountedFoodBoundaryUsesTheChosenZeroRule(int food, bool zeroKills, Ultima2SurfaceResult expected)
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x44);
        var live = Start(map, food: food, choices: new(false, zeroKills, false));
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(expected, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(0, live.Food);
        Assert.Equal((21, 20), (live.X, live.Y));
    }

    [Fact]
    public void MountedCommandTerrainBranchesMatchTheDosReplays()
    {
        for (var raw = 0; raw <= byte.MaxValue; raw++)
        {
            var tile = (byte)raw;
            var display = (raw >> 1) & 0x7E;
            var map = NewMap();
            map.SetCell(20, 20, 0x44);
            map.SetCell(21, 20, tile);
            var live = Start(map, doorIndex: 1, doorGround: 8, otherMap: NewMap());
            Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
            var expected = display switch
            {
                46 => Ultima2SurfaceResult.Died,
                96 => Ultima2SurfaceResult.Travelled,
                0 or 2 or 8 => Ultima2SurfaceResult.Blocked,
                < 22 or >= 34 and <= 44 or 56 => Ultima2SurfaceResult.Moved,
                _ => Ultima2SurfaceResult.Blocked
            };
            Assert.Equal(expected, live.Step(Ultima2SurfaceCommand.East));
            Assert.Equal(expected == Ultima2SurfaceResult.Blocked ? 20 : 21, live.X);
            Assert.Equal(expected == Ultima2SurfaceResult.Died ? 0 : 39_962, live.Food);
            Assert.Equal(expected == Ultima2SurfaceResult.Died ? 0 : display == 2 ? 395 : 400, live.HitPoints);

            var dismountMap = NewMap();
            dismountMap.SetCell(20, 20, 0x44);
            var dismount = Start(dismountMap);
            Assert.Equal(Ultima2SurfaceResult.Boarded, dismount.Step(Ultima2SurfaceCommand.Board));
            dismountMap.SetCell(20, 20, tile);
            Assert.Equal(display == 4 ? Ultima2SurfaceResult.Dismounted : Ultima2SurfaceResult.Blocked,
                dismount.Step(Ultima2SurfaceCommand.Xit));
            Assert.Equal(display != 4, dismount.IsMounted);
            Assert.Equal(display == 4 ? 0x44 : tile, dismountMap.Cell(20, 20));
            Assert.Equal(40_000, dismount.Food);

            if (display is 36 or 38 or 40)
                continue; // Other vehicle types are beyond the horseback command replay.
            var boardMap = NewMap();
            boardMap.SetCell(20, 20, tile);
            var board = Start(boardMap);
            Assert.Equal(display == 34 ? Ultima2SurfaceResult.Boarded : Ultima2SurfaceResult.Blocked,
                board.Step(Ultima2SurfaceCommand.Board));
            Assert.Equal(display == 34, board.IsMounted);
            Assert.Equal(display == 34 ? 8 : tile, boardMap.Cell(20, 20));
            Assert.Equal(40_000, board.Food);
        }
    }

    [Fact]
    public void MountedOrdinaryStepsAlternateOutdoorActorsAndPassResetsThePhase()
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x44);
        var live = Start(map);
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        map.Actors[1] = new(10, 20, 20, 0x30, 8, 0, 0, 0);
        map.Actors[2] = new(10, 25, 20, 0x3C, 8, 0, 0, 0);
        map.SetCell(10, 20, 0x30);
        map.SetCell(10, 25, 0x3C);
        map.SetCell(22, 20, 0x10);

        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal((10, 20), (map.Actors[1].X, map.Actors[1].Y));
        Assert.Equal((11, 24), (map.Actors[2].X, map.Actors[2].Y));
        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal((10, 20), (map.Actors[1].X, map.Actors[1].Y));
        Assert.Equal((12, 23), (map.Actors[2].X, map.Actors[2].Y));
        Assert.Equal(Ultima2SurfaceResult.Passed, live.Step(Ultima2SurfaceCommand.Pass));
        Assert.Equal((11, 20), (map.Actors[1].X, map.Actors[1].Y));
        Assert.Equal((13, 22), (map.Actors[2].X, map.Actors[2].Y));
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.South));
        Assert.Equal((11, 20), (map.Actors[1].X, map.Actors[1].Y));
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.South));
        Assert.Equal((12, 21), (map.Actors[1].X, map.Actors[1].Y));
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
