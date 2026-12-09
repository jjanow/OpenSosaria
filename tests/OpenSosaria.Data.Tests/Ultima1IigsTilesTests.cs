using OpenSosaria.Core;

namespace OpenSosaria.Data.Tests;

public class Ultima1IigsTilesTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 4)]
    [InlineData(5, 4)]
    [InlineData(6, 5)]
    [InlineData(7, 6)]
    [InlineData(8, 6)]
    [InlineData(9, 7)]
    [InlineData(10, 8)]
    [InlineData(14, 12)]
    [InlineData(15, 12)]
    [InlineData(18, 15)]
    [InlineData(19, 16)]
    [InlineData(50, 47)]
    [InlineData(51, -1)]
    [InlineData(-1, -1)]
    public void SurfaceFramesCollapseTheDosAnimationFrames(int dosFrame, int tile)
    {
        Assert.Equal(tile, Ultima1IigsTiles.SurfaceTile(dosFrame));
    }

    [Fact]
    public void TerrainAndHiddenWoodsCreaturesAreOpaqueAndOthersAreMasked()
    {
        Assert.All(Enumerable.Range(0, 8), tile => Assert.False(Ultima1IigsTiles.IsMasked(tile)));
        Assert.All([28, 29, 32, 33], tile => Assert.False(Ultima1IigsTiles.IsMasked(tile)));
        Assert.All([8, 15, 16, 27, 30, 31, 34, 45, 46, 47], tile => Assert.True(Ultima1IigsTiles.IsMasked(tile)));
        Assert.True(Ultima1IigsTiles.IsCreature(16));
        Assert.True(Ultima1IigsTiles.IsCreature(45));
        Assert.False(Ultima1IigsTiles.IsCreature(46));
    }

    [Fact]
    public void WaterScrollsEveryTwentyTicksAndFlagsWaveEveryTen()
    {
        Assert.Equal(0, Ultima1IigsTiles.AnimatedFrame(0, 19));
        Assert.Equal(Ultima1IigsTiles.FirstWaterPhase, Ultima1IigsTiles.AnimatedFrame(0, 20));
        Assert.Equal(Ultima1IigsTiles.FirstWaterPhase + 14, Ultima1IigsTiles.AnimatedFrame(0, 15 * 20));
        Assert.Equal(0, Ultima1IigsTiles.AnimatedFrame(0, 16 * 20));
        Assert.Equal(4, Ultima1IigsTiles.AnimatedFrame(4, 9));
        Assert.Equal(Ultima1IigsTiles.FirstWavingFlag, Ultima1IigsTiles.AnimatedFrame(4, 10));
        Assert.Equal(Ultima1IigsTiles.FirstWavingFlag + 1, Ultima1IigsTiles.AnimatedFrame(6, 10));
        Assert.Equal(Ultima1IigsTiles.FirstWavingFlag + 2, Ultima1IigsTiles.AnimatedFrame(12, 10));
        Assert.Equal(5, Ultima1IigsTiles.AnimatedFrame(5, 10));
        Assert.Equal(Ultima1IigsTiles.SurfaceFrameCount, Ultima1IigsTiles.FirstWavingFlag + 3);
    }

    [Theory]
    [InlineData(0, 192)]
    [InlineData(1, 224)]
    [InlineData(2, 128)]
    [InlineData(9, 152)]
    [InlineData(10, 152)]
    [InlineData(17, 47)]
    [InlineData(18, 123)]
    [InlineData(19, 92)]
    [InlineData(20, 30)]
    [InlineData(21, 95)]
    [InlineData(22, 95)]
    [InlineData(23, 155)]
    [InlineData(24, 193)]
    [InlineData(49, 218)]
    [InlineData(50, 95)]
    [InlineData(51, -1)]
    public void SettlementFramesUseTheTerrainBankAndTheResidentCells(int dosFrame, int cell)
    {
        Assert.Equal(cell, Ultima1IigsTiles.SettlementCell(dosFrame));
    }

    [Theory]
    [InlineData(Ultima1SpaceShip.Shuttle, Ultima1SpaceHeading.Up, false, 11)]
    [InlineData(Ultima1SpaceShip.Shuttle, Ultima1SpaceHeading.Left, true, 18)]
    [InlineData(Ultima1SpaceShip.SmallFighter, Ultima1SpaceHeading.Down, false, 21)]
    [InlineData(Ultima1SpaceShip.LargeFighter, Ultima1SpaceHeading.Right, false, 28)]
    [InlineData(Ultima1SpaceShip.LargeFighter, Ultima1SpaceHeading.Left, false, 30)]
    public void FlightShipsUseTheVehicleGroupHeadingAndThrustFrames(Ultima1SpaceShip ship,
        Ultima1SpaceHeading heading, bool thrust, int sprite)
    {
        Assert.Equal(sprite, Ultima1IigsFlight.Ship(ship, heading, thrust));
    }

    [Fact]
    public void CockpitTargetsGrowWithTheApproachStep()
    {
        Assert.Equal(1, Ultima1IigsFlight.Target(0));
        Assert.Equal(7, Ultima1IigsFlight.Target(6));
        Assert.Equal(7, Ultima1IigsFlight.Target(9));
        Assert.Equal((8, 9, 10), (Ultima1IigsFlight.Planet, Ultima1IigsFlight.Station, Ultima1IigsFlight.Star));
    }
}
