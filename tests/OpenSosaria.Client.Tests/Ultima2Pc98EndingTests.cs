using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>The PC-9801 ending's order and pace (docs/re/ultima2/pc98-ending.md).</summary>
public sealed class Ultima2Pc98EndingTests
{
    private static readonly TimeSpan Frame = TimeSpan.FromSeconds(1 / 60.0);

    private static Ultima2Pc98EndingSequence At(Ultima2Pc98EndingStep step)
    {
        var ending = new Ultima2Pc98EndingSequence(new Random(1));
        for (var frame = 0; ending.Step != step; frame++)
        {
            Assert.True(frame < 1000);
            ending.Acknowledge();
            ending.Advance(Frame);
        }
        return ending;
    }

    [Fact]
    public void MessageWaitsForItsKeyAndNothingElseReadsOne()
    {
        var ending = new Ultima2Pc98EndingSequence(new Random(1));
        Assert.Equal(Ultima2Pc98EndingStep.Tremor, ending.Step);
        Assert.False(ending.Acknowledge());

        Assert.True(ending.Advance(Ultima2Pc98EndingSequence.TremorTime));
        Assert.Equal(Ultima2Pc98EndingStep.Message, ending.Step);
        Assert.False(ending.Advance(TimeSpan.FromHours(1)));
        Assert.Equal(Ultima2Pc98EndingStep.Message, ending.Step);

        Assert.True(ending.Acknowledge());
        Assert.False(ending.Acknowledge());
        Assert.False(ending.Advance(TimeSpan.Zero));
        Assert.Equal(Ultima2Pc98EndingStep.MapRestore, ending.Step);
        Assert.Equal(0, ending.BlackCells.Length);
    }

    [Fact]
    public void EverySquareGoesBlackOnceAndStaysBlackWhileTheEndingLoads()
    {
        var ending = At(Ultima2Pc98EndingStep.Collapse);
        Assert.InRange(ending.BlackCells.Length, 1, 2);
        ending.Advance(Ultima2Pc98EndingSequence.CellTime * 50);
        Assert.InRange(ending.BlackCells.Length, 51, 52);

        ending.Advance(Ultima2Pc98EndingSequence.CellTime * 120);
        ending.Advance(Ultima2Pc98EndingSequence.CellTime * 2);
        Assert.Equal(Ultima2Pc98EndingStep.Loading, ending.Step);
        var cells = ending.BlackCells.ToArray();
        Assert.Equal(Enumerable.Range(0, 171), cells.Order());
        Assert.NotEqual(Enumerable.Range(0, 171), cells);
    }

    [Fact]
    public void WithSoundOffTheTremorAndTheCollapseKeepToTimerCounts()
    {
        var count = Ultima2Pc98Effects.WaitCount;
        Assert.InRange(Ultima2Pc98EndingSequence.MutedTremorTime - 30 * count, TimeSpan.Zero, TimeSpan.FromMilliseconds(25));
        Assert.InRange(Ultima2Pc98EndingSequence.MutedCellTime - count, TimeSpan.Zero, TimeSpan.FromMilliseconds(1));

        var ending = new Ultima2Pc98EndingSequence(new Random(1), muted: true);
        Assert.False(ending.Advance(Ultima2Pc98EndingSequence.MutedTremorTime - Frame));
        ending.Advance(Frame);
        Assert.True(ending.Acknowledge());
        ending.Advance(Ultima2Pc98EndingSequence.MapRestoreTime);
        ending.Advance(Ultima2Pc98EndingSequence.MutedCellTime * 170);
        Assert.Equal(Ultima2Pc98EndingStep.Collapse, ending.Step);
        ending.Advance(Ultima2Pc98EndingSequence.MutedCellTime);
        Assert.Equal(Ultima2Pc98EndingStep.Loading, ending.Step);
    }

    [Fact]
    public void FirstPictureLoadsItsPlanesInOrder()
    {
        var ending = At(Ultima2Pc98EndingStep.Reveal);
        int blue = 0, red = 0, green = 0;
        while (ending.Step == Ultima2Pc98EndingStep.Reveal)
        {
            Assert.InRange(ending.RevealedRows(0), blue, 400);
            Assert.InRange(ending.RevealedRows(1), red, 400);
            Assert.InRange(ending.RevealedRows(2), green, 400);
            (blue, red, green) = (ending.RevealedRows(0), ending.RevealedRows(1), ending.RevealedRows(2));
            Assert.True(red == 0 || blue == 400);
            Assert.True(green == 0 || red == 400);
            ending.Advance(TimeSpan.FromMilliseconds(5));
        }
        Assert.Equal(Ultima2Pc98EndingStep.Pages, ending.Step);
        Assert.All([0, 1, 2], plane => Assert.Equal(400, ending.RevealedRows(plane)));
    }

    [Fact]
    public void RevealMasksEachColourPlaneByItsOwnRow()
    {
        var picture = Enumerable.Repeat((byte)7, 640 * 400).ToArray();
        var pixels = Ultima2Pc98Canvas.Reveal(picture, 400, 2, 1);
        Assert.Equal(7, pixels[639]);
        Assert.Equal(3, pixels[640]);
        Assert.Equal(1, pixels[2 * 640]);
        Assert.Equal(1, pixels[^1]);
    }

    [Fact]
    public void PagesHoldInTurnAndTheLastStaysForGood()
    {
        var ending = At(Ultima2Pc98EndingStep.Pages);
        Assert.Equal(0, ending.Page);
        Assert.False(ending.Advance(TimeSpan.FromSeconds(23.5)));
        Assert.True(ending.Advance(TimeSpan.FromSeconds(0.2)));
        Assert.Equal(1, ending.Page);

        // The five pages after the fifth picture need no disk read, so each lasts just the hold.
        ending.Advance(TimeSpan.FromSeconds(23.6 * 3));
        Assert.Equal(4, ending.Page);
        for (var page = 5; page < Ultima2Pc98EndingSequence.PageCount; page++)
        {
            Assert.True(ending.Advance(TimeSpan.FromSeconds(22.04)));
            Assert.Equal(page, ending.Page);
        }
        Assert.False(ending.Advance(TimeSpan.FromDays(1)));
        Assert.Equal(Ultima2Pc98EndingSequence.PageCount - 1, ending.Page);
    }
}
