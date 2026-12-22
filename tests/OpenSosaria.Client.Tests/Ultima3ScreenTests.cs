using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima3ScreenTests
{
    private const int TileLength = Ultima3Tiles.Size * Ultima3Tiles.Size;

    [Fact]
    public void FlowingTilesMoveDownAndReturnAfterSixteenMoves()
    {
        var pixels = Tiles((tile, row) => (byte)(tile == 0 ? row % 4 : 0));
        pixels[0] = 3;
        var tiles = new Ultima3Tiles(pixels);

        Steps(tiles, 2);
        Assert.Equal(pixels[..TileLength], tiles.Pixels[..TileLength]);
        Steps(tiles, 1);
        Assert.Equal(3, tiles.Pixels[Ultima3Tiles.Size]);
        Steps(tiles, 3 * 15);
        Assert.Equal(pixels[..TileLength], tiles.Pixels[..TileLength]);
    }

    [Fact]
    public void FiguresChangePoseEveryTenSteps()
    {
        var pixels = Tiles((tile, _) => (byte)(tile >= 64 ? 1 : 0));
        var tiles = new Ultima3Tiles(pixels);

        Steps(tiles, 9);
        Assert.Equal(0, tiles.Pixels[16 * TileLength]);
        Steps(tiles, 1);
        Assert.All([12, 16, 30], tile => Assert.Equal(1, tiles.Pixels[tile * TileLength]));
        Assert.All([15, 31, 64, 79], tile => Assert.Equal(0, tiles.Pixels[tile * TileLength]));
        Steps(tiles, 10);
        Assert.Equal(pixels, tiles.Pixels);
    }

    [Fact]
    public void TextFillsSixteenColumnsAndScrolls()
    {
        var screen = new Ultima3Screen(Font(), new(Tiles((_, _) => 0)));
        var hud = new Ultima3Hud(screen, new(new Dictionary<string, string>()));
        hud.DrawFrame();

        hud.Print("\u0002");
        Assert.Equal(2, CellColor(screen, 24, 23));
        hud.Print(new string('\u0001', 16));
        // The last column was filled, then the seventeenth character went to a new line.
        Assert.Equal(2, CellColor(screen, 24, 22));
        Assert.Equal(1, CellColor(screen, 39, 22));
        Assert.Equal(1, CellColor(screen, 24, 23));
        Assert.Equal(0, CellColor(screen, 25, 23));
        // Text that ends in the last column leaves the cursor on it, and the next text starts there.
        hud.Print(new string('\u0001', 15));
        hud.Print("\u0003");
        Assert.Equal(3, CellColor(screen, 39, 23));
    }

    [Theory]
    [InlineData(Keys.A, false, 0x1E61)]
    [InlineData(Keys.A, true, 0x1E41)]
    [InlineData(Keys.Z, false, 0x2C7A)]
    [InlineData(Keys.D1, false, 0x0231)]
    [InlineData(Keys.D0, false, 0x0B30)]
    [InlineData(Keys.OemQuestion, true, 0x353F)]
    [InlineData(Keys.NumPad4, false, 0x0534)]
    public void KeysHaveTheirBiosWords(Keys key, bool shift, int expected) =>
        Assert.Equal((ushort)expected, Ultima3Keys.ForKey(key, shift, alt: false, capsLock: false));

    [Fact]
    public void AltGivesAScanCodeWithoutACharacter()
    {
        Assert.Equal((ushort)0x1F00, Ultima3Keys.ForKey(Keys.S, shift: false, alt: true, capsLock: false));
        Assert.Equal((ushort)0x2F00, Ultima3Keys.ForKey(Keys.V, shift: false, alt: true, capsLock: false));
        Assert.Null(Ultima3Keys.ForKey(Keys.Enter, shift: false, alt: false, capsLock: false));
    }

    [Fact]
    public void AClickInTheViewPointsAwayFromTheParty()
    {
        var middle = new Point(5, 5);
        Assert.Equal(Ultima3Keys.Up, Ultima3Game.DirectionAt(new Point(96, 20), middle, 8));
        Assert.Equal(Ultima3Keys.Right, Ultima3Game.DirectionAt(new Point(180, 90), middle, 8));
        Assert.Null(Ultima3Game.DirectionAt(new Point(96, 96), middle, 8));
        Assert.Null(Ultima3Game.DirectionAt(new Point(250, 96), middle, 8));
    }

    [Fact]
    public void AClickInAFightCountsFromTheCharacterWhoseTurnItIs()
    {
        // Column 4, row 7: the character fills 72 to 87 across and 120 to 135 down.
        var from = new Point(4, 7);
        Assert.Equal(Ultima3Keys.Up, Ultima3Game.DirectionAt(new Point(80, 112), from, 8));
        Assert.Equal(Ultima3Keys.Down, Ultima3Game.DirectionAt(new Point(80, 150), from, 8));
        Assert.Equal(Ultima3Keys.Left, Ultima3Game.DirectionAt(new Point(10, 128), from, 8));
        Assert.Equal(Ultima3Keys.Right, Ultima3Game.DirectionAt(new Point(96, 128), from, 8));
        Assert.Null(Ultima3Game.DirectionAt(new Point(80, 128), from, 8));
    }

    [Fact]
    public void TheGeneratorStartsFromTheDosDateAndTimeTwice() =>
        Assert.Equal(new byte[] { 0xBF, 7, 21, 10, 59, 23, 99, 58, 0xBF, 7, 21, 10, 59, 23, 99, 58 },
            Ultima3Game.Seed(new DateTime(1983, 10, 21, 23, 59, 58, 999)));

    private static void Steps(Ultima3Tiles tiles, int count)
    {
        for (; count > 0; count--)
            tiles.Step();
    }

    private static byte[] Tiles(Func<int, int, byte> color) =>
        [.. Enumerable.Range(0, Ultima3Tiles.Count * TileLength).Select(index =>
            color(index / TileLength, index / Ultima3Tiles.Size % Ultima3Tiles.Size))];

    /// <summary>A font in which the first characters are solid blocks of their own number's colour.</summary>
    private static byte[] Font() => [.. Enumerable.Range(0, 128 * 64).Select(index => (byte)(index / 64 < 4 ? index / 64 : 0))];

    private static byte CellColor(Ultima3Screen screen, int column, int row) =>
        screen.Pixels[row * 8 * Ultima3Screen.Width + column * 8];
}
