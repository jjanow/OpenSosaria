namespace OpenSosaria.Client.Tests;

public sealed class Ultima1DosSurfaceAnimationTests
{
    [Theory]
    [InlineData(1, 4)]
    [InlineData(2, 4)]
    [InlineData(3, 5)]
    [InlineData(5, 5)]
    [InlineData(6, 4)]
    [InlineData(9, 5)]
    public void FrameFourAlternatesEveryThirdPoll(int polls, ushort expected) =>
        Assert.Equal(expected, Ultima1DosSurfaceAnimation.Frame(4, polls, flicker: false));

    [Fact]
    public void FlagsShipsAndCreaturesUseTheirSecondFrames()
    {
        Assert.Equal(7, Ultima1DosSurfaceAnimation.Frame(7, 4, false));
        Assert.Equal(8, Ultima1DosSurfaceAnimation.Frame(7, 5, false));
        Assert.Equal(15, Ultima1DosSurfaceAnimation.Frame(14, 1, false));
        Assert.Equal(25, Ultima1DosSurfaceAnimation.Frame(25, 2, true));
        Assert.Equal(20, Ultima1DosSurfaceAnimation.Frame(19, 2, true));
        Assert.Equal(47, Ultima1DosSurfaceAnimation.Frame(47, 2, false));
        Assert.Equal(10, Ultima1DosSurfaceAnimation.Frame(10, 3, true));
        Assert.Equal(15, Ultima1DosSurfaceAnimation.WaterShift(31));
    }
}
