using Microsoft.Xna.Framework;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima1DosScreenFrameLayoutTests
{
    private static readonly Rectangle View = new(24, 122, 608, 288);

    [Fact]
    public void FrameSurroundsTheViewAndClearsTheHeaderAndSidebar()
    {
        var (screen, scale) = Ultima1Game.DosScreen(View);
        var frame = new Rectangle(screen.X, screen.Y, Ultima1DosScreenFrame.ScreenWidth * scale,
            Ultima1DosScreenFrame.Height * scale);
        Assert.True(frame.Contains(View));
        Assert.Equal(Ultima1Game.DosFrameBottom, frame.Bottom);
        // The heading's baseline is at 92 and the command panel starts at x 656.
        Assert.True(frame.Top > 92);
        Assert.True(frame.Right <= 656);
        Assert.Equal(View, Ultima1Canvas.DosScreenRect(screen, scale, Ultima1DosScreenFrame.View));
    }

    [Fact]
    public void StatusAndMessagesMoveBelowTheFrameAndStayOnTheCanvas()
    {
        Assert.True(Ultima1Game.DosFramedStatusTop >= Ultima1Game.DosFrameBottom);
        Assert.True(Ultima1Game.DosFramedMessageTop >= Ultima1Game.DosFramedStatusTop + 42);
        Assert.True(Ultima1Game.DosFramedMessageTop + 153 <= Ultima1Canvas.Height);
    }
}
