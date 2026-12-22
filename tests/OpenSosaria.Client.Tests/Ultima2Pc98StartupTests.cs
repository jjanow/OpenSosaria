using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima2Pc98StartupTests
{
    [Fact]
    public void LogoRevealVisitsEveryNonzeroRegisterValueOnce()
    {
        var order = Ultima2Pc98LogoReveal.Order().ToArray();
        Assert.Equal(Ultima2Pc98LogoReveal.Steps, order.Length);
        Assert.Equal(order.Length, order.Distinct().Count());
        Assert.All(order, value => Assert.InRange(value, 1, 0x3FFF));
        Assert.Equal(new[] { 1, 0x3500, 0x1A80, 0x0D40 }, order[..4]);
    }

    [Fact]
    public void LogoRevealStartsEmptyAndOnlyAddsPixels()
    {
        var logo = Enumerable.Repeat((byte)1, Ultima2Pc98Art.OriginWidth * Ultima2Pc98Art.OriginHeight).ToArray();
        Assert.All(Ultima2Pc98LogoReveal.Pixels(logo, 0), pixel => Assert.Equal(0, pixel));
        var early = Ultima2Pc98LogoReveal.Pixels(logo, 4000);
        var late = Ultima2Pc98LogoReveal.Pixels(logo, 9000);
        Assert.InRange(early.Count(pixel => pixel != 0), 1, late.Count(pixel => pixel != 0) - 1);
        Assert.All(early.Zip(late), pair => Assert.True(pair.First <= pair.Second));
    }

    [Fact]
    public void FinishedRevealLeavesEachBlocksFirstDotAndTheLastRowDark()
    {
        const int width = Ultima2Pc98Art.OriginWidth;
        var logo = Enumerable.Repeat((byte)1, width * Ultima2Pc98Art.OriginHeight).ToArray();
        var pixels = Ultima2Pc98LogoReveal.Pixels(logo, Ultima2Pc98LogoReveal.Steps);
        for (var row = 0; row < Ultima2Pc98Art.OriginHeight; row++)
        for (var column = 0; column < width; column++)
        {
            var dark = row == Ultima2Pc98LogoReveal.BlockHeight * 2 ||
                row % Ultima2Pc98LogoReveal.BlockHeight == 0 && column % Ultima2Pc98LogoReveal.BlockWidth == 0;
            Assert.Equal(dark ? 0 : 1, pixels[row * width + column]);
        }
    }
}
