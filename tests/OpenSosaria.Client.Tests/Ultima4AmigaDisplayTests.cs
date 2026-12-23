using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>The Amiga presentation on invented art: each tile and character is recognised by its colour or rows.</summary>
public sealed class Ultima4AmigaDisplayTests
{
    private const int Width = Ultima4AmigaScreen.Width, Left = Ultima4AmigaScreen.ViewLeft, Top = Ultima4AmigaScreen.ViewTop;
    private const byte Stone = 9, Grass = 7;

    private static Ultima4AmigaArt Art()
    {
        static Ultima4AmigaPicture Picture(int rows, byte colour) => new([.. Enumerable.Repeat(colour, Width * rows)], [.. Enumerable.Range(0, 16)]);
        var tiles = new byte[Ultima4AmigaArt.TileCount * Ultima4AmigaArt.TilePixels];
        tiles.AsSpan(Stone * Ultima4AmigaArt.TilePixels, Ultima4AmigaArt.TilePixels).Fill(Stone);
        tiles.AsSpan(Grass * Ultima4AmigaArt.TilePixels, Ultima4AmigaArt.TilePixels).Fill(Grass);
        // Tile 1, water, has one row of colour 3.
        tiles.AsSpan(Ultima4AmigaArt.TilePixels, Ultima4AmigaScreen.TileSize).Fill(3);
        var font = new byte[Ultima4AmigaArt.CharacterCount * Ultima4AmigaArt.CharacterRows];
        foreach (var letter in "A09-")
            font.AsSpan(letter * Ultima4AmigaArt.CharacterRows, Ultima4AmigaArt.CharacterRows).Fill(0xFF);
        var pictures = Ultima4AmigaArt.StoryPictures.ToDictionary(name => name, _ => Picture(Ultima4AmigaArt.StoryRows, 5));
        foreach (var name in Ultima4AmigaArt.Sheets)
            pictures[name] = Picture(Ultima4AmigaArt.ScreenRows, name == "BGND" ? (byte)6 : (byte)0) with { Palette = null };
        return new(new int[16], [.. Enumerable.Repeat(0x111, 16)], [.. Enumerable.Repeat(0x222, 16)], tiles, font, pictures,
            [.. Enumerable.Range(0, Ultima4AmigaArt.CodexCount).Select(_ => new byte[Ultima4AmigaArt.CodexSize * Ultima4AmigaArt.CodexSize])],
            [0], new byte[Ultima4AmigaArt.DissolveBytes], [.. Enumerable.Repeat("A", Ultima4AmigaArt.MenuLines)], new int[16],
            Ultima4AmigaArt.LayoutNames.ToDictionary(layout => layout.Key, layout => new int[layout.Value.Lines * layout.Value.Words]),
            new byte[Ultima4AmigaArt.DungeonLineBytes], new byte[Ultima4AmigaArt.GemKindCount], [.. new byte[Ultima4AmigaArt.GemPatternBytes - 1], 0x80],
            new byte[Ultima4AmigaArt.LevelSignBytes], [.. Enumerable.Repeat("A", Ultima4AmigaArt.EndingPageCount)], "AAA-");
    }

    private static Ultima4AmigaDisplay Display()
    {
        var display = new Ultima4AmigaDisplay(Art(), () => 0);
        display.BeginGame();
        return display;
    }

    private static byte At(Ultima4AmigaDisplay display, int x, int y) => display.Pixels[y * Width + x];

    private static byte[] View(byte tile) => [.. Enumerable.Repeat(tile, 121)];

    [Fact]
    public void ANewView_IsShownAtOnce_AndMovesWithThePasses()
    {
        var display = Display();
        display.Show(new Ultima4ViewEvent(View(Stone)));
        Assert.Equal((Stone, Stone), (At(display, Left, Top), At(display, Left + 175, Top + 175)));
        display.Show(new Ultima4ViewEvent(View(1)));
        int Row() => Enumerable.Range(0, 16).Single(row => At(display, Left, Top + row) == 3);
        var row = Row();
        display.Show(new Ultima4ViewEvent(View(1)));
        Assert.Equal(row, Row());
        display.Advance(Ultima4AmigaDisplay.PassTime * 1.5);
        display.Show(new Ultima4ViewEvent(View(1)));
        Assert.Equal((row + 1) % 16, Row());
    }

    [Fact]
    public void TextOfTheWindow_IsALineLowerThanInDos()
    {
        var display = Display();
        display.Show(new Ultima4TextEvent(23, 30, "A"));
        Assert.Equal((byte)0, At(display, 240, 23 * 8));
        Assert.Equal(Ultima4AmigaScreen.White, At(display, 240, 24 * 8));
    }

    /// <summary>The cells of a row that have an A, a digit or a hyphen.</summary>
    private static IEnumerable<int> Written(Ultima4AmigaDisplay display, int row) =>
        Enumerable.Range(24, 15).Where(column => At(display, column * 8, row * 8) == Ultima4AmigaScreen.White);

    /// <summary>As the session writes it: what is in the frame or beside it starts in row 0.</summary>
    private static void Write(Ultima4AmigaDisplay display, int row, int column, string text)
    {
        foreach (var letter in text)
            display.Show(new Ultima4TextEvent(row, column++, letter.ToString()));
    }

    [Fact]
    public void APagesTitle_StandsInTheFrame_AndLeavesTheMoons()
    {
        var display = Display();
        Write(display, 0, 11, "\u0014\u0016");
        byte[] before = [.. display.Pixels];
        display.Show(new Ultima4ClearPartyEvent());
        display.Show(new Ultima4PageEvent(Ultima4Page.Weapons, "aaaaaaa"));
        Write(display, 0, 26, "\u0010aaaaaaa\u0011");
        Assert.Equal(Enumerable.Range(28, 7), Written(display, 0));
        for (var y = 0; y < 8; y++)
            Assert.True(display.Pixels.Slice(y * Width, 24 * 8).SequenceEqual(before.AsSpan(y * Width, 24 * 8)));
        // The line that the rules write again takes the title away.
        display.Show(new Ultima4ClearPartyEvent());
        Write(display, 0, 24, new string('\r', 15));
        Assert.Equal(before, display.Pixels.ToArray());
    }

    [Fact]
    public void ACharactersPage_HasTheNumberInTheFrame_AndTheNameBelow()
    {
        var display = Display();
        display.Show(new Ultima4ClearPartyEvent());
        display.Show(new Ultima4PageEvent(Ultima4Page.Member, "AAA", 8, "AAAA"));
        Write(display, 0, 29, "\u0010AAA\u0011");
        Write(display, 1, 24, "A");
        Write(display, 1, 30, "AAAA");
        Write(display, 1, 38, "A");
        Write(display, 3, 25, "A");
        Assert.Equal([29, 30, 31, 32, 33], Written(display, 0));
        Assert.Equal([30, 31, 32], Written(display, 1));
        Assert.Equal([24, 29, 30, 31, 32, 38], Written(display, 2));
        Assert.Equal([25], Written(display, 3));
    }

    [Fact]
    public void Equipment_IsCountedWithTwoDigits()
    {
        var display = Display();
        display.Show(new Ultima4ClearPartyEvent());
        display.Show(new Ultima4PageEvent(Ultima4Page.Equipment, "A"));
        Write(display, 1, 24, " 9 A");
        Write(display, 2, 24, new string(' ', 15));
        Assert.Equal([24, 25, 26, 27], Written(display, 1));
        Assert.Empty(Written(display, 2));
    }

    [Fact]
    public void TheMarkOfATurn_IsNotOnAPage_AndComesBackAlone()
    {
        var display = Display();
        void ShowParty()
        {
            display.Show(new Ultima4AnkhEvent(0));
            Write(display, 3, 24, "A");
            Write(display, 10, 24, "A");
        }
        ShowParty();
        display.Show(new Ultima4InvertMemberEvent(2) { IsTurn = true });
        byte[] before = [.. display.Pixels];
        display.Show(new Ultima4ClearPartyEvent());
        display.Show(new Ultima4PageEvent(Ultima4Page.Items, "A"));
        Assert.Equal((byte)0, At(display, 24 * 8, 3 * 8));
        display.Show(new Ultima4ClearPartyEvent());
        Write(display, 0, 24, new string('\r', 15));
        ShowParty();
        display.Show(new Ultima4InvertMemberEvent(2) { IsTurn = true });
        Assert.Equal(before, display.Pixels.ToArray());
    }

    [Theory]
    [InlineData('\u0012', ' ')]
    [InlineData('A', 'A')]
    [InlineData('\u001c', '\u007c')]
    public void Characters_AreThoseOfTheAmigasFont(char dos, char amiga) => Assert.Equal(amiga, Ultima4AmigaDisplay.Glyph(dos));

    [Fact]
    public void AShake_LeavesTheScreenAsItWas()
    {
        var display = Display();
        display.Show(new Ultima4ViewEvent([.. Enumerable.Range(0, 121).Select(cell => cell / 11 % 2 == 0 ? Stone : Grass)]));
        byte[] before = [.. display.Pixels];
        for (var step = 0; step < display.ShakeSteps; step++)
        {
            display.Shake(step);
            Assert.Equal(step == display.ShakeSteps - 1, display.Pixels.SequenceEqual(before));
        }
    }

    /// <summary>The whole routines, as measured on the Amiga.</summary>
    [Fact]
    public void ShakesAndTheCodex_TakeAsManyFramesAsOnTheAmiga()
    {
        var display = Display();
        double Frames(double seconds) => Math.Round(seconds * Ultima4AmigaDisplay.FrameRate);
        Assert.Equal(91, Frames(display.ShakePreparation + Enumerable.Range(0, display.ShakeSteps).Sum(display.ShakeStepTime)));
        Assert.Equal(476, Frames(display.RevealPreparation + Enumerable.Range(1, display.RevealSteps - 1).Sum(display.RevealStepTime)));
    }

    [Fact]
    public void Dungeons_AndTheEnding_HaveTheirOwnColours()
    {
        var display = Display();
        Assert.Equal(0, display.Palette[1].Red);
        display.Show(new Ultima4ViewEvent(View(Stone)) { IsUnderground = true });
        Assert.Equal(0x11, display.Palette[1].Red);
        display.Show(new Ultima4PictureEvent("stoncrcl"));
        display.Show(new Ultima4EndingPageEvent(0, 5));
        Assert.Equal(Ultima4AmigaScreen.White, At(display, 0, 19 * 8));
        // Nothing of the game is drawn over the last pages.
        display.Show(new Ultima4TextEvent(1, 0, "A"));
        Assert.Equal((byte)0, At(display, 0, 8));
    }

    [Fact]
    public void TheTitlesBox_IsWhole_AndOnlyItsMiddleIsCleared()
    {
        var display = new Ultima4AmigaDisplay(Art(), () => 0);
        display.BeginTitle();
        display.ShowInTitle(new Ultima4TitleCopyEvent("TITLE.EGA", 40, 0x60, 0, 0x60, 0, 0x60));
        Assert.Equal(((byte)0, (byte)6, (byte)6), (At(display, 0, 103), At(display, 0, 104), At(display, 319, 199)));
        display.ShowInTitle(new Ultima4TitleClearEvent(0x68, 0xB8, InsideFrame: true));
        Assert.Equal(((byte)0, (byte)6, (byte)6), (At(display, 160, 150), At(display, 0, 150), At(display, 160, 199)));
    }
}
