using Microsoft.Xna.Framework;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima1DosChamberScreenTests
{
    private static readonly Rectangle View = new(24, 122, 608, 288);

    [Fact]
    public void ArtFrameSitsOnePixelOutsideTheArt()
    {
        var frame = Ultima1Game.Outside(View);
        Assert.Equal(new Rectangle(23, 121, 610, 290), frame);
        // Canvas.Frame draws its border on the outermost pixels of its rectangle, so the art's edges stay clear.
        var inner = frame;
        inner.Inflate(-1, -1);
        Assert.Equal(View, inner);
    }

    [Fact]
    public void ViewPixelEightEightIsTheViewsTopLeft()
    {
        var (screen, scale) = Ultima1Game.DosScreen(View);
        Assert.Equal(2, scale);
        Assert.Equal(new Point(8, 106), screen);
        Assert.Equal(new Rectangle(24, 122, 608, 288),
            Ultima1Canvas.DosScreenRect(screen, scale, new Ultima1DosScreenRect(8, 8, 311, 151)));
    }

    [Fact]
    public void BoxesStayInsideTheViewAndOutlineInsideTheClearedArea()
    {
        var view = new Ultima1DosScreenRect(8, 8, 311, 151);
        foreach (var box in new[] { Ultima1DosChamberScreen.PanelBox, Ultima1DosChamberScreen.NoticeBox })
        {
            Assert.True(Contains(view, box.Cleared));
            Assert.True(Contains(box.Cleared, box.Outline));
        }
        // MONDAIN 047d/0423 and 0518/04be, inclusive pixel coordinates.
        Assert.Equal(279, Ultima1DosChamberScreen.PanelBox.Cleared.Width);
        Assert.Equal(273, Ultima1DosChamberScreen.PanelBox.Outline.Width);
        Assert.Equal(251, Ultima1DosChamberScreen.NoticeBox.Outline.Width);
        Assert.Equal(99, Ultima1DosChamberScreen.NoticeBox.Outline.Height);
    }

    [Fact]
    public void GemMarksSitUnderTheirLetters()
    {
        Assert.Equal([12, 17, 22, 27], Enumerable.Range(0, 4).Select(Ultima1DosChamberScreen.GemColumn));
    }

    [Fact]
    public void DosEndingFillsTwiceTheScreenLeftOfTheSidebar()
    {
        var screen = Ultima1Game.DosEndingScreen;
        Assert.Equal(new Rectangle(8, 122, 640, 400), screen);
        Assert.True(screen.Right <= 656);
        Assert.True(screen.Bottom <= Ultima1Canvas.Height);
    }

    [Theory]
    [InlineData(1, "10..9..8..7..6..5..4..3..2..1")]
    [InlineData(9, "10..9..")]
    [InlineData(10, "10..")]
    public void CountdownLineRunsFromTenToTheLastNumberShown(int lastShown, string line) =>
        Assert.Equal(line, Ultima1SurfaceClient.CountdownLine(lastShown, Ultima1SurfaceClient.DefaultCountdownSeparator));

    private static bool Contains(Ultima1DosScreenRect outer, Ultima1DosScreenRect inner) =>
        inner.Left >= outer.Left && inner.Top >= outer.Top && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;
}
