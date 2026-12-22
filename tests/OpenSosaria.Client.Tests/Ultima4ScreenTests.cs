using OpenSosaria.Client;

namespace OpenSosaria.Client.Tests;

/// <summary>Drawing with invented art. <see cref="Ultima4ScreenReplayTests"/> compares it with the original.</summary>
public sealed class Ultima4ScreenTests
{
    private const int Width = Ultima4Screen.Width, TilePixels = 256, CharacterPixels = 64;

    /// <summary>Each row of a tile has the colour of its number; character 0 is white.</summary>
    private static Ultima4Screen Screen()
    {
        byte[] tiles = [.. Enumerable.Range(0, 256 * TilePixels).Select(i => (byte)(i / 16 % 16))];
        byte[] font = [.. Enumerable.Range(0, 128 * CharacterPixels).Select(i => (byte)(i < CharacterPixels ? 15 : 0))];
        return new(font, tiles);
    }

    private static byte At(Ultima4Screen screen, int x, int y) => screen.Pixels[y * Width + x];

    [Fact]
    public void Flow_MovesRowsDownAndTheLastToTheTop()
    {
        var screen = Screen();
        screen.Flow(3);
        screen.Tile(0, 0, 3);
        screen.Tile(16, 0, 4);
        Assert.Equal([15, 0, 14], [At(screen, 0, 0), At(screen, 0, 1), At(screen, 0, 15)]);
        Assert.Equal(0, At(screen, 16, 0));
    }

    [Fact]
    public void InvertingTwice_ShowsWhatWasThere()
    {
        var screen = Screen();
        screen.View(new byte[121]);
        var before = screen.Pixels.ToArray();
        screen.InvertView();
        Assert.Equal(before[8 * Width + 8] ^ 7, At(screen, 8, 8));
        screen.InvertView();
        Assert.True(screen.Pixels.SequenceEqual(before));
    }

    [Fact]
    public void Ankh_HasARowForEachEighth()
    {
        var screen = Screen();
        screen.Ankh(0b0000_0101);
        screen.Character(0, 0, 7);
        Assert.Equal([15, 0, 15, 0], Enumerable.Range(0, 4).Select(y => At(screen, 0, y)));
    }

    [Fact]
    public void Reveal_EndsWithTheWholePictureAndStaysInTheView()
    {
        var (screen, picture) = (Screen(), Enumerable.Repeat((byte)9, Width * Ultima4Screen.Height).ToArray());
        for (var step = 1; step <= Ultima4Screen.RevealSteps; step++)
        {
            screen.Reveal(picture, step);
            Assert.Equal(step * 16, Enumerable.Range(0, Width).Count(x => At(screen, x, 100) == 9));
        }
        Assert.Equal([0, 9, 9, 0], [At(screen, 7, 100), At(screen, 8, 8), At(screen, 183, 183), At(screen, 184, 100)]);
    }

    [Fact]
    public void AddPicture_LetsTheScreenShowThroughBlack()
    {
        var (screen, picture) = (Screen(), new byte[Width * Ultima4Screen.Height]);
        screen.Character(0, 0, 0);
        picture[1] = 4;
        picture[100] = 4;
        screen.AddPicture(picture);
        Assert.Equal([15, 15, 4], [At(screen, 0, 0), At(screen, 1, 0), At(screen, 100, 0)]);
    }
}
