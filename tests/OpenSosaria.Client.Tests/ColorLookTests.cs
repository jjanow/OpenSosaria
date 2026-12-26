using System.Diagnostics;
using Microsoft.Xna.Framework;
using OpenSosaria.Client;

namespace OpenSosaria.Client.Tests;

public sealed class ColorLookTests
{
    private static Color Changed(string look, Color color)
    {
        Color[] pixels = [color];
        ColorLook.Find(look)!.Apply(pixels);
        return pixels[0];
    }

    [Fact]
    public void ThePlainLookIsTheUsualOneAndChangesNothing()
    {
        Assert.Equal(ColorLook.Plain, new ClientSettings().Look);
        Assert.Equal(ColorLook.Plain, ColorLook.Names[0]);
        Assert.Null(ColorLook.Find(ColorLook.Plain));
    }

    [Fact]
    public void EveryLookKeepsBlackAndTheOpacityAndHasItsTexts()
    {
        foreach (var name in ColorLook.Names)
            Launcher.Own("look-" + name);
        foreach (var name in ColorLook.Names.Skip(1))
        {
            Assert.Equal(Color.Black, Changed(name, Color.Black));
            Assert.Equal(77, Changed(name, new Color(10, 20, 30, 77)).A);
        }
    }

    [Fact]
    public void LooksChangeColoursAsTheyShould()
    {
        Assert.Equal(new Color(76, 76, 76), Changed("greyscale", new Color(255, 0, 0)));
        Assert.Equal(new Color(255, 255, 255), Changed("greyscale", new Color(255, 255, 255)));
        Assert.Equal(new Color(255, 255, 239), Changed("sepia", Color.White));
        Assert.True(Changed("warm", Color.Gray) is var warm && warm.R > warm.G && warm.G > warm.B);
        Assert.True(Changed("cool", Color.Gray) is var cool && cool.R < cool.G && cool.G < cool.B);
        Assert.True(Changed("green-screen", Color.White) is { G: 255, R: < 100, B: < 100 });
    }

    [Fact]
    public void APixelIsChangedAloneWhateverStandsBesideIt()
    {
        var pixels = Enumerable.Range(0, 5000).Select(i => new Color(i * 7 % 256, i * 13 % 256, i / 3 % 256)).ToArray();
        var alone = pixels.Select(pixel => Changed("sepia", pixel)).ToArray();
        ColorLook.Find("sepia")!.Apply(pixels);
        Assert.Equal(alone, pixels);
    }

    [Fact]
    public void ALargePictureTakesAFractionOfAFrame()
    {
        var pixels = Enumerable.Range(0, 1280 * 800).Select(i => new Color(i % 256, i / 256 % 256, i % 77)).ToArray();
        var look = ColorLook.Find("sepia")!;
        look.Apply(pixels);
        var best = Enumerable.Range(0, 20).Min(_ =>
        {
            var watch = Stopwatch.StartNew();
            look.Apply(pixels);
            return watch.Elapsed.TotalMilliseconds;
        });
        // Far above what it needs, so that a busy computer does not fail it. No picture of ours has as many pixels.
        Assert.True(best < 16, $"{best} ms");
    }
}
