using OpenSosaria.Core;

namespace OpenSosaria.Client.Tests;

/// <summary>The mistakes of the original's drivers that OpenSosaria does not make. On invented data. See docs/re/ultima5/original-bugs.md.</summary>
public sealed class Ultima5DriverFixTests
{
    private const byte End = 0xFF;

    [Fact]
    public void The_row_left_out_takes_the_first_place_of_the_one_named_twice()
    {
        // A first byte, then for each line where it comes from and goes to, its height, the length of its list, and the list: row 1 twice, row 2 never.
        byte[] turns = [1, 0, 0, 4, 6, 1, End, 0, 1, 3, End];
        Assert.Equal<byte>([1, 0, 0, 4, 6, 2, End, 0, 1, 3, End], Ultima5Screen.MendTurns(turns));
    }

    [Fact]
    public void A_list_without_mistakes_stays()
    {
        byte[] turns = [1, 0, 0, 3, 5, 1, End, 0, 2, End];
        Assert.Equal(turns, Ultima5Screen.MendTurns([.. turns]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tiles_behind_the_Tandys_fire_stay_clean(bool drawsAsDriver)
    {
        const int behindLava = 0x109, behindBrazier = 0x1B5, behind = 3;
        const byte anyColour = 15;
        var tiles = new byte[Ultima5Screen.Tiles * Ultima5Screen.TilePixels];
        tiles.AsSpan().Fill(anyColour);
        foreach (var first in new[] { behindLava, behindBrazier })
            tiles.AsSpan(first * Ultima5Screen.TilePixels, behind * Ultima5Screen.TilePixels).Clear();
        var screen = new Ultima5TandyScreen(tiles) { DrawsAsDriver = drawsAsDriver };
        screen.Draw(new Ultima5DrawEvent(Ultima5Drawing.Flow, []));
        foreach (var first in new[] { behindLava, behindBrazier })
            Assert.Equal(drawsAsDriver, screen.TileSet.Slice(first * Ultima5Screen.TilePixels, behind * Ultima5Screen.TilePixels).ContainsAnyExcept((byte)0));
    }
}
