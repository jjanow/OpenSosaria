using SkiaSharp;

namespace OpenSosaria.Client.Tests;

public sealed class WindowIconTests
{
    [Fact]
    public void TheProgramHoldsAnIconUnderTheNameMonoGameLooksFor()
    {
        var program = typeof(SosariaGame).Assembly;
        using var resource = program.GetManifestResourceStream(program.GetName().Name + ".Icon.bmp");
        Assert.NotNull(resource);
        using var data = SKData.Create(resource);
        using var icon = SKBitmap.Decode(data);
        Assert.NotNull(icon);
        Assert.Equal((256, 256), (icon.Width, icon.Height));
        Assert.Equal(0, icon.GetPixel(0, 0).Alpha);
        Assert.Equal(255, icon.GetPixel(128, 128).Alpha);
    }
}
