using System.Security.Cryptography;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima2Pc98HudTests
{
    [Fact]
    public void CommandWindowScrollsFiveRowsWithTheirArrows()
    {
        var window = new Ultima2CommandWindow(pc98: true);
        window.BeginArrowPrompt();
        Assert.Equal((1, 4), (window.Column, window.Row));
        window.Write("NORTH");
        window.BeginArrowPrompt();
        window.BeginArrowPrompt(); // An untouched prompt stays on its line.

        var lines = window.Lines.Select(line => line.TrimEnd()).ToArray();
        Assert.Equal(5, lines.Length);
        Assert.Equal($"{Ultima2CommandWindow.Arrow}NORTH", lines[3]);
        Assert.Equal($"{Ultima2CommandWindow.Arrow}", lines[4]);
        Assert.Equal((1, 4), (window.Column, window.Row));
    }

    [Fact]
    public void TheDosPromptInAMessageBecomesAnArrow()
    {
        var window = new Ultima2CommandWindow(pc98: true) { DosPrompt = "CMD: " };
        window.Write("LAUNCH\rCMD: ");
        var lines = window.Lines.Select(line => line.TrimEnd()).ToArray();
        Assert.Equal([" LAUNCH", $"{Ultima2CommandWindow.Arrow}"], lines[3..]);
        Assert.Equal((1, 4), (window.Column, window.Row));

        var dos = new Ultima2CommandWindow { DosPrompt = "CMD: " };
        dos.Write("LAUNCH\rCMD: ");
        Assert.Equal("CMD:", dos.Lines.Last().TrimEnd());
    }

    [Fact]
    public void CommandWindowCarriesWholeWordsAndTheirColorsWithoutReachingTheCounters()
    {
        var window = new Ultima2CommandWindow(pc98: true) { Width = 40 };
        window.Write(new string('A', 20) + " ");
        window.Write("BBBBBBBBBBBB", color: 2);

        var lines = window.Lines.Select(line => line.TrimEnd()).ToArray();
        Assert.Equal(" " + new string('A', 20), lines[3]);
        Assert.Equal(" BBBBBBBBBBBB", lines[4]);
        Assert.Equal(2, window.ColorAt(4, 1));
        Assert.Equal(Ultima2CommandWindow.White, window.ColorAt(3, 1));
        Assert.All(lines, line => Assert.True(line.Length <= 30));
    }

    [Fact]
    public void CommandWindowSplitsAWordLongerThanTheLine()
    {
        var window = new Ultima2CommandWindow(pc98: true);
        window.Write(new string('A', 35));
        var lines = window.Lines.Select(line => line.TrimEnd()).ToArray();
        Assert.Equal(" " + new string('A', 29), lines[3]);
        Assert.Equal(" AAAAAA", lines[4]);
    }

    [Fact]
    public void CommandWindowBreaksWhereADosSentenceFillsItsLine()
    {
        var window = new Ultima2CommandWindow(pc98: true);
        window.Write("HEADING\rA SENTENCE THAT FILLS THE ROW!THE NEXT ONE");
        var lines = window.Lines.Select(line => line.TrimEnd()).ToArray();
        Assert.Equal([" HEADING", " A SENTENCE THAT FILLS THE", " ROW!", " THE NEXT ONE"], lines[1..]);
    }

    // The digests are of 640 by 400 color indices drawn by the original's own routines (ultima2_pc98_hud_replay.py).
    [Fact]
    public void StarfieldMatchesTheOriginalThroughTrailsSweepAndSteering()
    {
        var stars = new Ultima2Pc98Starfield();
        stars.Reseed();
        Poll(Ultima2Pc98Starfield.LaunchTrailPolls, erase: false);
        Assert.Equal("5d3c4447fec48519260730573f92c51e25becee04830e0810896c7d23865b116", Digest());
        stars.Reseed();
        Poll(Ultima2Pc98Starfield.LaunchSweepPolls, erase: true);
        Assert.Equal("e89e70203b22dd9fd4cbb8f0c7f09632e5e2366ea150393692e0d2f907ad58cd", Digest());
        foreach (var heading in new[] { (110, 80), (210, 80), (160, 40), (160, 120), Ultima2Pc98Starfield.Ahead })
        {
            stars.Steer(heading);
            Poll(32, erase: true);
        }
        Assert.Equal("fa9d0b4351b6290c53c02fcaefa3fd3b48abdd314464cf8dc208da96e4fc875c", Digest());

        void Poll(int count, bool erase)
        {
            for (var poll = 0; poll < count; poll++)
                stars.Poll(erase);
        }

        string Digest()
        {
            var screen = new byte[Ultima2Pc98Art.ScreenWidth * Ultima2Pc98Art.ScreenHeight];
            for (var y = 0; y < Ultima2Pc98Art.ScreenHeight; y++)
            for (var x = 0; x < Ultima2Pc98Art.ScreenWidth; x++)
                screen[y * Ultima2Pc98Art.ScreenWidth + x] = Color(x, y);
            return Convert.ToHexStringLower(SHA256.HashData(screen));
        }

        byte Color(int x, int y) => (x, y) switch
        {
            ( >= 484 and < 492, >= 318) => 1,
            (_, >= 320) => (byte)(x is >= 482 and < 494 ? 7 : 0),
            (_, >= 318) => 7,
            ( >= 16 and < 624, >= 16 and < 304) => (byte)(stars[x / 2, y / 2] ? 7 : 0),
            ( >= 16 and < 624, 14 or 15 or 304 or 305) or (14 or 15 or 624 or 625, >= 16 and < 304) => 7,
            _ => (byte)(Math.Min(x, 639 - x) < CornerInset(y) ? 0 : 1)
        };

        static int CornerInset(int y) => y switch { < 2 => 12, < 4 => 8, < 6 => 6, < 8 => 4, < 12 => 2, _ => 0 };
    }

    [Fact]
    public void StatusSheetFillsTwoColumnsAndContinuesOnFurtherPages()
    {
        var payload = new byte[256];
        Array.Fill(payload, (byte)0x11);
        var character = Ultima2DosSave.Read(new MemoryStream(payload));
        var text = Text();

        var pages = Ultima2Pc98StatusSheet.Pages(text, character);

        Assert.Equal(3, pages.Count);
        Assert.All(pages, page => Assert.InRange(page.Count, 1, 26));
        Assert.All(pages.SelectMany(page => page), span => Assert.InRange(span.Row, 5, 17));
        Assert.All(pages.SelectMany(page => page), span => Assert.Equal(17, span.Text.Length));
        Assert.Equal(3, pages[0].Count(span => span.Color == 2));
        Assert.Equal((2, 5), (pages[1][0].Column, pages[1][0].Row));
        Assert.Contains(pages[0], span => span.Column == 21);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 3)]
    [InlineData(2, 4)]
    [InlineData(3, 6)]
    [InlineData(4, 7)]
    [InlineData(6, 2)]
    [InlineData(14, 7)]
    [InlineData(42, 7)]
    [InlineData(43, 5)]
    [InlineData(100, 1)]
    public void MapViewUsesOneColorForEachKindOfTile(int tile, byte color) =>
        Assert.Equal(color, Ultima2Pc98Canvas.MapViewColor(tile));

    [Fact]
    public void PunctuationCoversEveryAsciiMarkTheGlyphSetLacks()
    {
        for (var character = '!'; character <= '~'; character++)
            if (!char.IsAsciiLetterOrDigit(character) && character != '`')
                Assert.Contains((byte)1, Ultima2Pc98Punctuation.Glyph(character)!);
        Assert.Null(Ultima2Pc98Punctuation.Glyph('A'));
    }

    [Fact]
    public void DialogueLinesFitTheBox() =>
        Assert.All(Ultima2Pc98Canvas.DialogueLines("\rONE TWO THREE FOUR FIVE SIX SEVEN EIGHT\rNINE\r"),
            line => Assert.InRange(line.Length, 1, Ultima2Pc98Canvas.DialogueColumns));

    private static Ultima2DosSharedText Text()
    {
        string[] keys = ["Weapon", "Armour", "Spell", "Torches", "Keys", "Tools", "Level", "Male", "Female"];
        return new([], keys.ToDictionary(key => key, key => key + ": "), [], Names("W", 10), Names("A", 7), Names("S", 10),
            Names("I", 16), Names("T", 6), Names("R", 4), Names("P", 4));
    }

    private static string[] Names(string prefix, int count) =>
        Enumerable.Range(0, count).Select(index => prefix + index).ToArray();
}
