using Microsoft.Xna.Framework;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class Apple2HighResolutionTests
{
    [Theory]
    [InlineData(0x01, 0, 230, 40, 255)]
    [InlineData(0x81, 1, 25, 144, 255)]
    public void HighBitDelaysTheSignalAndChangesItsColor(int packed, int x, int red, int green, int blue)
    {
        var scanlines = new byte[Apple2TitlePack.PlateBytes];
        scanlines[0] = (byte)packed;
        var pixels = new Color[Apple2HighResolution.Width * Apple2HighResolution.Height];

        Apple2HighResolution.Decode(scanlines, pixels);

        Assert.Equal(new Color(red, green, blue), pixels[x]);
        Assert.Equal(pixels[x], pixels[x + 1]);
    }

    [Fact]
    public void ADelayedByteCanExtendThePreviousByteIntoAWhiteRun()
    {
        var scanlines = new byte[Apple2TitlePack.PlateBytes];
        scanlines[0] = 0x40;
        scanlines[1] = 0x81;
        var pixels = new Color[Apple2HighResolution.Width * Apple2HighResolution.Height];

        Apple2HighResolution.Decode(scanlines, pixels);

        Assert.Equal(Color.White, pixels[14]);
        Assert.Equal(Color.Black, pixels[Apple2HighResolution.Width + 14]);
    }
}
