using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

public sealed class Ultima2InteriorTests
{
    [Fact]
    public void TheAutomapShowsTheLitCorridorAndASecretDoorAsAWall()
    {
        var map = InteriorMap();
        map.SetCell(0, 7, 5, 0x50);             // A ladder up over a chest.
        map.SetCell(0, 6, 4, 0xC0);             // A door on the left.
        map.SetCell(0, 6, 6, 0xA0);             // A wall that gives way on the right.
        map.SetCell(0, 9, 5, 0xE0);             // Another one ahead.
        var live = Start(map, combat: new(0x60, 0x60, 0, 0, 1, 0));
        var seen = new Automap("test");
        live.Observe(seen, Ultima2Sight.Dos);
        Assert.Equal((20, 20), (seen.Position!.X, seen.Position.Y));
        Assert.False(seen.Position.Place.IsDungeon);
        // The view of 20 by 10 cells, and nothing beside it.
        Assert.Equal(200, Enumerable.Range(0, 64 * 64).Count(cell => seen[seen.Position.Place, cell % 64, cell / 64] is not null));

        live.Step(Ultima2SurfaceCommand.Enter);
        live.Observe(seen, Ultima2Sight.Dos);
        var place = seen.Position!.Place;
        Assert.Equal((1, 1), (place.Level, seen.Position.Facing));
        Assert.Equal(1, Enumerable.Range(0, 256).Count(cell => seen[place, cell % 16, cell / 16] is not null));
        Assert.Equal(Ultima2SurfaceResult.TorchLit, live.Step(Ultima2SurfaceCommand.Ignite));
        live.Observe(seen, Ultima2Sight.Dos);
        AutomapCell At(int x, int y) => (AutomapCell)(seen[place, x, y] ?? 0);
        Assert.Equal(AutomapCell.Floor | AutomapCell.LadderUp, At(7, 5));
        Assert.Equal((AutomapCell.Door, AutomapCell.Wall, AutomapCell.Wall, AutomapCell.None), (At(6, 4), At(6, 6), At(9, 5), At(10, 5)));
        Assert.Equal((AutomapCell.Floor, AutomapCell.None), (At(8, 4), At(9, 4)));
    }

    [Fact]
    public void NegateFreezesMonstersOutsideTheNeighboringSquaresAndOnOtherFloors()
    {
        var map = InteriorMap();
        var items = new int[16];
        items[5] = 1;
        items[13] = 1;
        var live = Start(map, items: items);
        live.Step(Ultima2SurfaceCommand.Enter);
        map.Actors[1] = new(9, 5, 16, 1, 0);
        map.SetCell(0, 9, 5, 1);
        map.Actors[2] = new(6, 5, 16, 1, 1);
        map.SetCell(1, 6, 5, 1);
        Assert.Equal(Ultima2SurfaceResult.Negated, live.Step(Ultima2SurfaceCommand.Negate));
        Assert.Equal(19, live.NegateTurns);
        Assert.Equal((byte)9, map.Actors[1].X);
        Assert.Equal((byte)6, map.Actors[2].X);
        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.View));
        Assert.Equal(1, live.Items[5]);
        Assert.Equal(18, live.NegateTurns);
        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.Quit));
        Assert.Equal(Ultima2SurfaceResult.AwaitingSharedInput, live.Step(Ultima2SurfaceCommand.Ztatus));
        var food = live.Food;
        live.Step(Ultima2SurfaceCommand.Pass);
        Assert.Equal(food, live.Food);
        live.PressSharedKey(' ');
        Assert.Equal(food - 10, live.Food);
    }

    [Theory]
    [InlineData(false, Ultima2SurfaceCommand.Descend, Ultima2SurfaceCommand.Climb)]
    [InlineData(true, Ultima2SurfaceCommand.Climb, Ultima2SurfaceCommand.Descend)]
    public void EntryLaddersAndExitPreserveExterior(bool tower, Ultima2SurfaceCommand deeper, Ultima2SurfaceCommand shallower)
    {
        var map = InteriorMap();
        map.SetCell(0, 5, 5, 0x30);
        map.SetCell(1, 5, 5, 0x30);
        var live = Start(map, tower: tower);
        Assert.Equal(Ultima2SurfaceResult.Entered, live.Step(Ultima2SurfaceCommand.Enter));
        Assert.Equal(tower ? Ultima2EarthArea.Tower : Ultima2EarthArea.Dungeon, live.Area);
        Assert.Equal(new Ultima2InteriorState(0, Ultima2InteriorDirection.East, 0), live.Interior);
        Assert.Equal((5, 5, 39_990), (live.X, live.Y, live.Food));
        Assert.False(live.CanSave);
        Assert.Equal(Ultima2SurfaceResult.ChangedFloor, live.Step(deeper));
        Assert.Equal(new Ultima2InteriorState(1, Ultima2InteriorDirection.East, 0), live.Interior);
        Assert.Equal(Ultima2SurfaceResult.ChangedFloor, live.Step(shallower));
        Assert.Equal(Ultima2SurfaceResult.Left, live.Step(shallower));
        Assert.Null(live.Interior);
        Assert.Equal((20, 20, 39_970), (live.X, live.Y, live.Food));
        Assert.True(live.CanSave);
    }

    [Theory]
    [InlineData(0x00, true, true)]
    [InlineData(0x40, true, true)]
    [InlineData(0x80, false, false)]
    [InlineData(0xC0, true, false)]
    [InlineData(0xE0, true, false)]
    [InlineData(0x08, false, false)]
    [InlineData(0x01, false, false)]
    public void AdvanceAndRetreatUseDifferentWallTests(byte cell, bool advance, bool retreat)
    {
        var map = InteriorMap();
        map.SetCell(0, 6, 5, cell);
        map.SetCell(0, 4, 5, cell);
        var live = Start(map);
        live.Step(Ultima2SurfaceCommand.Enter);
        Assert.Equal(retreat ? Ultima2SurfaceResult.Moved : Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.South));
        if (retreat)
            Assert.Equal(Ultima2SurfaceResult.Moved, live.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(advance ? Ultima2SurfaceResult.Moved : Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(advance ? 6 : 5, live.X);
        live.Step(Ultima2SurfaceCommand.East);
        Assert.Equal(Ultima2InteriorDirection.South, live.Interior!.Value.Facing);
        live.Step(Ultima2SurfaceCommand.West);
        Assert.Equal(Ultima2InteriorDirection.East, live.Interior!.Value.Facing);
    }

    [Fact]
    public void FloorFifteenChestSuppliesFuelAndPhysicalLadderStaysInBounds()
    {
        var map = InteriorMap();
        for (var floor = 0; floor < 15; floor++)
            map.SetCell(floor, 5, 5, 0x20);
        map.SetCell(15, 5, 5, 0x20);
        map.SetCell(15, 6, 5, 0x40);
        var live = Start(map);
        live.Step(Ultima2SurfaceCommand.Enter);
        for (var i = 0; i < 15; i++)
            Assert.Equal(Ultima2SurfaceResult.ChangedFloor, live.Step(Ultima2SurfaceCommand.Descend));
        Assert.Equal(Ultima2SurfaceResult.Blocked, live.Step(Ultima2SurfaceCommand.Descend));
        live.Step(Ultima2SurfaceCommand.North);
        Assert.Equal(Ultima2SurfaceResult.GotTriLithium, live.Step(Ultima2SurfaceCommand.Get));
        Assert.Equal(1, live.Items[15]);
        Assert.Equal(Ultima2SurfaceResult.NothingToGet, live.Step(Ultima2SurfaceCommand.Get));
    }

    [Fact]
    public void LightAndSpellSelectionUseCompletedTurnsAndInventory()
    {
        var map = InteriorMap();
        var trade = new Ultima2TradeState(0, 1, 0, 0);
        trade.Spells[0] = 2;
        var items = new int[16];
        items[1] = 1;
        var cues = new List<Ultima2SoundCue>();
        var live = Start(map, trade: trade, items: items, combat: new(0x60, 0x60, 0, 0, 1, 0), sound: cues.Add);
        live.Step(Ultima2SurfaceCommand.Enter);
        Assert.Equal(Ultima2SurfaceResult.TorchLit, live.Step(Ultima2SurfaceCommand.Ignite));
        Assert.Equal(149, live.Interior!.Value.LightTurns);
        Assert.Equal(0, live.Torches);
        Assert.Equal(Ultima2SurfaceResult.AwaitingEquipmentInput, live.Step(Ultima2SurfaceCommand.Magic));
        Assert.Equal(149, live.Interior!.Value.LightTurns);
        Assert.Equal(Ultima2SurfaceResult.SpellReady, live.PressEquipmentKey('1'));
        Assert.Equal(148, live.Interior!.Value.LightTurns);
        Assert.Equal(Ultima2SurfaceResult.SpellCast, live.Step(Ultima2SurfaceCommand.Cast));
        Assert.Equal(149, live.Interior!.Value.LightTurns);
        Assert.Equal(1, trade.Spells[0]);
        Assert.Equal(1, live.Spell);
        Assert.Equal(new[] { Ultima2SoundCue.Cast }, cues);
    }

    [Fact]
    public void AdvanceTrapConsumesToolsAndExtinguishesLight()
    {
        var map = InteriorMap();
        map.SetCell(0, 5, 5, 0x20);
        var trap = false;
        var random = () => trap ? (byte)0 : (byte)255;
        var cues = new List<Ultima2SoundCue>();
        var live = Start(map, random: random, combat: new(0, 0, 0, 0, 1, 1), sound: cues.Add);
        live.Step(Ultima2SurfaceCommand.Enter);
        live.Step(Ultima2SurfaceCommand.Descend);
        live.Step(Ultima2SurfaceCommand.Ignite);
        trap = true;
        Assert.Equal(Ultima2SurfaceResult.TrapEscaped, live.Step(Ultima2SurfaceCommand.North));
        Assert.Equal(0, live.Tools);
        Assert.Equal(0, live.Interior!.Value.LightTurns);
        Assert.Equal(new[] { Ultima2SoundCue.Trap, Ultima2SoundCue.Damage, Ultima2SoundCue.Damage,
            Ultima2SoundCue.Damage, Ultima2SoundCue.Damage }, cues.Take(5));
    }

    [Fact]
    public void AttackUsesFacingAndClearsMonsterBitsWithoutRemovingLadder()
    {
        var map = InteriorMap();
        map.Actors[1] = new(6, 5, 20, 1, 0);
        map.SetCell(0, 6, 5, 0x11);
        var rolls = new Queue<byte>();
        var cues = new List<Ultima2SoundCue>();
        var live = Start(map, random: () => rolls.TryDequeue(out var roll) ? roll : (byte)255,
            combat: new(0x60, 0x60, 2, 0, 0, 0), sound: cues.Add);
        live.Step(Ultima2SurfaceCommand.Enter);
        cues.Clear();
        rolls.Enqueue(0);
        rolls.Enqueue(0);
        rolls.Enqueue(0);
        Assert.Equal(Ultima2SurfaceResult.ActorKilled, live.Step(Ultima2SurfaceCommand.Attack));
        Assert.Equal(0x10, map.Cell(0, 6, 5));
        Assert.Equal(0, map.Actors[1].Monster);
        Assert.Equal(1, live.Trade.Gold);
        Assert.Equal(new[] { Ultima2SoundCue.Attack, Ultima2SoundCue.Impact }, cues);
    }

    [Fact]
    public void LadderMagicUsesTheDestinationCellBehindThePlayer()
    {
        var map = InteriorMap();
        map.SetCell(1, 4, 5, 0x10);
        var trade = new Ultima2TradeState(0, 1, 0, 0);
        trade.Spells[1] = 2;
        var items = new int[16];
        items[2] = 1;
        var live = Start(map, trade: trade, items: items);
        live.Step(Ultima2SurfaceCommand.Enter);
        live.Step(Ultima2SurfaceCommand.Magic);
        live.PressEquipmentKey('2');
        Assert.Equal(Ultima2SurfaceResult.SpellFailed, live.Step(Ultima2SurfaceCommand.Cast));
        Assert.Equal(0, live.Interior!.Value.Floor);
        Assert.Equal(1, trade.Spells[1]);
        map.SetCell(1, 4, 5, 0);
        map.SetCell(1, 5, 5, 0x20);
        Assert.Equal(Ultima2SurfaceResult.ChangedFloor, live.Step(Ultima2SurfaceCommand.Cast));
        Assert.Equal((5, 5, 1), (live.X, live.Y, live.Interior!.Value.Floor));
        Assert.Equal(0, trade.Spells[1]);
    }

    [Theory]
    [InlineData(0, 1, false)]
    [InlineData(1, 1, true)]
    [InlineData(2, 1, true)]
    [InlineData(3, 1, false)]
    [InlineData(1, 4, true)]
    [InlineData(2, 4, false)]
    [InlineData(1, 7, false)]
    [InlineData(2, 7, true)]
    public void CastingChecksLocationAndProfessionBeforeConsumingStock(int profession, int spell, bool permitted)
    {
        var map = InteriorMap();
        var trade = new Ultima2TradeState(0, profession, 0, 0);
        trade.Spells[spell - 1] = 2;
        var items = new int[16];
        items[1] = 1;
        var live = Start(map, trade: trade, items: items);
        live.Step(Ultima2SurfaceCommand.Magic);
        live.PressEquipmentKey((char)('0' + spell));
        Assert.Equal(Ultima2SurfaceResult.SpellFailed, live.Step(Ultima2SurfaceCommand.Cast));
        Assert.Equal(2, trade.Spells[spell - 1]);
        live.Step(Ultima2SurfaceCommand.Enter);
        live.Step(Ultima2SurfaceCommand.Cast);
        Assert.Equal(permitted ? 1 : 2, trade.Spells[spell - 1]);
    }

    [Theory]
    [InlineData(1, 0x07, 0x08)]
    [InlineData(2, 0x15, 0x16)]
    [InlineData(3, 0x23, 0x24)]
    [InlineData(4, 0x31, 0x32)]
    [InlineData(5, 0x39, 0x40)]
    [InlineData(6, 0x47, 0x48)]
    [InlineData(7, 0x55, 0x56)]
    [InlineData(8, 0x63, 0x64)]
    [InlineData(9, 0x71, 0x72)]
    public void CastingRequiresDecimalWisdomBeforeConsumingStock(int spell, byte belowMinimum, byte minimum)
    {
        foreach (var wisdom in new[] { belowMinimum, minimum })
        {
            var trade = new Ultima2TradeState(0, spell < 7 ? 1 : 2, 0, 0);
            trade.Spells[spell - 1] = 1;
            var items = new int[16];
            items[1] = 1;
            var live = Start(InteriorMap(), trade: trade, items: items, packedWisdom: wisdom);
            live.Step(Ultima2SurfaceCommand.Enter);
            live.Step(Ultima2SurfaceCommand.Magic);
            live.PressEquipmentKey((char)('0' + spell));
            var result = live.Step(Ultima2SurfaceCommand.Cast);
            if (wisdom == belowMinimum)
                Assert.Equal(Ultima2SurfaceResult.SpellFailed, result);
            Assert.Equal(wisdom == minimum ? 0 : 1, trade.Spells[spell - 1]);
        }
    }

    [Theory]
    [InlineData(0, 31)]
    [InlineData(100, 33)]
    [InlineData(1500, 73)]
    [InlineData(4900, 177)]
    [InlineData(8000, 32)]
    [InlineData(9900, 82)]
    public void MagicMissileUsesTheOriginalPackedExperienceDamage(int experience, int damage)
    {
        var map = InteriorMap();
        map.SetCell(0, 6, 5, 1);
        map.Actors[1] = new(6, 5, 255, 1, 0);
        var trade = new Ultima2TradeState(0, 2, 0, 0);
        trade.Spells[6] = 1;
        var items = new int[16];
        items[1] = 1;
        var live = Start(map, trade: trade, items: items, combat: new(0, 0, 0, experience, 0, 0));
        live.Step(Ultima2SurfaceCommand.Enter);
        live.Step(Ultima2SurfaceCommand.Magic);
        live.PressEquipmentKey('7');
        Assert.Equal(Ultima2SurfaceResult.AttackHit, live.Step(Ultima2SurfaceCommand.Cast));
        Assert.Equal(255 - damage, map.Actors[1].HitPoints);
    }

    [Fact]
    public void InteriorDamageRetainsNonDecimalHealthDigits()
    {
        var map = InteriorMap();
        map.SetCell(0, 5, 5, 0x20);
        map.SetCell(1, 6, 5, 1);
        map.Actors[31] = new(6, 5, 25, 1, 1);
        var rolls = new Queue<byte>();
        var live = Start(map, random: () => rolls.TryDequeue(out var roll) ? roll : (byte)255);
        live.Step(Ultima2SurfaceCommand.Enter);
        // Thirty vacant slots try the walled border, then the adjacent actor hits.
        foreach (var roll in Enumerable.Repeat((byte)255, 60).Concat(new byte[] { 0, 0, 80, 0x77 }))
            rolls.Enqueue(roll);
        live.Step(Ultima2SurfaceCommand.Descend);
        Assert.Equal(0x031F, live.PackedHealth);
        Assert.Equal(325, live.HitPoints);
    }

    [Theory]
    [InlineData(0x55, 2, 0, 82, false)]
    [InlineData(0x55, 2, 0, 83, true)]
    [InlineData(0x55, 2, 1, 81, false)]
    [InlineData(0x55, 2, 1, 82, true)]
    [InlineData(0x99, 6, 1, 135, false)]
    [InlineData(0x99, 6, 1, 136, true)]
    public void InteriorDefenceUsesDecimalStaminaArmourAndDepth(byte packedStamina, int armour, int floor,
        int defenceRoll, bool hit)
    {
        var map = InteriorMap();
        map.SetCell(0, 5, 5, 0x20);
        var rolls = new Queue<byte>();
        var live = Start(map, random: () => rolls.TryDequeue(out var roll) ? roll : (byte)255,
            packedStamina: packedStamina, armour: armour);
        live.Step(Ultima2SurfaceCommand.Enter);
        if (floor == 1)
            live.Step(Ultima2SurfaceCommand.Descend);
        map.SetCell(floor, 6, 5, 1);
        map.Actors[31] = new(6, 5, 25, 1, (byte)floor);
        foreach (var roll in Enumerable.Repeat((byte)255, 60))
            rolls.Enqueue(roll);
        rolls.Enqueue(255);
        rolls.Enqueue((byte)((defenceRoll - 1) >> 7));
        rolls.Enqueue((byte)((defenceRoll - 1) << 1));
        if (hit)
            rolls.Enqueue(0x10);
        live.Step(Ultima2SurfaceCommand.Pass);
        Assert.Equal(hit ? 390 - 4 * floor : 400, live.HitPoints);
        Assert.Empty(rolls);
    }

    private static Ultima2InteriorMap InteriorMap()
    {
        var map = new Ultima2InteriorMap(new byte[4096], Enumerable.Repeat(new Ultima2InteriorActor(0, 0, 0, 0, 0), 32).ToArray());
        for (var floor = 0; floor < 16; floor++)
        {
            for (var i = 0; i < 16; i++)
            {
                map.SetCell(floor, i, 0, 0x80);
                map.SetCell(floor, 0, i, 0x80);
                map.SetCell(floor, i, 15, 0x80);
                map.SetCell(floor, 15, i, 0x80);
            }
        }
        return map;
    }

    private static Ultima2Surface Start(Ultima2InteriorMap map, bool tower = false, Func<byte>? random = null,
        Ultima2TradeState? trade = null, int[]? items = null, Ultima2CombatState combat = default,
        byte packedWisdom = 0x99, byte packedStamina = 0, int armour = 0, Action<Ultima2SoundCue>? sound = null)
    {
        var surface = new Ultima2SurfaceMap(Enumerable.Repeat((byte)8, 4096).ToArray(),
            Enumerable.Repeat(new Ultima2SurfaceActor(0, 0, 0, 0, 0, 0, 0, 0), 32).ToArray());
        surface.SetCell(20, 20, tower ? (byte)0x1C : (byte)0x24);
        return new(2, 20, 20, 400, 40_000, armour, items ?? new int[16], 0, 0, 0, 8,
            (_, _) => surface, Enumerable.Repeat(new[] { (0, 0), (1, 0), (2, 0), (3, 0) }, 5).ToArray(),
            random ?? (() => 255), trade, combat: combat, packedWisdom: packedWisdom, packedStamina: packedStamina,
            loadInterior: (_, _, _) => map, sound: sound);
    }
}
