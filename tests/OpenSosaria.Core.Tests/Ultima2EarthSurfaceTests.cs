using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

public sealed class Ultima2EarthSurfaceTests
{
    [Fact]
    public void SurfaceViewCarriesTerrainUnderActorsAndAcrossWorldEdges()
    {
        var map = NewMap();
        map.SetCell(1, 20, 0x48);
        map.Actors[1] = new(1, 20, 10, 0x48, 0, 0, 0, 0);
        map.SetCell(54, 20, 0x10);
        var view = Assert.IsType<Ultima2SurfaceView>(Start(map, x: 0, y: 20).SurfaceView());
        Assert.Equal(0x24, view[5 * Ultima2EndingFrame.ViewWidth + 10]);
        Assert.Equal(0, view.GroundAt(10, 5));
        Assert.Equal(4, view.GroundAt(9, 5));
        Assert.Equal(8, view.GroundAt(-1, 5));
    }

    [Fact]
    public void SharedCommandsWaitForInputBeforeAdvancingTheWorld()
    {
        var items = new int[16];
        items[5] = 1;
        var live = Start(NewMap(), items: items, ticks: 8);
        Assert.Equal(Ultima2SurfaceResult.Jumped, live.Step(Ultima2SurfaceCommand.Jump));
        Assert.Equal(7, live.DoorClock);
        Assert.Equal((20, 20), (live.X, live.Y));

        Assert.Equal(Ultima2SurfaceResult.AwaitingSharedInput, live.Step(Ultima2SurfaceCommand.Ztatus));
        Assert.Equal(Ultima2SharedPrompt.Status, live.SharedPrompt);
        Assert.Equal(Ultima2SurfaceResult.AwaitingSharedInput, live.Step(Ultima2SurfaceCommand.North));
        Assert.False(live.CanSave);
        Assert.Equal(7, live.DoorClock);
        live.PressSharedKey(' ');
        Assert.Equal(6, live.DoorClock);

        Assert.Equal(Ultima2SurfaceResult.AwaitingSharedInput, live.Step(Ultima2SurfaceCommand.View));
        Assert.Equal(Ultima2SharedPrompt.View, live.SharedPrompt);
        Assert.Equal(0, live.Items[5]);
        Assert.Equal(6, live.DoorClock);
        live.PressSharedKey('A');
        Assert.Equal(5, live.DoorClock);
        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.View));
        Assert.Equal(4, live.DoorClock);

        Assert.Equal(Ultima2SurfaceResult.AwaitingSharedInput, live.Step(Ultima2SurfaceCommand.Yell));
        live.PressSharedKey('A');
        live.PressSharedKey('B');
        Assert.Equal(4, live.DoorClock);
        live.PressSharedKey('\r');
        Assert.Equal(3, live.DoorClock);

        Assert.Equal(Ultima2SurfaceResult.AwaitingSave, live.Step(Ultima2SurfaceCommand.Quit));
        Assert.True(live.CanSave);
        Assert.Equal(Ultima2SharedPrompt.Save, live.SharedPrompt);
        Assert.Equal(3, live.DoorClock);
        Assert.Equal(Ultima2SurfaceResult.Saved, live.CompleteSave());
        Assert.Equal(2, live.DoorClock);
        Assert.Null(live.SharedPrompt);
        Assert.Equal(40_000, live.Food);
    }

    [Fact]
    public void ManualNegateFreezesDistantCreaturesForTwentyTurns()
    {
        var map = NewMap();
        map.Actors[1] = new(25, 20, 16, 0x30, 8, 0, 0, 0);
        map.SetCell(25, 20, 0x30);
        map.Actors[2] = new(19, 20, 16, 0x30, 8, 0, 0, 0);
        map.SetCell(19, 20, 0x30);
        var items = new int[16];
        items[13] = 1;
        // The adjacent actor hits every turn, but the distant actor remains frozen.
        var live = Start(map, items: items, random: () => 2);
        Assert.Equal(Ultima2SurfaceResult.Negated, live.Step(Ultima2SurfaceCommand.Negate));
        Assert.Equal(19, live.NegateTurns);
        Assert.Equal(0, live.Items[13]);
        Assert.Equal((byte)25, map.Actors[1].X);
        Assert.True(live.HitPoints < 400);
        for (var turn = 0; turn < 19; turn++)
            live.Step(Ultima2SurfaceCommand.Jump);
        Assert.Equal(0, live.NegateTurns);
        Assert.Equal((byte)25, map.Actors[1].X);
        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.Negate));
        Assert.Equal((byte)24, map.Actors[1].X);
    }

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

    [Fact]
    public void SettledPassFoodDeathAndOccupiedDoorRulesApplyToEverySession()
    {
        var letter = Start(NewMap(), food: 20);
        Assert.Equal(Ultima2SurfaceResult.Passed, letter.Step(Ultima2SurfaceCommand.PassLetter));
        Assert.Equal(10, letter.Food);
        Assert.Equal(Ultima2SurfaceResult.Died, letter.Step(Ultima2SurfaceCommand.PassLetter));

        var space = Start(NewMap(), food: 10, ticks: 1);
        space.Step(Ultima2SurfaceCommand.Pass);
        Assert.True(space.IsDead);
        Assert.Equal(0, space.Food);
        Assert.Equal(1, space.DoorClock);

        var door = Start(NewMap(), ticks: 1, x: 21, y: 20);
        door.Step(Ultima2SurfaceCommand.Pass);
        Assert.Equal(8, door.Map.Cell(21, 20));
        Assert.Equal(1, door.DoorIndex);

        var swamp = NewMap();
        swamp.SetCell(21, 20, 0x04);
        var fatal = Start(swamp, hitPoints: 5);
        Assert.Equal(Ultima2SurfaceResult.Died, fatal.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(0, fatal.HitPoints);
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
        var rolls = new Queue<byte>([255, 0, 2, 0, 255, 255]);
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

    [Fact]
    public void MountedSwampMovementChargesFoodAndDamage()
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x47);
        map.SetCell(21, 20, 0x04);
        var live = Start(map);

        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal((21, 20), (live.X, live.Y));
        Assert.Equal(39_962, live.Food);
        Assert.Equal(395, live.HitPoints);
    }

    [Fact]
    public void MountedSwampMovementAcrossTheSeamWrapsTheCoordinate()
    {
        var map = NewMap();
        map.SetCell(63, 20, 0x44);
        map.SetCell(0, 20, 0x04);
        var live = Start(map, x: 63);
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal((0, 20), (live.X, live.Y));
        Assert.Equal(395, live.HitPoints);
        Assert.Equal(39_962, live.Food);
        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.Xit));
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
    [InlineData(37, Ultima2SurfaceResult.Died)]
    [InlineData(38, Ultima2SurfaceResult.Died)]
    [InlineData(39, Ultima2SurfaceResult.Moved)]
    public void MountedFoodBoundaryUsesTheSettledZeroRule(int food, Ultima2SurfaceResult expected)
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x44);
        var live = Start(map, food: food);
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(expected, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(expected == Ultima2SurfaceResult.Died ? 0 : 1, live.Food);
        Assert.Equal((21, 20), (live.X, live.Y));
    }

    [Fact]
    public void MountedCommandTerrainBranchesMatchTheSettledRules()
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
                0 or 8 => Ultima2SurfaceResult.Blocked,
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

    [Theory]
    [InlineData(Ultima2SurfaceCommand.Ready, '3', 0x18, true, Ultima2SurfaceResult.InsufficientAttribute, 2)]
    [InlineData(Ultima2SurfaceCommand.Ready, '3', 0x19, true, Ultima2SurfaceResult.EquipmentReady, 3)]
    [InlineData(Ultima2SurfaceCommand.Ready, '9', 0x99, false, Ultima2SurfaceResult.EquipmentNotOwned, 2)]
    [InlineData(Ultima2SurfaceCommand.Ready, '9', 0x99, true, Ultima2SurfaceResult.EquipmentReady, 9)]
    [InlineData(Ultima2SurfaceCommand.Ready, '0', 0, false, Ultima2SurfaceResult.InsufficientAttribute, 2)]
    [InlineData(Ultima2SurfaceCommand.Ready, '0', 1, false, Ultima2SurfaceResult.EquipmentReady, 0)]
    [InlineData(Ultima2SurfaceCommand.Wear, '3', 0x18, true, Ultima2SurfaceResult.InsufficientAttribute, 2)]
    [InlineData(Ultima2SurfaceCommand.Wear, '3', 0x19, true, Ultima2SurfaceResult.EquipmentReady, 3)]
    [InlineData(Ultima2SurfaceCommand.Wear, '6', 0x99, false, Ultima2SurfaceResult.EquipmentNotOwned, 2)]
    [InlineData(Ultima2SurfaceCommand.Wear, '7', 1, false, Ultima2SurfaceResult.EquipmentReady, 0)]
    public void EquipmentPromptsUsePackedAttributesAndOwnership(Ultima2SurfaceCommand command, char choice,
        byte attribute, bool owned, Ultima2SurfaceResult result, int expected)
    {
        var trade = new Ultima2TradeState(0, 0, 0, 0);
        if (owned)
        {
            Array.Fill(trade.Weapons, 1);
            Array.Fill(trade.Armour, 1);
        }
        var live = Start(NewMap(), ticks: 5, trade: trade, armour: 2, combat: new(attribute, attribute, 2, 0, 0, 0));

        Assert.Equal(Ultima2SurfaceResult.AwaitingEquipmentInput, live.Step(command));
        Assert.Equal(command, live.EquipmentPrompt!.Command);
        Assert.False(live.CanSave);
        Assert.Equal(Ultima2SurfaceResult.AwaitingEquipmentInput, live.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(Ultima2SurfaceResult.AwaitingEquipmentInput, live.PressEquipmentKey('!'));
        Assert.Equal(5, live.DoorClock);
        Assert.Equal(result, live.PressEquipmentKey(choice));
        Assert.Null(live.EquipmentPrompt);
        Assert.True(live.CanSave);
        Assert.Equal(expected, command == Ultima2SurfaceCommand.Ready ? live.Weapon : live.Armour);
        Assert.Equal(owned ? 9 : 0, trade.Weapons.Sum());
        Assert.Equal(owned ? 6 : 0, trade.Armour.Sum());
        Assert.Equal(4, live.DoorClock);
        Assert.Equal(40_000, live.Food);
        Assert.Equal(command, live.LastCommand);
    }

    [Theory]
    [InlineData(0x60, 0, 0, 1, 99, 99, 99)]
    [InlineData(0xFC, 0, 7, 99, 0, 99, 0)]
    [InlineData(0xFC, 64, 0, 99, 99, 99, 99)]
    [InlineData(0xF0, 0, 3, 99, 99, 3, 0)]
    [InlineData(0xF8, 1, 0, 99, 99, 99, 0)]
    public void APlayerKillRestoresTheGroundAndAwardsLoot(byte tile, byte firstLootRoll, byte secondLootRoll,
        int keys, int tools, int torches, int itemAmount)
    {
        var map = NewMap();
        map.Actors[31] = new(21, 20, 1, tile, 0x0C, 5, 1, 255);
        map.SetCell(21, 20, tile);
        var loot = tile switch
        {
            0xFC or 0xF0 => new[] { firstLootRoll, secondLootRoll },
            0xF8 => new[] { firstLootRoll },
            _ => Array.Empty<byte>()
        };
        var rolls = new Queue<byte>([0, .. loot, 23, 3, 255]);
        var trade = new Ultima2TradeState(9999, 0, 0, 0);
        var live = Start(map, trade: trade, random: rolls.Dequeue, keys: 99,
            items: Enumerable.Repeat(99, 16).ToArray(), combat: new(0x35, 0x35, 4, 9999, 99, 99));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Attack));
        Assert.Equal(Ultima2SurfaceResult.ActorKilled, live.Step(Ultima2SurfaceCommand.East));
        Assert.Empty(rolls);
        Assert.Equal(new Ultima2SurfaceActor(0, 0, 0, 0, 0, 5, 1, 255), map.Actors[31]);
        Assert.Equal(0x0C, map.Cell(21, 20));
        Assert.Equal(16, trade.Gold);
        Assert.Equal(3, live.Experience);
        Assert.Equal(keys, live.Keys);
        Assert.Equal(tools, live.Tools);
        Assert.Equal(torches, live.Torches);
        var item = tile switch { 0xFC => secondLootRoll & 15, 0xF0 => 5, 0xF8 => 2, _ => 0 };
        Assert.Equal(itemAmount, live.Items[item]);
        Assert.Equal(40_000, live.Food);
        Assert.Equal(Ultima2SurfaceCommand.Attack, live.LastCommand);
    }

    [Fact]
    public void PlayerAttackRequiresADirectionAndUsesTheOriginalZeroBoundary()
    {
        var map = NewMap();
        map.Actors[31] = new(21, 20, 21, 0x30, 8, 0, 0, 0);
        map.SetCell(21, 20, 0x30);
        var rolls = new Queue<byte>([0, 255, 255]);
        var live = Start(map, ticks: 5, random: rolls.Dequeue, combat: new(0x35, 0x35, 4, 0, 0, 0));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Attack));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Pass));
        Assert.Equal(5, live.DoorClock);
        Assert.False(live.CanSave);
        Assert.Equal(Ultima2SurfaceResult.AttackHit, live.Step(Ultima2SurfaceCommand.East));
        // At zero the actor survives, retreats and recovers one hit point in the same turn.
        Assert.Equal((22, 20, 1), ((int)map.Actors[31].X, map.Actors[31].Y, map.Actors[31].HitPoints));
        Assert.Equal(8, map.Cell(21, 20));
        Assert.Equal(0x30, map.Cell(22, 20));
        Assert.Equal(4, live.DoorClock);
        Assert.Empty(rolls);
    }

    [Theory]
    [InlineData(Ultima2SurfaceCommand.Attack)]
    [InlineData(Ultima2SurfaceCommand.Unlock)]
    [InlineData(Ultima2SurfaceCommand.Offer)]
    [InlineData(Ultima2SurfaceCommand.Steal)]
    [InlineData(Ultima2SurfaceCommand.Transact)]
    public void DirectionExpiryConsumesAWorldTurnWithoutFood(Ultima2SurfaceCommand command)
    {
        var live = Start(NewMap(), ticks: 5);
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(command));
        Assert.Equal(Ultima2SurfaceResult.Passed, live.ExpireDirection());
        Assert.Equal(4, live.DoorClock);
        Assert.Equal(40_000, live.Food);
        Assert.Equal(command, live.LastCommand);
        Assert.Throws<InvalidOperationException>(() => live.ExpireDirection());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OutdoorTransactAlwaysGivesNoResponseAfterADirection(bool hasActor)
    {
        var map = NewMap();
        if (hasActor)
        {
            map.Actors[31] = new(21, 20, 100, 0x68, 8, 128, 0, 0, "Reply");
            map.SetCell(21, 20, 0x68);
        }
        var live = Start(map, ticks: 5);
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Transact));
        Assert.Equal(5, live.DoorClock);
        Assert.Equal(Ultima2SurfaceResult.NoResponse, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal((20, 20), (live.X, live.Y));
        Assert.Equal(4, live.DoorClock);
        Assert.Equal(40_000, live.Food);
    }

    [Theory]
    [InlineData(0, Ultima2SurfaceResult.EmptyPile, 0)]
    [InlineData(3, Ultima2SurfaceResult.GotArmour, 1)]
    public void GetRemovesAnArmourPileEvenWhenEmpty(byte roll, Ultima2SurfaceResult expected, int stock)
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x57);
        var rolls = new Queue<byte>([roll, 255]);
        var live = Start(map, ticks: 5, random: rolls.Dequeue);
        Assert.Equal(expected, live.Step(Ultima2SurfaceCommand.Get));
        Assert.Equal(stock, live.Trade.Armour[2]);
        Assert.Equal(8, map.Cell(20, 20));
        Assert.Empty(rolls);
        Assert.Equal(4, live.DoorClock);
        Assert.Equal(40_000, live.Food);
    }

    [Fact]
    public void OutdoorOfferHoldsTimeUntilPaymentAndIgnoresTheSlotZeroSentinel()
    {
        var map = NewMap();
        map.Actors[0] = new(21, 20, 10, 0x68, 8, 129, 0, 0);
        map.SetCell(21, 20, 0x68);
        var trade = new Ultima2TradeState(500, 0, 0, 0);
        var live = Start(map, ticks: 5, trade: trade);
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Offer));
        Assert.False(live.CanSave);
        Assert.Equal(Ultima2SurfaceResult.OfferNoTarget, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(4, live.DoorClock);
        map.Actors[31] = map.Actors[0];
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Offer));
        Assert.Equal(Ultima2SurfaceResult.AwaitingOfferInput, live.Step(Ultima2SurfaceCommand.East));
        Assert.False(live.CanSave);
        Assert.Equal(4, live.DoorClock);
        Assert.Equal(Ultima2SurfaceResult.OfferAccepted, live.PressOfferKey('5'));
        Assert.Equal(0, trade.Gold);
        Assert.Equal(0, trade.Weapons[8]);
        Assert.Equal(3, live.DoorClock);
        Assert.True(live.CanSave);
    }

    [Theory]
    [InlineData(0x14, 32, 31, 3, 0x00, 0x7C, 0x68, 0, 0, 0, Ultima2SurfaceResult.StoleFood, 1)]
    [InlineData(0x18, 31, 31, 3, 0x43, 0x80, 0x68, 129, 7, 0, Ultima2SurfaceResult.StoleWeapon, 2)]
    [InlineData(0x18, 32, 31, 0, 0x43, 0xFF, 0x68, 43, 3, 0, Ultima2SurfaceResult.StoleArmour, 2)]
    [InlineData(0x18, 31, 31, 3, 0x86, 0x7C, 0x68, 255, 7, 0, Ultima2SurfaceResult.StoleWeapon, 2)]
    [InlineData(0x14, 31, 31, 3, 0x43, 0x7C, 0x68, 0, 1, 0, Ultima2SurfaceResult.StealFailed, 2)]
    [InlineData(0x18, 32, 32, 3, 0x43, 0x7C, 0x68, 129, 1, 0, Ultima2SurfaceResult.StoleHorse, 1)]
    [InlineData(0x18, 32, 32, 3, 0x43, 0x7C, 0x68, 130, 1, 0, Ultima2SurfaceResult.StealFailed, 2)]
    [InlineData(0x18, 32, 32, 3, 0x43, 0x7C, 0x68, 0, 1, 1, Ultima2SurfaceResult.StealFailed, 2)]
    [InlineData(0x18, 31, 32, 3, 0x43, 0x7C, 0x68, 0, 1, 0, Ultima2SurfaceResult.StealFailed, 2)]
    [InlineData(0x14, 32, 32, 3, 0x43, 0x7C, 0x68, 0, 1, 0, Ultima2SurfaceResult.StealFailed, 2)]
    [InlineData(0x20, 32, 31, 3, 0x43, 0x7C, 0x68, 0, 1, 0, Ultima2SurfaceResult.StealFailed, 2)]
    [InlineData(0x18, 31, 31, 0, 0x43, 0x7C, 0x68, 44, 1, 0, Ultima2SurfaceResult.StealFailed, 2)]
    [InlineData(0x18, 31, 31, 3, 0x43, 0x7C, 0x68, 130, 1, 0, Ultima2SurfaceResult.StealFailed, 2)]
    [InlineData(0x18, 31, 31, 3, 0x43, 0x7D, 0x68, 0, 0, 0, Ultima2SurfaceResult.StealFailed, 1)]
    [InlineData(0x18, 31, 31, 3, 0x43, 0x7C, 0x69, 0, 0, 0, Ultima2SurfaceResult.StealFailed, 1)]
    [InlineData(0x18, 31, 31, 3, 0x43, 0x7C, 0x68, 0, 0, 1, Ultima2SurfaceResult.StealFailed, 2)]
    public void StealTestsTheCounterAgilityProfessionGuardAndShopBeforeAwardingStock(byte entrance, int x, int y,
        int profession, byte packedAgility, byte counter, byte merchant, byte first, byte second, byte guardSelector,
        Ultima2SurfaceResult expected, int expectedRolls)
    {
        var map = NewMap();
        map.SetCell(20, 20, entrance);
        var trade = new Ultima2TradeState(123, profession, 0, 0);
        Array.Fill(trade.Weapons, 99);
        Array.Fill(trade.Armour, 99);
        var rolls = new Queue<byte>();
        var live = Start(map, settlement: NewMap(), trade: trade, keys: 99, random: () => rolls.Dequeue(),
            combat: new(0, packedAgility, 0, 0, 0, 0));
        Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
        while (live.Y > y)
            Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.North));
        if (live.X < x)
            Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.East));
        live.Map.SetCell(x, y - 1, counter);
        live.Map.SetCell(x, y - 2, merchant);
        live.Map.Actors[0] = live.Map.Actors[0] with { Selector = guardSelector };

        foreach (var roll in new[] { first, second }.Take(expectedRolls))
            rolls.Enqueue(roll);
        var food = live.Food;
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Steal));
        Assert.Equal(expectedRolls, rolls.Count);
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Pass));
        Assert.Equal(expected, live.Step(Ultima2SurfaceCommand.North));
        Assert.Empty(rolls);
        Assert.Equal(expected == Ultima2SurfaceResult.StoleHorse ? Ultima2Vehicle.Horse : Ultima2Vehicle.OnFoot,
            live.Vehicle);
        Assert.Equal(expected == Ultima2SurfaceResult.StoleFood ? food + 10_000 : food, live.Food);
        Assert.Equal((counter, merchant), (live.Map.Cell(x, y - 1), live.Map.Cell(x, y - 2)));
        Assert.Equal(123, trade.Gold);
        Assert.Equal(99, live.Keys);
        Assert.Equal(expected == Ultima2SurfaceResult.StoleWeapon ? 0 : 99, trade.Weapons[7]);
        Assert.Equal(expected == Ultima2SurfaceResult.StoleArmour ? 0 : 99, trade.Armour[3]);
        Assert.Equal(expected == Ultima2SurfaceResult.StoleWeapon ? 8 * 99 : 9 * 99, trade.Weapons.Sum());
        Assert.Equal(expected == Ultima2SurfaceResult.StoleArmour ? 5 * 99 : 6 * 99, trade.Armour.Sum());
    }

    [Fact]
    public void StolenHorseCanLeaveTownAndDismountButCannotReplaceAnExistingMount()
    {
        var surface = NewMap();
        surface.SetCell(20, 20, 0x18);
        var town = NewMap();
        town.SetCell(32, 61, 0x7C);
        town.SetCell(32, 60, 0x68);
        var trade = new Ultima2TradeState(0, 3, 0, 0);
        var live = Start(surface, settlement: town, trade: trade, random: () => 7,
            combat: new(0, 0x43, 0, 0, 0, 0));

        Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Steal));
        Assert.Equal(Ultima2SurfaceResult.StoleHorse, live.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(Ultima2Vehicle.Horse, live.Vehicle);
        Assert.Equal(0, trade.Gold);

        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Steal));
        Assert.Equal(Ultima2SurfaceResult.StealFailed, live.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(Ultima2Vehicle.Horse, live.Vehicle);
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.South));
        Assert.Equal(Ultima2SurfaceResult.Left, live.Step(Ultima2SurfaceCommand.South));
        Assert.Equal(Ultima2Vehicle.Horse, live.Vehicle);
        Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(Ultima2SurfaceResult.Dismounted, live.Step(Ultima2SurfaceCommand.Xit));
        Assert.Equal(0x44, live.Map.Cell(21, 20));
        Assert.True(live.CanSave);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(8, true)]
    [InlineData(7, false)]
    public void FailedStealAlertsOnlyTheFirstEightSettlementSlotsOnTheCatchRoll(byte roll, bool caught)
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x18);
        var rolls = new Queue<byte>([roll]);
        var live = Start(map, settlement: NewMap(), random: rolls.Dequeue);
        live.Step(Ultima2SurfaceCommand.Enter);
        live.Step(Ultima2SurfaceCommand.Steal);
        Assert.Equal(Ultima2SurfaceResult.StealFailed, live.Step(Ultima2SurfaceCommand.North));
        Assert.Empty(rolls);
        Assert.All(live.Map.Actors.Take(8), actor => Assert.Equal(caught ? 1 : 0, actor.Selector));
        Assert.All(live.Map.Actors.Skip(8), actor => Assert.Equal(0, actor.Selector));
    }

    [Theory]
    [InlineData(8, 8, 0)]
    [InlineData(31, 31, 0)]
    [InlineData(32, 0, 1)]
    [InlineData(63, 31, 1)]
    [InlineData(64, 0, 2)]
    [InlineData(95, 31, 2)]
    [InlineData(96, -1, -1)]
    [InlineData(255, -1, -1)]
    public void DelayedStealCatchWritesWithinTheActorTable(int pursuitIndex, int slot, int field)
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x18);
        var live = Start(map, settlement: NewMap(), random: () => 0);
        live.Step(Ultima2SurfaceCommand.Enter);
        live.Step(Ultima2SurfaceCommand.Steal);
        Assert.Equal(Ultima2SurfaceResult.StealFailed,
            live.Step(Ultima2SurfaceCommand.North, (ushort)(pursuitIndex * 256 + 255)));

        for (var index = 0; index < live.Map.Actors.Length; index++)
        {
            var actor = live.Map.Actors[index];
            Assert.Equal(index < 8 || field == 0 && index == slot ? 1 : 0, actor.Selector);
            Assert.Equal(field == 1 && index == slot ? 1 : 0, actor.DeltaX);
            Assert.Equal(field == 2 && index == slot ? 1 : 0, actor.DeltaY);
        }
    }

    [Fact]
    public void VillageFoodTheftWrapsTheHundredsByteAndPreservesKeys()
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x14);
        var live = Start(map, food: 999_999, keys: 42, settlement: NewMap(),
            trade: new Ultima2TradeState(0, 3, 0, 0), random: () => 0);
        live.Step(Ultima2SurfaceCommand.Enter);
        for (var step = 0; step < 31; step++)
            live.Step(Ultima2SurfaceCommand.North);
        live.Step(Ultima2SurfaceCommand.East);
        live.Map.SetCell(32, 30, 0x7C);
        live.Map.SetCell(32, 29, 0x68);
        var food = live.Food;
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Steal));
        Assert.Equal(Ultima2SurfaceResult.StoleFood, live.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(food - 990_000, live.Food);
        Assert.Equal(42, live.Keys);
    }

    [Fact]
    public void OutdoorStealFailureNeverAlertsActorsAndAdvancesTime()
    {
        var map = NewMap();
        var rolls = new Queue<byte>([0, 255]);
        var live = Start(map, ticks: 5, random: rolls.Dequeue);
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Steal));
        Assert.False(live.CanSave);
        Assert.Equal(Ultima2SurfaceResult.StealFailed, live.Step(Ultima2SurfaceCommand.North));
        Assert.Empty(rolls);
        Assert.All(map.Actors, actor => Assert.Equal(0, actor.Selector));
        Assert.Equal(4, live.DoorClock);
        Assert.Equal(40_000, live.Food);
        Assert.True(live.CanSave);
    }

    [Fact]
    public void StealUsesTheRawLinearMapProbeButRefusesReadsOutsideThePayload()
    {
        var map = NewMap();
        map.SetCell(0, 21, 0x7C);
        map.SetCell(1, 21, 0x68);
        var rolls = new Queue<byte>([0, 0, 1, 255]);
        var live = Start(map, x: 63, y: 20, random: rolls.Dequeue);
        live.Step(Ultima2SurfaceCommand.Steal);
        Assert.Equal(Ultima2SurfaceResult.StealFailed, live.Step(Ultima2SurfaceCommand.East));
        // The aliased counter and merchant pass the shop check, so both profession rolls occur.
        Assert.Empty(rolls);

        rolls = new Queue<byte>([1, 255]);
        live = Start(NewMap(), x: 63, y: 63, random: rolls.Dequeue);
        live.Step(Ultima2SurfaceCommand.Steal);
        Assert.Equal(Ultima2SurfaceResult.StealFailed, live.Step(Ultima2SurfaceCommand.East));
        Assert.Empty(rolls);
    }

    [Fact]
    public void TransactExpiryEndsTheSettlementTurnWithoutResolvingATarget()
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x18);
        var live = Start(map, settlement: NewMap());
        Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Transact));
        Assert.Equal(Ultima2SurfaceResult.Passed, live.ExpireDirection());
        Assert.Equal(Ultima2SurfaceCommand.Transact, live.LastCommand);
        Assert.Equal(40_000, live.Food);
    }

    [Fact]
    public void ArmParalysisRefusesAttackBeforeDirectionInput()
    {
        var map = NewMap();
        map.Actors[31] = new(22, 20, 100, 0x38, 8, 0, 0, 0);
        map.SetCell(22, 20, 0x38);
        var rolls = new Queue<byte>([0, 3, 255]);
        var live = Start(map, ticks: 5, random: () => rolls.TryDequeue(out var roll) ? roll : (byte)255);
        Assert.Equal(Ultima2SurfaceResult.Passed, live.Step(Ultima2SurfaceCommand.PassLetter));
        Assert.Equal(2, live.Status.ArmParalysis);
        Assert.Equal(Ultima2SurfaceResult.ArmParalysed, live.Step(Ultima2SurfaceCommand.Attack));
        Assert.Equal(1, live.Status.ArmParalysis);
        Assert.Equal(3, live.DoorClock);
        Assert.Equal(39_990, live.Food);
    }

    [Fact]
    public void NewlyWornArmourProtectsAgainstTheSameTurnsActorAttack()
    {
        var map = NewMap();
        map.Actors[31] = new(21, 20, 32, 0x30, 8, 0, 0, 0);
        map.SetCell(21, 20, 0x30);
        var rolls = new Queue<byte>([255, 0, 8, 0, 255]);
        var trade = new Ultima2TradeState(0, 0, 0, 0);
        trade.Armour[0] = 1;
        var live = Start(map, random: rolls.Dequeue, trade: trade, combat: new(0x35, 0x35, 0, 0, 0, 0));
        Assert.Equal(Ultima2SurfaceResult.AwaitingEquipmentInput, live.Step(Ultima2SurfaceCommand.Wear));
        Assert.Equal(Ultima2SurfaceResult.EquipmentReady, live.PressEquipmentKey('1'));
        Assert.Equal(400, live.HitPoints);
        Assert.Equal(1, live.Armour);
        Assert.Empty(rolls);
    }

    [Fact]
    public void SilentTurnsReportRefusalsAndTerrain()
    {
        var map = NewMap();
        var events = new List<Ultima2TurnEvent>();
        var live = Start(map, report: events.Add);
        Assert.Equal(Ultima2SurfaceResult.Jumped, live.Step(Ultima2SurfaceCommand.Jump));
        Assert.Equal([Ultima2TurnEvent.CommandRefused, Ultima2TurnEvent.WorldTurn, Ultima2TurnEvent.Redraw], events);
        events.Clear();
        live.Step(Ultima2SurfaceCommand.Pass);
        Assert.Equal([Ultima2TurnEvent.WorldTurn, Ultima2TurnEvent.Redraw], events);
    }

    [Theory]
    [InlineData(0x35, 3, 0, 0, false)]
    [InlineData(0x35, 4, 0, 0, true)]
    [InlineData(0x99, 9, 0, 0, false)]
    [InlineData(0x99, 10, 0, 0, true)]
    [InlineData(0x35, 4, 2, 1, false)]
    [InlineData(0x35, 4, 2, 2, true)]
    [InlineData(0x35, 4, 2, 7, false)]
    public void SurfaceDefenceUsesDecimalAgilityThenEquippedArmour(byte packedAgility, byte dodgeRoll,
        int armour, byte armourRoll, bool hit)
    {
        var map = NewMap();
        map.Actors[31] = new(21, 20, 32, 0x30, 8, 0, 0, 0);
        map.SetCell(21, 20, 0x30);
        var rolls = new Queue<byte>([255, 0, (byte)(dodgeRoll * 2)]);
        if (dodgeRoll >= (packedAgility >> 4) + 1)
            rolls.Enqueue(armourRoll);
        rolls.Enqueue(255);
        if (hit)
            rolls.Enqueue(255);
        var events = new List<Ultima2TurnEvent>();
        var live = Start(map, random: rolls.Dequeue, armour: armour, combat: new(0, packedAgility, 0, 0, 0, 0),
            report: events.Add);
        live.Step(Ultima2SurfaceCommand.Pass);
        Assert.Equal(hit ? 398 : 400, live.HitPoints);
        Assert.Equal(hit ? [Ultima2TurnEvent.WorldTurn, Ultima2TurnEvent.ActorAttacks, Ultima2TurnEvent.PlayerHit,
            Ultima2TurnEvent.Redraw] : [Ultima2TurnEvent.WorldTurn, Ultima2TurnEvent.ActorAttacks, Ultima2TurnEvent.Redraw],
            events);
        Assert.Empty(rolls);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ResolvedAttacksAlertSettlementGuards(bool hit, bool hasTarget)
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x18);
        var town = NewMap();
        if (hasTarget)
        {
            town.SetCell(32, 62, 0x68);
            town.Actors[31] = new(32, 62, 100, 0x68, 8, 0, 0, 0);
        }
        town.Actors[0] = new(10, 10, 100, 0x60, 8, 0, 0, 0);
        town.SetCell(10, 10, 0x60);
        var rolls = new Queue<byte>([hit ? (byte)0 : (byte)255]);
        var live = Start(map, settlement: town, random: () => rolls.TryDequeue(out var roll) ? roll : (byte)255,
            combat: new(0x35, 0x35, 4, 0, 0, 0));
        Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Attack));
        Assert.Equal(hit ? Ultima2SurfaceResult.AttackHit : Ultima2SurfaceResult.AttackMissed,
            live.Step(Ultima2SurfaceCommand.East));
        Assert.All(live.Map.Actors.Take(8), actor => Assert.Equal(1, actor.Selector));
        Assert.Equal(hasTarget ? 1 : 0, live.Map.Actors[31].Selector);
    }

    [Theory]
    [InlineData(21, Ultima2SurfaceResult.MinaxRelocated)]
    [InlineData(20, Ultima2SurfaceResult.Victorious)]
    public void AttackingMinaxRelocatesHerOrEndsPlay(byte hitPoints, Ultima2SurfaceResult expected)
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x20);
        var castle = NewMap();
        castle.SetCell(32, 62, 0x40);
        castle.Actors[31] = new(32, 62, hitPoints, 0x40, 8, 0x84, 0, 0);
        var live = Start(map, settlement: castle, random: () => 0, combat: new(0x35, 0x35, 4, 0, 0, 0));
        Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Attack));
        Assert.Equal(expected, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(8, live.Map.Cell(32, 62));
        Assert.Equal(expected == Ultima2SurfaceResult.Victorious, live.IsVictorious);
        if (live.IsVictorious)
        {
            Assert.False(live.CanSave);
            Assert.Throws<InvalidOperationException>(() => live.Step(Ultima2SurfaceCommand.Pass));
        }
        else
        {
            Assert.Equal(new Ultima2SurfaceActor(62, 32, 0, 0x40, 8, 0x84, 0, 0), live.Map.Actors[31]);
            Assert.Equal(0x40, live.Map.Cell(62, 32));
        }
    }

    [Fact]
    public void MinaxEndingCollapsesTheCastleAndScrollsTheFreshWorldWithoutTurns()
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x20);
        var castle = NewMap();
        castle.SetCell(32, 62, 0x40);
        castle.Actors[31] = new(32, 62, 20, 0x40, 8, 0x84, 0, 0);
        var future = NewMap();
        future.SetCell(55, 60, 0x74);
        future.SetCell(0, 1, 0x40);
        var collapse = false;
        var rolls = 0;
        byte Roll()
        {
            if (!collapse)
                return 0;
            var index = rolls++;
            return (byte)(index % 2 == 0 ? 128 + index / 2 % 64 : 64 + index / 128);
        }

        var live = Start(map, settlement: castle, otherMap: future, random: Roll,
            combat: new(0x35, 0x35, 4, 0, 0, 0));
        Assert.Throws<InvalidOperationException>(() => live.AdvanceEnding());
        Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Attack));
        Assert.Equal(Ultima2SurfaceResult.Victorious, live.Step(Ultima2SurfaceCommand.East));
        var actors = live.Map.Actors.ToArray();
        var clocks = (live.Status, live.Food, live.HitPoints, live.DoorClock, live.SpawnCounter);
        Assert.Equal(Ultima2EndingPhase.Collapse, live.Ending!.Phase);
        Assert.Equal(0, live.Ending.RubbleBatches);
        Assert.Null(live.Ending.DisplayCodes);
        collapse = true;

        for (var batch = 1; batch <= 64; batch++)
        {
            var frame = live.AdvanceEnding();
            Assert.Equal(Ultima2EndingPhase.Collapse, frame.Phase);
            Assert.Equal(batch, frame.RubbleBatches);
            Assert.Equal(batch * 128, rolls);
            Assert.Equal(Ultima2EndingSound.Rubble, frame.Sound);
            Assert.Equal((31, 62), frame.Center);
            Assert.Equal(0x78, frame.DisplayCodes![109]);
            Assert.Equal(4, frame.DisplayCodes[199]);
            Assert.Equal(0x74, live.Map.Cell(0, batch - 1));
        }
        Assert.All(live.Map.Cells, tile => Assert.Equal(0x74, tile));
        Assert.Equal(actors, live.Map.Actors);
        var force = live.AdvanceEnding();
        Assert.Equal(Ultima2EndingPhase.StrangeForce, force.Phase);
        Assert.Equal(Ultima2EndingSound.StrangeForce, force.Sound);
        Assert.Null(force.DisplayCodes);

        var first = live.AdvanceEnding();
        Assert.Equal(Ultima2EndingPhase.WorldScroll, first.Phase);
        Assert.Equal(Ultima2EndingSound.StrangeForce, first.Sound);
        Assert.Equal((0, 1), first.Center);
        Assert.Equal(0x3A, first.DisplayCodes![0]);
        Assert.Equal(0x28, first.DisplayCodes[109]);
        for (var index = 2; index <= 256; index++)
        {
            var frame = live.AdvanceEnding();
            Assert.Equal((index / 4 % 64, index % 64), frame.Center);
            Assert.Equal(Ultima2EndingSound.None, frame.Sound);
            Assert.Null(frame.Message);
        }
        Assert.Equal(8192, rolls);
        Assert.Equal(clocks, (live.Status, live.Food, live.HitPoints, live.DoorClock, live.SpawnCounter));
        Assert.Equal((2, 31, 62), (live.World, live.X, live.Y));
        Assert.False(live.CanSave);
        Assert.Equal(0x40, future.Cell(0, 1));
    }

    private static Ultima2SurfaceMap NewMap() => new(Enumerable.Repeat((byte)8, 64 * 64).ToArray(),
        Enumerable.Repeat(new Ultima2SurfaceActor(0, 0, 0, 0, 0, 0, 0, 0), 32).ToArray());

    [Theory]
    [InlineData(1, 5, 6, 6, 6, false, false)]
    [InlineData(4, 5, 7, 1, 1, true, false)]
    [InlineData(8, 6, 7, 1, 1, true, false)]
    [InlineData(14, 4, 7, 1, 1, true, true)]
    [InlineData(10, 0, 6, 6, 6, false, true)]
    public void RocketLaunchMatchesOriginalFuelDiversionAndArmour(int fuel, int armour,
        int xeno, int yako, int zabo, bool offCourse, bool dies)
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x50);
        var items = new int[16];
        items[7] = 1;
        items[15] = fuel;
        var live = Start(map, items: items, armour: armour, spaceRules: SpaceRules());
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        var doorClock = live.DoorClock;
        Assert.Equal(dies ? Ultima2SurfaceResult.Died : Ultima2SurfaceResult.Launched, live.Step(Ultima2SurfaceCommand.LaunchLand));
        Assert.Equal(new Ultima2SpaceCoordinates(xeno, yako, zabo), live.Space!.Coordinates);
        Assert.Equal(offCourse, live.Space.OffCourse);
        Assert.Equal(fuel - 1, live.Space.Fuel);
        Assert.Equal(doorClock, live.DoorClock);
        Assert.True(live.ParkedRocket);
        Assert.Equal((20, 20), (live.RocketX, live.RocketY));
    }

    [Fact]
    public void RocketHyperspaceWaitsForThreeDigitsAndCanHitTheSun()
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x50);
        var items = new int[16];
        items[7] = 1;
        items[15] = 6;
        var live = Start(map, items: items, armour: 5, spaceRules: SpaceRules());
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(Ultima2SurfaceResult.Launched, live.Step(Ultima2SurfaceCommand.LaunchLand));
        Assert.Equal(Ultima2SurfaceResult.Flying, live.Step(Ultima2SurfaceCommand.West));
        Assert.Equal((32, 64), live.Space!.ViewCenter);
        Assert.Equal(Ultima2SurfaceResult.Flying, live.AdvanceSpace());
        Assert.Equal(Ultima2SurfaceResult.AwaitingCoordinates, live.Step(Ultima2SurfaceCommand.Hyperspace));
        Assert.Equal(Ultima2SurfaceResult.AwaitingCoordinates, live.AdvanceSpace(key: 'a'));
        Assert.Equal(0, live.Space!.DigitsEntered);
        Assert.Equal(Ultima2SurfaceResult.AwaitingCoordinates, live.AdvanceSpace(key: '9'));
        Assert.Equal(Ultima2SurfaceResult.AwaitingCoordinates, live.AdvanceSpace(key: '9'));
        Assert.Equal(Ultima2SurfaceResult.Warped, live.AdvanceSpace(key: '9'));
        Assert.Equal(9, live.Space!.OrbitPlanet);
        Assert.Equal(4, live.Space.Fuel);
        // The next warp spends one unit and diverts the ship. Landing in deep space is refused.
        live.Step(Ultima2SurfaceCommand.Hyperspace);
        foreach (var digit in "444")
            live.AdvanceSpace(key: digit);
        Assert.Equal(new Ultima2SpaceCoordinates(7, 1, 1), live.Space!.Coordinates);
        Assert.Equal(Ultima2SurfaceResult.LandingBlocked, live.Step(Ultima2SurfaceCommand.LaunchLand));
        live.Step(Ultima2SurfaceCommand.Hyperspace);
        live.AdvanceSpace(key: '4');
        live.AdvanceSpace(key: '4');
        Assert.Equal(Ultima2SurfaceResult.Died, live.AdvanceSpace(key: '4'));
        Assert.True(live.IsDead);
    }

    [Fact]
    public void RocketTouchdownMatchesAllRawTerrainBytes()
    {
        for (var raw = 0; raw <= byte.MaxValue; raw++)
        {
            var map = NewMap();
            map.SetCell(20, 20, 0x50);
            var arrival = NewMap();
            arrival.SetCell(0, 2, (byte)raw);
            var items = new int[16];
            items[7] = 1;
            items[15] = 1;
            var live = Start(map, items: items, armour: 5, otherMap: arrival, spaceRules: SpaceRules());
            Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
            Assert.Equal(Ultima2SurfaceResult.Launched, live.Step(Ultima2SurfaceCommand.LaunchLand));
            Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.Hyperspace));
            Assert.Equal(Ultima2SurfaceResult.LandingApproach, live.Step(Ultima2SurfaceCommand.LaunchLand));
            Assert.Equal((0, 0), (live.X, live.Y));
            var safe = (raw & 0x7F) == 8;
            Assert.Equal(safe ? Ultima2SurfaceResult.Landed : Ultima2SurfaceResult.Died, live.AdvanceSpace(key: ' '));
            Assert.Equal((0, 2), (live.X, live.Y));
            Assert.Equal(!safe, live.IsDead);
            if (safe)
            {
                // The landing test masks bit 7, whereas Xit tests the ordinary display code.
                Assert.Equal(raw == 8 ? Ultima2SurfaceResult.Dismounted : Ultima2SurfaceResult.Blocked,
                    live.Step(Ultima2SurfaceCommand.Xit));
            }
        }
    }

    [Fact]
    public void SpaceWarpPreservesTheDosRandomDrawsFromSpeakerNotes()
    {
        var draws = 0;
        var flight = new Ultima2SpaceFlight(new(6, 6, 6), () => { draws++; return 255; });
        flight.Warp(7, initialLaunch: true);
        Assert.Equal(16, draws);
        Assert.Equal(new Ultima2SpaceCoordinates(7, 1, 1), flight.Coordinates);
        flight.BeginCoordinates();
        foreach (var digit in new[] { 9, 9, 9 })
        {
            flight.Poll();
            flight.EnterDigit(digit);
        }
        flight.Warp(6, initialLaunch: false);
        Assert.Equal(82, draws);
        Assert.Equal(new Ultima2SpaceCoordinates(9, 9, 9), flight.Coordinates);
    }

    private static Ultima2SpaceRules SpaceRules()
    {
        var coordinates = Enumerable.Range(0, 10).Select(id => new Ultima2SpaceCoordinates(id, 0, id)).ToArray();
        coordinates[0] = new(6, 6, 6);
        coordinates[9] = new(9, 9, 9);
        return new(coordinates, new(), Enumerable.Repeat("planet", 10).ToArray());
    }

    [Fact]
    public void FrigateAndPlaneGroundCommandsMatchTheReplayedTileMatrix()
    {
        var items = new int[16];
        items[7] = items[9] = items[12] = 1;
        for (var raw = 0; raw <= byte.MaxValue; raw++)
        {
            var tile = (byte)raw;
            var display = (tile >> 1) & 0x7E;
            foreach (var carryItems in new[] { false, true })
            {
                var map = NewMap();
                map.SetCell(20, 20, tile);
                var board = Start(map, items: carryItems ? (int[])items.Clone() : null);
                var vehicle = display switch
                {
                    34 => Ultima2Vehicle.Horse,
                    36 when carryItems => Ultima2Vehicle.Frigate,
                    38 when carryItems => Ultima2Vehicle.Plane,
                    40 when carryItems => Ultima2Vehicle.Rocket,
                    _ => Ultima2Vehicle.OnFoot
                };
                Assert.Equal(vehicle == Ultima2Vehicle.OnFoot ? Ultima2SurfaceResult.Blocked : Ultima2SurfaceResult.Boarded,
                    board.Step(Ultima2SurfaceCommand.Board));
                Assert.Equal(vehicle, board.Vehicle);
                Assert.Equal(vehicle switch { Ultima2Vehicle.Frigate => 0, Ultima2Vehicle.OnFoot => tile, _ => 8 },
                    map.Cell(20, 20));
                Assert.Equal(40_000, board.Food);
            }

            foreach (var (vehicle, vehicleTile) in new[] { (Ultima2Vehicle.Frigate, (byte)0x48), (Ultima2Vehicle.Plane, (byte)0x4C), (Ultima2Vehicle.Rocket, (byte)0x50) })
            {
                var map = NewMap();
                map.SetCell(20, 20, vehicleTile);
                var dismount = Start(map, items: (int[])items.Clone());
                Assert.Equal(Ultima2SurfaceResult.Boarded, dismount.Step(Ultima2SurfaceCommand.Board));
                map.SetCell(20, 20, tile);
                var canDismount = display == 4 || vehicle == Ultima2Vehicle.Frigate && display == 0;
                Assert.Equal(canDismount ? Ultima2SurfaceResult.Dismounted : Ultima2SurfaceResult.Blocked,
                    dismount.Step(Ultima2SurfaceCommand.Xit));
                Assert.Equal(canDismount ? Ultima2Vehicle.OnFoot : vehicle, dismount.Vehicle);
                Assert.Equal(canDismount ? vehicleTile : tile, map.Cell(20, 20));
                Assert.Equal(40_000, dismount.Food);

                map = NewMap();
                map.SetCell(20, 20, vehicleTile);
                map.SetCell(21, 20, tile);
                var move = Start(map, items: (int[])items.Clone(), doorIndex: 1, doorGround: 8, otherMap: NewMap());
                Assert.Equal(Ultima2SurfaceResult.Boarded, move.Step(Ultima2SurfaceCommand.Board));
                var expected = (vehicle, display) switch
                {
                    (_, 46) => Ultima2SurfaceResult.Died,
                    (Ultima2Vehicle.Frigate, 0) => Ultima2SurfaceResult.Moved,
                    (Ultima2Vehicle.Frigate or Ultima2Vehicle.Rocket, _) => Ultima2SurfaceResult.Blocked,
                    (_, 96) => Ultima2SurfaceResult.Travelled,
                    (_, 0 or 6 or 8) => Ultima2SurfaceResult.Blocked,
                    (_, < 22 or >= 34 and <= 44 or 56) => Ultima2SurfaceResult.Moved,
                    _ => Ultima2SurfaceResult.Blocked
                };
                Assert.Equal(expected, move.Step(Ultima2SurfaceCommand.East));
                Assert.Equal(expected == Ultima2SurfaceResult.Blocked ? 20 : 21, move.X);
                Assert.Equal(expected == Ultima2SurfaceResult.Died ? 0 : vehicle == Ultima2Vehicle.Plane ? 39_962 : 40_000, move.Food);
                Assert.Equal(expected == Ultima2SurfaceResult.Died ? 0 : display == 2 ? 395 : 400, move.HitPoints);
            }
        }
    }

    [Fact]
    public void PlaneFlightUsesPollsAndExactGrassWithoutAdvancingWorldTurns()
    {
        for (var raw = 0; raw <= byte.MaxValue; raw++)
        {
            var map = NewMap();
            map.SetCell(20, 20, 0x4C);
            var items = new int[16];
            items[9] = items[11] = 1;
            var live = Start(map, ticks: 20, items: items);
            Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
            map.SetCell(20, 20, (byte)raw);
            Assert.Equal(Ultima2SurfaceResult.Launched, live.Step(Ultima2SurfaceCommand.LaunchLand));
            Assert.Equal(19, live.DoorClock);
            Assert.True(live.IsFlying);
            Assert.Equal(raw == 8 ? Ultima2SurfaceResult.Landed : Ultima2SurfaceResult.LandingBlocked,
                live.Step(Ultima2SurfaceCommand.LaunchLand));
            Assert.Equal(raw == 8 ? (20, 20) : (20, 19), (live.X, live.Y));
            Assert.Equal(raw != 8, live.IsFlying);
            Assert.Equal(raw == 8 ? 18 : 19, live.DoorClock);
            if (raw != 8)
                Assert.Equal(Ultima2SurfaceResult.Landed, live.Step(Ultima2SurfaceCommand.LaunchLand));
            Assert.Equal(Ultima2Vehicle.Plane, live.Vehicle);
            Assert.Equal(40_000, live.Food);
            Assert.Equal(1, live.Items[9]);
            Assert.Equal(1, live.Items[11]);
        }

        var terrain = NewMap();
        terrain.SetCell(20, 0, 0x4C);
        terrain.SetCell(20, 63, 0xC0);
        terrain.SetCell(21, 63, 0x5C);
        terrain.SetCell(22, 63, 0x10);
        var tools = new int[16];
        tools[9] = 1;
        var flight = Start(terrain, x: 20, y: 0, ticks: 20, items: tools);
        Assert.Equal(Ultima2SurfaceResult.Boarded, flight.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(Ultima2SurfaceResult.Blocked, flight.Step(Ultima2SurfaceCommand.LaunchLand));
        tools[11] = 1;
        Assert.Equal(Ultima2SurfaceResult.Launched, flight.Step(Ultima2SurfaceCommand.LaunchLand));
        Assert.Equal(Ultima2SurfaceResult.Flying, flight.AdvanceFlight());
        Assert.Equal((20, 63), (flight.X, flight.Y));
        Assert.Equal(Ultima2SurfaceResult.Flying, flight.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(Ultima2SurfaceResult.Flying, flight.Step(Ultima2SurfaceCommand.Xit));
        Assert.Equal((22, 63), (flight.X, flight.Y));
        Assert.Equal(Ultima2SurfaceResult.Flying, flight.Step(Ultima2SurfaceCommand.South));
        Assert.Equal((22, 0), (flight.X, flight.Y));
        Assert.Equal(18, flight.DoorClock);
        Assert.Equal(400, flight.HitPoints);
        Assert.Equal(0xC0, terrain.Cell(20, 63));
        Assert.Equal(Ultima2SurfaceResult.Landed, flight.Step(Ultima2SurfaceCommand.LaunchLand));
        Assert.Equal(Ultima2SurfaceResult.Dismounted, flight.Step(Ultima2SurfaceCommand.Xit));
        Assert.True(flight.CanSave);
    }

    [Fact]
    public void FrigateFireUsesEveryDamageByteAndTheSharedKillRules()
    {
        for (var roll = 0; roll <= byte.MaxValue; roll++)
        foreach (var hitPoints in new byte[] { 0, 31, 32, 64, 255 })
        {
            var map = NewMap();
            map.SetCell(20, 20, 0x48);
            var items = new int[16];
            items[12] = 1;
            byte nextRoll = 255;
            var live = Start(map, items: items, random: () =>
            {
                var value = nextRoll;
                nextRoll = 255;
                return value;
            });
            Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
            map.Actors[31] = new(21, 20, hitPoints, 0x30, 8, 0, 0, 0);
            map.SetCell(21, 20, 0x30);
            Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Fire));
            nextRoll = (byte)roll;
            var damage = roll | 32;
            var killed = damage > hitPoints;
            Assert.Equal(killed ? Ultima2SurfaceResult.ActorKilled : Ultima2SurfaceResult.AttackHit,
                live.Step(Ultima2SurfaceCommand.East));
            var remaining = hitPoints - damage;
            Assert.Equal(killed ? 0 : remaining < 15 ? remaining + 1 : remaining, map.Actors[31].HitPoints);
            Assert.Equal(killed ? 0 : 0x30, map.Actors[31].Tile);
            Assert.Equal(40_000, live.Food);
            Assert.Equal(1, live.Items[12]);
        }
    }

    [Fact]
    public void FrigateDirectionExpiryAndMissCompleteOneTurn()
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x48);
        var items = new int[16];
        items[12] = 1;
        var live = Start(map, ticks: 10, items: items);
        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.Fire));
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Fire));
        Assert.Equal(8, live.DoorClock);
        Assert.Equal(Ultima2SurfaceResult.Passed, live.ExpireDirection());
        Assert.Equal(7, live.DoorClock);
        Assert.Equal(Ultima2SurfaceResult.AwaitingDirection, live.Step(Ultima2SurfaceCommand.Fire));
        Assert.Equal(Ultima2SurfaceResult.AttackMissed, live.Step(Ultima2SurfaceCommand.East));
        Assert.Equal(6, live.DoorClock);
        Assert.False(live.CanSave);
        Assert.Equal(Ultima2SurfaceResult.Dismounted, live.Step(Ultima2SurfaceCommand.Xit));
        Assert.Equal(0x48, map.Cell(20, 20));
        Assert.True(live.CanSave);
    }

    [Fact]
    public void APlaneCanFlyOutOfTownAndRejectGroundedForestAcrossTheMapSeam()
    {
        var map = NewMap();
        map.SetCell(20, 20, 0x18);
        var town = NewMap();
        town.SetCell(31, 62, 0x4C);
        var items = new int[16];
        items[9] = items[11] = 1;
        var live = Start(map, settlement: town, items: items, ticks: 10);
        Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(Ultima2SurfaceResult.Boarded, live.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(Ultima2SurfaceResult.Launched, live.Step(Ultima2SurfaceCommand.LaunchLand));
        Assert.Equal(Ultima2SurfaceResult.Flying, live.Step(Ultima2SurfaceCommand.South));
        Assert.Equal((31, 63), (live.X, live.Y));
        Assert.Equal(Ultima2SurfaceResult.Left, live.AdvanceFlight());
        Assert.Equal(Ultima2EarthArea.Surface, live.Area);
        Assert.Equal((20, 20), (live.X, live.Y));
        Assert.Equal(Ultima2Vehicle.Plane, live.Vehicle);
        Assert.False(live.IsFlying);
        Assert.Equal(40_000, live.Food);
        Assert.Equal(9, live.DoorClock);

        var edge = NewMap();
        edge.SetCell(63, 20, 0x4C);
        edge.SetCell(0, 20, 0x0C);
        var grounded = Start(edge, x: 63, items: items);
        Assert.Equal(Ultima2SurfaceResult.Boarded, grounded.Step(Ultima2SurfaceCommand.Board));
        Assert.Equal(Ultima2SurfaceResult.Blocked, grounded.Step(Ultima2SurfaceCommand.East));
        Assert.Equal((63, 20), (grounded.X, grounded.Y));
        Assert.Equal(39_962, grounded.Food);
    }

    private static Ultima2Surface Start(Ultima2SurfaceMap map, int x = 20, int y = 20, int food = 40_000,
        byte ticks = 0, int doorIndex = 0, byte doorGround = 0, int hitPoints = 400,
        Func<byte>? random = null, Ultima2SurfaceMap? otherMap = null, Ultima2SurfaceMap? settlement = null,
        Ultima2TradeState? trade = null, int armour = 0, int keys = 0, int[]? items = null, Ultima2CombatState combat = default,
        Ultima2SpaceRules? spaceRules = null, Action<Ultima2TurnEvent>? report = null) =>
        new(2, x, y, hitPoints, food, armour, items ?? new int[16], 0, doorIndex, ticks, doorGround,
            (era, area) => area == Ultima2EarthArea.Surface
                ? era == 2 ? map : otherMap ?? throw new InvalidOperationException()
                : new((byte[])settlement!.Cells.Clone(), (Ultima2SurfaceActor[])settlement.Actors.Clone()),
            Enumerable.Repeat(new[] { (10, 10), (21, 20), (30, 30), (40, 40) }, 5).ToArray(), random ?? (() => 255), trade,
            keys: keys, combat: combat, spaceRules: spaceRules, report: report);
}
