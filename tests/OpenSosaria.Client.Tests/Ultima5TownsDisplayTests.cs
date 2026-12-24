using Microsoft.Xna.Framework;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>The FM Towns screen with pictures made up here.</summary>
public sealed class Ultima5TownsDisplayTests
{
    private const int TileBytes = Ultima5TownsArt.TileBytes, LetterBytes = Ultima5TownsArt.LetterBytes;

    private static Ultima5TownsArt Art()
    {
        var tiles = new byte[Ultima5TownsArt.TileCount * TileBytes];
        // Every row of the first water has a colour of its own, and the deep water is of two.
        for (var i = 0; i < TileBytes; i++)
            tiles[TileBytes + i] = (byte)(i / 16 % 15 * 0x11);
        tiles.AsSpan(3 * TileBytes, TileBytes).Fill(0x91);
        tiles[0x60 * TileBytes] = 0x44;
        tiles[0x70 * TileBytes] = 0xF0;
        tiles[0x60 * TileBytes + 1] = 0x44;
        var letters = new byte[Ultima5TownsArt.LetterCount * LetterBytes];
        letters['A' * LetterBytes] = 0x9F;
        var small = new byte[Ultima5TownsArt.RuneCount * Ultima5TownsArt.SmallLetterSize];
        small['A' * Ultima5TownsArt.SmallLetterSize + 1] = 0x81;
        return new(tiles, letters, new byte[Ultima5TownsArt.RuneCount * LetterBytes], small, [], [], "", [], [], [], []);
    }

    [Fact]
    public void Two_pixels_share_a_byte_with_the_left_one_in_its_low_half()
    {
        var screen = new Ultima5TownsScreen(Art());
        screen.Write('A', 32, 16);
        Assert.Equal((15, 9), (At(screen, 32, 16), At(screen, 33, 16)));
        screen.Write('A', 32, 16, isInverse: true);
        Assert.Equal((0, 6, 15), (At(screen, 32, 16), At(screen, 33, 16), At(screen, 34, 16)));
        // A character that the disc has no picture of changes nothing.
        screen.Write(200, 32, 16);
        Assert.Equal(6, At(screen, 33, 16));
    }

    [Fact]
    public void Letters_of_eight_rows_stand_in_at_twice_their_height()
    {
        var screen = new Ultima5TownsScreen(Art());
        screen.WriteNarrow('A', 8, 20, null);
        Assert.Equal((0, 15, 0, 15, 15, 0), (At(screen, 8, 21), At(screen, 8, 22), At(screen, 9, 22), At(screen, 15, 23), At(screen, 8, 23), At(screen, 8, 24)));
    }

    [Fact]
    public void Water_flows_down_and_coasts_take_it_by_pairs()
    {
        var screen = new Ultima5TownsScreen(Art());
        screen.MoveTiles(new Random(1));
        screen.DrawTile(1, 0, 0);
        Assert.Equal((31 % 15, 0, 1), (At(screen, 0, 0), At(screen, 0, 1), At(screen, 0, 2)));
        screen.DrawTile(0x60, 0, 0);
        Assert.Equal((1, 9, 4, 4), (At(screen, 0, 0), At(screen, 1, 0), At(screen, 2, 0), At(screen, 3, 0)));
    }

    [Fact]
    public void A_pen_of_two_pixels_draws_squares_and_one_of_three_crosses()
    {
        var screen = new Ultima5TownsScreen(Art());
        screen.Line(10, 10, 12, 10, 15, Ultima5TownsScreen.Pen.Square);
        Assert.Equal((0, 15, 15, 0), (At(screen, 9, 10), At(screen, 13, 10), At(screen, 13, 11), At(screen, 10, 12)));
        screen.Line(30, 10, 30, 10, 15, Ultima5TownsScreen.Pen.Cross);
        Assert.Equal((15, 15, 0), (At(screen, 29, 10), At(screen, 30, 11), At(screen, 31, 11)));
        screen.Line(50, 10, 50, 10, 15);
        Assert.Equal((15, 0), (At(screen, 50, 10), At(screen, 51, 10)));
    }

    [Fact]
    public void A_picture_can_be_drawn_with_the_pixels_of_each_pair_exchanged()
    {
        var screen = new Ultima5TownsScreen(Art());
        screen.Draw(new(2, 1, false, [0x9F]), 10, 20, scale: 2, exchangesPairs: true);
        Assert.Equal((9, 9, 15, 15), (At(screen, 10, 20), At(screen, 11, 21), At(screen, 12, 20), At(screen, 13, 21)));
    }

    [Fact]
    public void The_picture_behind_shows_where_the_screen_is_black()
    {
        var screen = new Ultima5TownsScreen(Art());
        byte[] red = [0xE0, 0x03, 0xE0, 0x03];
        screen.DrawBehind(new(2, 1, true, red), 10, 20, 1);
        screen.Set(21, 40, Ultima5TownsScreen.White);
        var pixels = new uint[Ultima5TownsScreen.Width * Ultima5TownsScreen.Height];
        screen.Paint(pixels);
        Assert.Equal((0xFF0000FF, 0xFFFFFFFF, 0xFF0000FF, 0xFF000000), (pixels[41 * 640 + 20], pixels[40 * 640 + 21], pixels[41 * 640 + 23], pixels[41 * 640 + 24]));
        screen.ClearPicture();
        screen.Paint(pixels);
        Assert.Equal(0xFF000000, pixels[41 * 640 + 20]);
    }

    [Fact]
    public void Text_goes_to_the_next_line_by_words_and_a_full_window_moves_up()
    {
        var screen = new Ultima5TownsScreen(Art());
        var console = new Ultima5TownsConsole(screen, 0, 0, 3, 3);
        console.Print("A AAA");
        Assert.Equal((15, 0, 15), (At(screen, 0, 64), At(screen, 32, 64), At(screen, 0, 80)));
        console.Print("\n\n");
        Assert.Equal((15, 0), (At(screen, 0, 64), At(screen, 0, 80)));
        Assert.Equal(15, At(screen, 32, 64));
    }

    /// <summary>The window keeps the form of the machine's pixels, and a click finds the cell of the view.</summary>
    [Fact]
    public void A_click_on_the_larger_screen_finds_the_same_place()
    {
        var display = new Size();
        // The middle of the view: 192 and 256 of the machine's pixels, in a picture of 800 by 600 from column 144.
        const double pixel = 1.25;
        var window = new Point((int)((144 + 192 * pixel - Ultima3Canvas.ScreenLeft) / Ultima3Canvas.Scale), (int)(256 * pixel / Ultima3Canvas.Scale));
        var place = Ultima3Canvas.ToScreen(window, display);
        Assert.InRange(place.X, 94, 97);
        Assert.InRange(place.Y, 94, 97);
    }

    private static int At(Ultima5TownsScreen screen, int x, int y) => screen.Shown[y * Ultima5TownsScreen.Width + x];

    private sealed class Size : IUltima5Display
    {
        public int Width => Ultima5TownsScreen.Width;
        public int Height => Ultima5TownsScreen.Height;
        public int RowsAbove => Ultima5TownsDisplay.TextTop;
        public OpenSosaria.Core.Ultima5Adapter Adapter => default;
        public void Paint(Span<uint> pixels) { }
        public Ultima5Picture Picture(OpenSosaria.Core.Ultima5PictureFile name, int part) => throw new NotSupportedException();
        public void Reset() { }
        public void Show(OpenSosaria.Core.Ultima5Event value) { }
        public void Reveal(int left, int top, int width, int dot) { }
        public IEnumerable<int> BurnIn(int file) => [];
        public void Advance(double seconds) { }
    }
}
