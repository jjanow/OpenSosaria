using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima1DosScreenFrame;

namespace OpenSosaria.Data.Tests;

public sealed class Ultima1DosScreenFrameTests
{
    private static readonly byte[] Frame = Compose();

    private static byte At(int x, int y) => Frame[y * ScreenWidth + x];

    [Fact]
    public void ViewAreaStaysBlackInsideAWhiteEdgeOnePixelOut()
    {
        for (var y = View.Top; y <= View.Bottom; y++)
            for (var x = View.Left; x <= View.Right; x++)
                Assert.Equal(Black, At(x, y));
        for (var x = View.Left; x <= View.Right; x++)
        {
            Assert.Equal(EdgeColor, At(x, View.Top - 1));
            Assert.Equal(EdgeColor, At(x, View.Bottom + 1));
        }
        for (var y = View.Top; y <= View.Bottom; y++)
        {
            Assert.Equal(EdgeColor, At(View.Left - 1, y));
            Assert.Equal(EdgeColor, At(View.Right + 1, y));
        }
    }

    [Fact]
    public void FrameIsBlueAroundTheEdgeWithAWhiteLastRow()
    {
        Assert.Equal(FrameColor, At(160, 3));
        Assert.Equal(FrameColor, At(3, 80));
        Assert.Equal(FrameColor, At(316, 80));
        Assert.Equal(FrameColor, At(160, 155));
        // GEN leaves the row-7 corner pixels blue and draws its last line across the whole width.
        Assert.Equal(FrameColor, At(7, 7));
        Assert.Equal(FrameColor, At(312, 7));
        for (var x = 0; x < ScreenWidth; x++)
            Assert.Equal(EdgeColor, At(x, Height - 1));
    }

    [Theory]
    // Rows 0–6 of the corners as captured in DOSBox-X: the first blue pixel of each row from the edge.
    [InlineData(0, 6)]
    [InlineData(1, 4)]
    [InlineData(2, 3)]
    [InlineData(3, 2)]
    [InlineData(4, 1)]
    [InlineData(5, 1)]
    [InlineData(6, 0)]
    public void TopCornersAreRoundedSymmetrically(int row, int firstBlue)
    {
        for (var x = 0; x < firstBlue; x++)
        {
            Assert.Equal(Black, At(x, row));
            Assert.Equal(Black, At(ScreenWidth - 1 - x, row));
        }
        Assert.Equal(FrameColor, At(firstBlue, row));
        Assert.Equal(FrameColor, At(ScreenWidth - 1 - firstBlue, row));
    }

    [Fact]
    public void OpeningTabSlantsMatchTheLevelTabCapture()
    {
        var strokes = TabStrokes(LevelTabColumn, LevelRow, opening: true);
        Assert.Equal([(120, 0), (121, 0), (122, 1), (123, 1), (124, 2), (125, 2), (126, 3), (127, 3)],
            strokes[0].Pixels);
        Assert.Equal([(127, 3), (126, 4), (125, 4), (124, 5), (123, 5), (122, 6), (121, 6), (120, 7)],
            strokes[1].Pixels);
        Assert.Equal(EdgeColor, strokes[0].Color);
        Assert.Equal(FrameColor, strokes[2].Color);
        Assert.All(strokes[2].Pixels, pixel => Assert.Equal(120, pixel.X));
    }

    [Fact]
    public void ClosingTabMirrorsTheOpeningTab()
    {
        var opening = TabStrokes(0, FacingRow, opening: true);
        var closing = TabStrokes(0, FacingRow, opening: false);
        for (var i = 0; i < opening.Count; i++)
            Assert.Equal(opening[i].Pixels.Select(p => (CellSize - 1 - p.X, p.Y)), closing[i].Pixels);
    }

    [Fact]
    public void TabTextFillsTheOriginalsCells()
    {
        Assert.Equal(" Level  1 ", LevelText("Level", 1));
        Assert.Equal(" Level 10 ", LevelText("Level", 10));
        // OUT 456d: the level text runs from column 16 to 25, closing at 26.
        Assert.Equal(26, LevelTabColumn + 1 + LevelText("Level", 1).Length);
        Assert.Equal(" East  ", FacingText("East"));
        // OUT 3ce8: the facing text runs from column 17 to 23, closing at 24.
        Assert.Equal(24, FacingTabColumn + 1 + FacingText("South").Length);
    }
}
