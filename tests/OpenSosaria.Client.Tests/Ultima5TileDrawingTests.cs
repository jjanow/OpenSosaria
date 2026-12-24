using OpenSosaria.Core;

namespace OpenSosaria.Client.Tests;

/// <summary>Where single tiles and moongates are drawn. On invented tiles. See docs/re/ultima5/title.md and screen.md.</summary>
public sealed class Ultima5TileDrawingTests
{
    private const int Grass = 0x05, Gate = 0xDC, Row = 7, Column = 3;
    private const byte GrassColour = 2, GateColour = 9;

    [Theory]
    [InlineData(false, 120)]
    [InlineData(true, 128)]
    public void The_shows_tiles_lie_half_a_tile_lower(bool isInShow, int top)
    {
        var screen = Screen();
        screen.IsInShow = isInShow;
        screen.Draw(new Ultima5DrawEvent(Ultima5Drawing.Tile, Row << 8 | Column, Gate));
        Assert.Equal(Enumerable.Range(top, Ultima5Screen.TileSize), Rows(screen, GateColour));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(15)]
    public void A_gate_stands_partly_out_of_the_grass(int height)
    {
        const int bottom = 136;
        var screen = Screen();
        screen.Draw(new Ultima5DrawEvent(Ultima5Drawing.Flow, height, Column, Row, 1));
        Assert.Equal(Enumerable.Range(bottom - height, height), Rows(screen, GateColour));
        Assert.Equal(Enumerable.Range(bottom - Ultima5Screen.TileSize, Ultima5Screen.TileSize - height), Rows(screen, GrassColour));
    }

    private static Ultima5Screen Screen()
    {
        var tiles = new byte[Ultima5Screen.Tiles * Ultima5Screen.TilePixels];
        tiles.AsSpan(Grass * Ultima5Screen.TilePixels, Ultima5Screen.TilePixels).Fill(GrassColour);
        tiles.AsSpan(Gate * Ultima5Screen.TilePixels, Ultima5Screen.TilePixels).Fill(GateColour);
        return new Ultima5Screen(tiles);
    }

    private static IEnumerable<int> Rows(Ultima5Screen screen, byte colour)
    {
        const int middle = Ultima5Screen.ViewLeft + Column * Ultima5Screen.TileSize + Ultima5Screen.TileSize / 2;
        return Enumerable.Range(0, Ultima5Screen.Height).Where(row => screen.Pixels[row * Ultima5Screen.Width + middle] == colour).ToArray();
    }
}
