namespace OpenSosaria.Data.Tests;

public class Ultima1IigsSequencesTests
{
    [Theory]
    [InlineData(0, Ultima1IigsPlate.Publisher)]
    [InlineData(179, Ultima1IigsPlate.Publisher)]
    [InlineData(180, Ultima1IigsPlate.Association)]
    [InlineData(359, Ultima1IigsPlate.Association)]
    [InlineData(360, Ultima1IigsPlate.Title)]
    [InlineData(779, Ultima1IigsPlate.Title)]
    [InlineData(780, Ultima1IigsPlate.Credits)]
    [InlineData(1379, Ultima1IigsPlate.Credits)]
    [InlineData(1380, Ultima1IigsPlate.Publisher)]
    [InlineData(1560, Ultima1IigsPlate.Association)]
    public void StartupPlatesCycleOnTheirOwnTimes(long tick, Ultima1IigsPlate plate)
    {
        Assert.Equal(plate, Ultima1IigsStartup.PlateAt(tick));
    }

    [Theory]
    [InlineData(180, Ultima1IigsPlate.Title)]
    [InlineData(600, Ultima1IigsPlate.Credits)]
    [InlineData(1200, Ultima1IigsPlate.Publisher)]
    public void APackWithoutTheAssociationPlateSkipsIt(long tick, Ultima1IigsPlate plate)
    {
        Assert.Equal(plate, Ultima1IigsStartup.PlateAt(tick, hasAssociation: false));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(179, 0)]
    [InlineData(189, 0)]
    [InlineData(190, 1)]
    [InlineData(339, 15)]
    [InlineData(340, 16)]
    [InlineData(100_000, 16)]
    public void TheEndingFadesInSixteenStepsOfTenTicksAfterThreeSeconds(long tick, int step)
    {
        Assert.Equal(step, Ultima1IigsEnding.StepAt(tick));
    }

    [Fact]
    public void FadeStepsRoundEachFourBitComponentDown()
    {
        uint[] from = [0xff_00_88];
        uint[] to = [0x00_ff_33];
        Assert.Equal(from, Ultima1IigsEnding.Blend(from, to, 0));
        Assert.Equal(to, Ultima1IigsEnding.Blend(from, to, 16));
        // Red 15 -> 0: 15 + floor(-15 / 16) = 14. Green 0 -> 15: 0 + floor(15 / 16) = 0.
        // Blue 8 -> 3: 8 + floor(-5 / 16) = 7.
        Assert.Equal([0xee_00_77u], Ultima1IigsEnding.Blend(from, to, 1));
        // Step 8: red 15 + floor(-120 / 16) = 7, green 7, blue 8 + floor(-40 / 16) = 5.
        Assert.Equal([0x77_77_55u], Ultima1IigsEnding.Blend(from, to, 8));
    }

    [Fact]
    public void DifferenceFramesAccumulateByExclusiveOr()
    {
        const int cell = Ultima1IigsTiles.FlightCellWidth * Ultima1IigsTiles.FlightCellHeight;
        var pixels = new byte[cell * Ultima1IigsTiles.FlightSpriteCount];
        pixels[10 * cell] = 5;
        pixels[35 * cell] = 3;
        pixels[36 * cell] = 3;
        pixels[36 * cell + 1] = 9;
        var sheet = new Ultima1IigsSpriteSheet(new(Ultima1IigsTiles.FlightCellWidth, Ultima1IigsTiles.FlightCellHeight,
            Ultima1IigsTiles.FlightSpriteCount, pixels), Enumerable.Repeat((18, 16), Ultima1IigsTiles.FlightSpriteCount).ToArray());

        var frames = Ultima1IigsFlightAnimation.Accumulate(sheet, 10, 35, 2);

        Assert.Equal(3, frames.Frames);
        var result = frames.Pixels.Span;
        Assert.Equal([5, 0], result[..2].ToArray());
        Assert.Equal([6, 0], result.Slice(cell, 2).ToArray());
        Assert.Equal([5, 9], result.Slice(2 * cell, 2).ToArray());
    }

    [Theory]
    [InlineData(100, 0, 148)]
    [InlineData(100, 90, 148)]
    [InlineData(100, 148, 196)]
    [InlineData(100, 130, 178)]
    public void AThrustShowsEightSixTickRedrawsOfFlameOnTopOfThoseStillOwed(long tick, long previousEnd, long end)
    {
        Assert.Equal(end, Ultima1IigsFlightAnimation.FlameEnd(tick, previousEnd));
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(10, 1, false)]
    [InlineData(20, 2, true)]
    [InlineData(59, 5, false)]
    [InlineData(60, 0, true)]
    public void TheStarPulsesEveryTenTicksAndTheStationBlinksEveryTwenty(long tick, int phase, bool lit)
    {
        Assert.Equal(phase, Ultima1IigsFlightAnimation.StarPhase(tick));
        Assert.Equal(lit, Ultima1IigsFlightAnimation.StationLit(tick));
    }
}
