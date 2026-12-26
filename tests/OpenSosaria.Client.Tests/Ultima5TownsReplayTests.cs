using System.Runtime.InteropServices;
using OpenSosaria.Core;
using OpenSosaria.Data;
using Xunit.Abstractions;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// Plays with the FM Towns pack of a module in OPENSOSARIA_U5_MODULE. With a folder in OPENSOSARIA_U5_TOWNS_SHOTS the screens are written there,
/// 640 by 480 with four bytes a pixel, for a comparison with the original; *.SAV files there are
/// games to start from. OPENSOSARIA_U5_TOWNS_FONT can name a dump of the machine's letters.
/// </summary>
public sealed class Ultima5TownsReplayTests(ITestOutputHelper output)
{
    private static string? Shots => Environment.GetEnvironmentVariable("OPENSOSARIA_U5_TOWNS_SHOTS");

    private static (Ultima5Host Host, Ultima5HostTests.Files Files, Ultima5TownsDisplay Display)? Start()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE") is not { } directory || !Ultima5TownsPresentation.HasPack(directory))
            return null;
        var module = Ultima5DosModule.Load(directory);
        var files = new Ultima5HostTests.Files(module);
        var display = (Ultima5TownsDisplay)Ultima5Graphics.Display(Ultima5PresentationChoice.Automatic, module, directory,
            Environment.GetEnvironmentVariable("OPENSOSARIA_U5_TOWNS_FONT"));
        return (new(module, files, display, _ => { }), files, display);
    }

    /// <summary>A corridor that changes, and death, replace only the view. The frame and the party's window stay.</summary>
    [Fact]
    public void What_appears_in_the_view_leaves_the_rest_of_the_screen()
    {
        const int dungeon = 0x21, noon = 12, viewRight = 368;
        if (Start() is not var (host, files, display))
        {
            output.WriteLine("skipped: no module with an FM Towns pack");
            return;
        }
        var module = Ultima5DosModule.Load(Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE")!);
        files.Written["SAVED.GAM"] = Ultima5PaceTests.Party(module, dungeon, noon);
        files.Written["SAVED.OOL"] = new byte[0x200];
        host.LoadGame();
        Ultima5HostTests.Settle(host);
        Ultima5HostTests.Pass(host, 2);
        uint[] before = new uint[Ultima5TownsScreen.Width * Ultima5TownsScreen.Height], after = new uint[before.Length];
        display.Paint(before);
        host.Perform(session => session.DissolveView());
        Ultima5HostTests.Pass(host, 0.5);
        display.Paint(after);
        Assert.Null(host.Failure);
        var beside = Enumerable.Range(0, before.Length).Where(place => place % Ultima5TownsScreen.Width > viewRight).ToArray();
        Assert.True(beside.Select(place => before[place]).Distinct().Count() > 1);
        Assert.All(beside, place => Assert.Equal(before[place], after[place]));
    }

    /// <summary>
    /// The FM Towns program does not wait for the speaker and its pauses are empty, as monitor points in the original showed. With the pack's sounds the game
    /// goes on at once. When the pack has none the speaker plays and all keeps its time.
    /// </summary>
    [Fact]
    public void What_the_speaker_does_takes_no_time_with_sounds_of_the_pack()
    {
        const double longest = 1;
        if (Start() is not var (_, files, display))
        {
            output.WriteLine("skipped: no module with an FM Towns pack");
            return;
        }
        var module = Ultima5DosModule.Load(Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE")!);
        files.Written["SAVED.GAM"] = Ultima5PaceTests.Party(module, 0, 12);
        files.Written["SAVED.OOL"] = new byte[0x200];
        Assert.True(GoesOn(new(module, files, display, _ => { }, _ => { }), "sweep", 1, 3000, 50000, 1, 4400));
        Assert.True(GoesOn(new(module, files, display, _ => { }, _ => { }), "spell", 8));
        Assert.True(GoesOn(new(module, files, display, _ => { }, _ => { }), "noise", 20000, 60000, 1));
        Assert.True(GoesOn(new(module, files, display, _ => { }, _ => { }), "tone", 3000, 165));
        Assert.False(GoesOn(new(module, files, display, _ => { }), "spell", 8));
        Assert.False(GoesOn(new(module, files, display, _ => { }), "tone", 3000, 165));
        Assert.False(GoesOn(new(module, files, display, _ => { }), "sweep", 1, 3000, 50000, 1, 4400));
        Assert.False(GoesOn(new(module, files, new Ultima5Display(module, Ultima5PresentationChoice.Dos), _ => { }), "sweep", 1, 3000, 50000, 1, 4400));

        // Whether the waiting loop has turned within a second of a sweep that takes the speaker two.
        static bool GoesOn(Ultima5Host host, string sound, params int[] numbers)
        {
            host.LoadGame();
            Ultima5HostTests.Settle(host);
            Ultima5HostTests.Pass(host, 2);
            host.Perform(session => session.RunSound(sound, numbers));
            var shown = host.Session.CursorStep;
            Ultima5HostTests.Pass(host, longest);
            Assert.Null(host.Failure);
            return host.Session.CursorStep != shown;
        }
    }

    /// <summary>A spell turns the view over for 76 ms in the original, about five pictures of the screen. It must not go unseen.</summary>
    [Fact]
    public void A_spells_flash_is_seen()
    {
        const int viewCorner = 90 * Ultima5TownsScreen.Width + 20;
        if (Start() is not var (_, files, display))
            return;
        var module = Ultima5DosModule.Load(Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE")!);
        files.Written["SAVED.GAM"] = Ultima5PaceTests.Party(module, 0, 12);
        files.Written["SAVED.OOL"] = new byte[0x200];
        Ultima5Host host = new(module, files, display, _ => { }, _ => { });
        host.LoadGame();
        Ultima5HostTests.Settle(host);
        Ultima5HostTests.Pass(host, 2);
        var pixels = new uint[display.Width * display.Height];
        display.Paint(pixels);
        // A black pixel of the ground is white while the view is turned over.
        var place = Array.FindIndex(pixels, viewCorner, pixel => pixel == 0xFF000000);
        host.Perform(session => session.RunSound("spell", 8));
        var seen = 0;
        for (var picture = 0; picture < 60; picture++)
        {
            host.Advance(1 / 60.0);
            display.Paint(pixels);
            if (pixels[place] == 0xFFFFFFFF)
                seen++;
        }
        Assert.InRange(seen, 3, 6);
    }

    /// <summary>A hit has no pause of its own in this edition, but must stay for several pictures of the screen, and go again.</summary>
    [Fact]
    public void A_hit_is_seen()
    {
        if (Start() is not var (_, files, display))
            return;
        var module = Ultima5DosModule.Load(Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE")!);
        files.Written["SAVED.GAM"] = Ultima5PaceTests.Party(module, 0, 12);
        files.Written["SAVED.OOL"] = new byte[0x200];
        Ultima5Host host = new(module, files, display, _ => { }, _ => { });
        host.LoadGame();
        Ultima5HostTests.Settle(host);
        Ultima5HostTests.Pass(host, 2);
        host.Perform(session => session.RunShared("flash", [session.State.Y, session.State.X], ""));
        List<bool> marked = [];
        uint[]? plain = null;
        for (var picture = 0; picture < 60; picture++)
        {
            host.Advance(1 / 60.0);
            var pixels = new uint[display.Width * display.Height];
            display.Paint(pixels);
            var cell = MiddleOfView(pixels, display.Width);
            marked.Add(!cell.SequenceEqual(plain ??= cell));
        }
        Assert.InRange(marked.Count(mark => mark), 4, 10);
        Assert.False(marked[^1]);
    }

    /// <summary>The cell of the party, in the middle of the view's eleven.</summary>
    private static uint[] MiddleOfView(uint[] pixels, int width)
    {
        const int cell = 32, left = 16 + 5 * cell, top = 80 + 5 * cell;
        return [.. Enumerable.Range(top, cell).SelectMany(y => pixels.AsSpan(y * width + left, cell).ToArray())];
    }

    /// <summary>
    /// From the moongate's sound to the song the original takes 0.77 s without the time in which it reads its disc: a view, the party that goes pair by pair,
    /// another view, and no pauses while the gate sinks. The speaker's edition takes over four seconds.
    /// </summary>
    [Fact]
    public void A_moongate_takes_the_time_of_its_edition()
    {
        const byte gate = 0xDC;
        const int stoneLocations = 0x5840, stones = 8;
        if (Start() is not var (_, files, display))
            return;
        var module = Ultima5DosModule.Load(Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE")!);
        files.Written["SAVED.GAM"] = Ultima5PaceTests.Party(module, 0, 12);
        files.Written["SAVED.OOL"] = new byte[0x200];
        var clock = 0.0;
        double? began = null, sang = null;
        Ultima5Host host = new(module, files, display, _ => { }, value =>
        {
            if (value is Ultima5SweepEvent)
                began = clock;
            if (value is Ultima5MusicEvent && began is not null)
                sang ??= clock;
        });
        host.LoadGame();
        Ultima5HostTests.Settle(host);
        Ultima5HostTests.Pass(host, 2);
        // The saved game has no moonstones in the ground, so that a day's turns are short.
        for (var stone = 0; stone < stones; stone++)
            host.Session.State.At(stoneLocations + stone) = 0;
        host.Session.State.Cell(host.Session.State.Y, host.Session.State.X) = gate;
        host.Perform(session => session.EnterGate());
        for (; clock < 5 && sang is null; clock += 1 / 60.0)
            host.Advance(1 / 60.0);
        Assert.Null(host.Failure);
        Assert.InRange(sang!.Value - began!.Value, 0.7, 0.9);
    }

    private static void Save(Ultima5TownsDisplay display, string name)
    {
        var pixels = new uint[display.Width * display.Height];
        display.Paint(pixels);
        Assert.Contains(pixels, pixel => pixel != 0xFF000000);
        if (Shots is { } folder)
            File.WriteAllBytes(Path.Combine(folder, name + ".rgba"), MemoryMarshal.AsBytes(pixels.AsSpan()));
    }

    [Fact]
    public void Shows_the_title_the_story_and_the_creation()
    {
        if (Start() is not var (host, files, display))
        {
            output.WriteLine("skipped: no module with an FM Towns pack");
            return;
        }
        for (var second = 0; second < 90 && host.Session.Expects != Ultima5Input.List; second++)
        {
            Ultima5HostTests.Pass(host, 1);
            if (second is >= 3 and <= 12)
                Save(display, $"opening-{second}");
            if (second > 14 && host.Session.Waiting == Ultima5Wait.Look)
                host.Type(' ');
        }
        void Type(string keys)
        {
            foreach (var key in keys)
            {
                Ultima5HostTests.Pass(host, 1);
                host.Type(key);
                Ultima5HostTests.Settle(host);
                Ultima5HostTests.Pass(host, 1);
                Assert.Null(host.Failure);
            }
        }
        Save(display, "menu");
        Type("a");
        for (var page = 0; page < 8; page++, Type(" "))
            Save(display, $"thanks-{page}");
        Assert.Equal(Ultima5Input.List, host.Session.Expects);
        Save(display, "menu-again");
        Type("u");
        for (var page = 0; page < 21; page++, Type(" "))
            Save(display, $"story-{page:00}");
        Assert.Equal(Ultima5Input.List, host.Session.Expects);
        Type("cAVATAR");
        Save(display, "name");
        Type("\r");
        Save(display, "sex");
        Type("m");
        Save(display, "gypsy");
        Type(" ");
        Save(display, "question");
        for (var question = 0; question < 7; question++)
            Type("a");
        Save(display, "end-1");
        Type(" ");
        Save(display, "end-2");
        Type(" ");
        Assert.Equal(Ultima5Input.List, host.Session.Expects);
        Assert.Contains("SAVED.GAM", files.Written.Keys);
        Type("j");
        Save(display, "room");
        Type("z");
        Save(display, "room-z");
        Type("\r");
        Save(display, "room-status");
    }

    [Fact]
    public void Shows_the_ending_the_transfer_and_the_show()
    {
        if (Start() is not var (host, _, display))
            return;
        for (var page = 0; page < 7; page++)
        {
            display.Show(new Ultima5SceneEvent(Ultima5Scene.Ending, page));
            display.Show(new Ultima5DrawEvent(Ultima5Drawing.CopyPage, 1, 0));
            Save(display, $"ending-{page}");
        }
        host.Restart(' ');
        for (var second = 0; second < 40 && host.Session.Expects != Ultima5Input.List; second++)
        {
            Ultima5HostTests.Pass(host, 1);
            if (host.Session.Waiting == Ultima5Wait.Look)
                host.Type(' ');
        }
        host.Type('r');
        foreach (var second in (int[])[4, 12, 20])
        {
            Ultima5HostTests.Pass(host, second);
            Save(display, $"show-{second}");
        }
        host.Type(' ');
        Ultima5HostTests.Settle(host);
        host.Type('t');
        Ultima5HostTests.Settle(host);
        Ultima5HostTests.Pass(host, 1);
        Save(display, "transfer");
    }

    private static Ultima5Session? Session(Ultima5Layout layout, byte[]? party = null)
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE") is not { } directory)
            return null;
        var module = Ultima5DosModule.Load(directory);
        var files = new Ultima5HostTests.Files(module);
        if (party is not null)
            files.Written["PARTY.SAV"] = party;
        var session = module.CreateSession(files, 1, layout: layout);
        files.Read("INIT.GAM").AsSpan(0, Ultima5State.SaveLength).CopyTo(session.State.Save);
        "Thomas\0"u8.CopyTo(session.State.Save.AsSpan(2));
        return session;
    }

    /// <summary>Runs a routine with these keys and gives the lines it wrote before each, as "row:column:text", and whether a cursor turned.</summary>
    private static List<(string[] Lines, bool HasCursor)> Lines(Ultima5Session session, Func<Task> routine, string keys)
    {
        List<(string[], bool)> pages = [];
        session.Start(routine);
        foreach (var key in keys + "\0")
        {
            if (session.Waiting != Ultima5Wait.None)
                session.Tick();
            var letters = session.TakeEvents().OfType<Ultima5CharacterEvent>().ToArray();
            List<string> lines = [];
            (int Row, int Column) next = (-1, -1);
            foreach (var letter in letters.Where(letter => letter.Code >= ' '))
            {
                if ((letter.Row, letter.Column) != next)
                    lines.Add($"{letter.Row}:{letter.Column}:");
                lines[^1] += (char)letter.Code;
                next = (letter.Row, letter.Column + 1);
            }
            pages.Add(([.. lines], letters.Any(letter => letter.Code < ' ')));
            if (key != 0)
                session.Press(key);
        }
        return pages;
    }

    /// <summary>The program counts a line's end as letters of it when it centres.</summary>
    [Theory]
    [InlineData(Ultima5Layout.FmTowns, "2:11:the Fifth Day of", "8:10:Thomas the Avatar")]
    [InlineData(Ultima5Layout.Dos, "2:12:the Fifth Day of", "8:11:Thomas the Avatar")]
    public void The_certificates_lines_are_centred_as_in_their_edition(Ultima5Layout layout, string day, string name)
    {
        if (Session(layout) is not { } session)
            return;
        var lines = Lines(session, () => session.RunEnding("pages"), "      ")[^1].Lines;
        Assert.Contains(day, lines);
        Assert.Contains(name, lines);
    }

    private static byte[] FormerAvatar(byte strength)
    {
        var party = new byte[502];
        void Word(int at, int value) => BitConverter.TryWriteBytes(party.AsSpan(at), (ushort)value);
        foreach (var (at, value) in new[] { (8, 800), (10, 800), (12, 9234), (14, strength), (16, 45), (18, 41) })
            Word(at, value);
        "Iolanthe"u8.CopyTo(party.AsSpan(28));
        (party[44], party[45], party[46]) = (0x0C, 3, (byte)'G');
        return party;
    }

    /// <summary>The places of the transfer's texts, read off the original's screens.</summary>
    [Fact]
    public void The_transfers_texts_stand_where_the_original_has_them()
    {
        if (Session(Ultima5Layout.FmTowns, FormerAvatar(50)) is not { } session)
            return;
        var pages = Lines(session, () => session.RunTitle("transfer"), "a yn ");
        Assert.Equal((false, false, true), (pages[0].HasCursor, pages[1].HasCursor, pages[2].HasCursor));
        foreach (var line in new[] { "11:17:Found:", "12:17:Iolanthe", "13:10:a level 8 Female ", "15:17:STR: 50", "17:17:INT: 41", "20:10:Iolanthe is an Avatar." })
            Assert.Contains(line, pages[1].Lines);
        foreach (var line in new[] { "3:7:Iolanthe", "15:9:Avatar" })
            Assert.Contains(line, pages[2].Lines);
        Assert.Contains("21:3:Experience has been converted", pages[5].Lines);
    }

    [Fact]
    public void The_transfers_refusal_runs_on()
    {
        if (Session(Ultima5Layout.FmTowns, FormerAvatar(99)) is not { } session)
            return;
        var lines = Lines(session, () => session.RunTitle("transfer"), "a")[1].Lines;
        Assert.Equal(["5:0", "7:0", "9:14", "10:0", "13:11", "14:0"], lines.Select(line => string.Join(':', line.Split(':')[..2])));
        // The first line is filled up with one space more than the DOS edition's.
        Assert.Contains("   ", lines[0]);
    }

    /// <summary>
    /// Figures come and go while the show's script runs on, a quarter at each turn. The three that go together follow each other after a turn, so that only
    /// the last is seen to the end. The flash of the bolt stands a cell above the one who is hit.
    /// </summary>
    [Fact]
    public void Figures_of_the_show_go_while_it_runs_on()
    {
        const int figures = 0x100, allTurns = 20_000;
        if (Session(Ultima5Layout.FmTowns) is not { } session)
            return;
        List<(int X, int Y, int Steps)> going = [];
        List<(int X, int Y)> flashes = [];
        session.Start(() => session.RunTitle("show"));
        for (var turn = 0; turn < allTurns && flashes.Count < 2; turn++)
        {
            var shown = session.TakeEvents().OfType<Ultima5DrawEvent>().ToArray();
            foreach (var part in shown.Where(value => value.Operation == Ultima5Drawing.Dissolve))
                if (part.Numbers[2] < figures)
                    if (part.Numbers[3] == 0)
                        going.Add((part.Numbers[0], part.Numbers[1], 1));
                    else
                        going[^1] = going[^1] with { Steps = part.Numbers[3] + 1 };
            flashes.AddRange(shown.Where(value => value is { Operation: Ultima5Drawing.Tile, Numbers: [_, 0] }).Select(value => (value.Numbers[0] & 0xFF, value.Numbers[0] >> 8)));
            session.Tick();
        }
        // The one of the first scene goes alone, then those of the third.
        Assert.Equal([(4, 9, 64), (4, 9, 128), (4, 9, 192), (4, 9, 256), (7, 7, 64), (5, 9, 128), (6, 8, 192), (6, 8, 256)], going.Take(8));
        Assert.Equal((10, 8), flashes[0]);
    }

    /// <summary>
    /// On the screen a figure that comes shows a quarter of its pairs at each turn, and one that follows goes on with the same pairs. It stands a row too
    /// high until the whole tile is drawn.
    /// </summary>
    [Fact]
    public void A_figure_of_the_show_comes_by_pairs_a_row_too_high()
    {
        if (Start() is not var (_, _, display))
            return;
        const int size = 32, left = 16, top = 112, row = 7, filled = 0x4F, steps = 0x100;
        const uint black = 0xFF000000;
        var pixels = new uint[display.Width * display.Height];
        display.Show(new Ultima5SceneEvent(Ultima5Scene.Title, 2));
        display.Paint(pixels);
        var before = pixels.ToArray();
        void Come(int column, int first, int end)
        {
            for (var step = first; step < end; step++)
                display.Show(new Ultima5DrawEvent(Ultima5Drawing.Dissolve, column, row, filled, step, 1) { IsInShow = true });
            display.Paint(pixels);
        }
        bool[] Shown(int column) => [.. Enumerable.Range(0, size * size)
            .Select(place => (top + row * size - 1 + place / size) * display.Width + left + column * size + place % size).Select(place => pixels[place] != before[place])];
        Come(3, 0, steps / 4);
        var quarter = Shown(3);
        Come(5, 0, steps / 2);
        var half = Shown(5);
        Assert.Equal(quarter, Shown(3));
        Assert.True(quarter.Count(shown => shown) is > 0 and < size * size / 4 + 1);
        Assert.All(Enumerable.Range(0, quarter.Length).Where(place => quarter[place]), place => Assert.True(half[place]));
        Assert.True(half.Count(shown => shown) > quarter.Count(shown => shown));
        Come(3, 0, steps);
        Assert.Contains(Enumerable.Range(0, size), column => pixels[(top + row * size - 1) * display.Width + left + 3 * size + column] != black);
    }

    /// <summary>The turning cursor stands behind the text of the ending's pages.</summary>
    [Fact]
    public void The_endings_pages_have_a_cursor_behind_the_text()
    {
        if (Start() is not var (_, _, display))
            return;
        const int left = 240, top = 288, size = 16;
        uint[] before = new uint[display.Width * display.Height], after = new uint[before.Length];
        display.Show(new Ultima5SceneEvent(Ultima5Scene.Ending, 0));
        display.Show(new Ultima5DrawEvent(Ultima5Drawing.CopyPage, 1, 0));
        display.Paint(before);
        display.Advance(1.0 / 60);
        display.Paint(after);
        var changed = Enumerable.Range(0, before.Length).Where(place => before[place] != after[place]).ToArray();
        Assert.NotEmpty(changed);
        Assert.All(changed, place => Assert.True(place % display.Width is >= left and < left + size && place / display.Width is >= top and < top + size));
    }

    /// <summary>The windows of the transfer stand where the original's program draws them.</summary>
    [Fact]
    public void The_transfers_windows_have_places_of_their_own()
    {
        if (Start() is not var (_, _, display))
            return;
        const uint black = 0xFF000000, blue = 0xFFFF0000, white = 0xFFFFFFFF;
        void Draw(Ultima5Drawing drawing, params int[] numbers) => display.Show(new Ultima5DrawEvent(drawing, numbers));
        display.Show(new Ultima5SceneEvent(Ultima5Scene.Title, 3));
        Draw(Ultima5Drawing.Colour, 1);
        Draw(Ultima5Drawing.Area, 168, 0, 174, 143, 0);
        Draw(Ultima5Drawing.Colour, 15);
        Draw(Ultima5Drawing.Line, 192, 7, 175, 7);
        var pixels = new uint[display.Width * display.Height];
        display.Paint(pixels);
        uint At(int x, int y) => pixels[y * display.Width + x];
        Assert.Equal((black, blue, blue, black, black), (At(335, 200), At(336, 64), At(349, 350), At(350, 200), At(349, 351)));
        Assert.Equal((blue, white, white, black, black), (At(349, 79), At(350, 79), At(383, 79), At(384, 79), At(360, 80)));
    }

    /// <summary>What the transfer tells next does not stand among the letters of what it told before.</summary>
    [Fact]
    public void The_transfers_messages_are_cleared()
    {
        if (Start() is not var (_, _, display))
            return;
        const uint black = 0xFF000000;
        const int column = 5, row = 21;
        display.Show(new Ultima5SceneEvent(Ultima5Scene.Title, 3));
        display.Show(new Ultima5CharacterEvent(row, column, (byte)'T', 15, 0, 0, Ultima5Style.Plain));
        var pixels = new uint[display.Width * display.Height];
        display.Paint(pixels);
        Assert.Contains(pixels, pixel => pixel != black);
        display.Show(new Ultima5DrawEvent(Ultima5Drawing.Colour, 0));
        display.Show(new Ultima5DrawEvent(Ultima5Drawing.Area, 24, 168, 303, 175, 0));
        display.Paint(pixels);
        Assert.All(pixels, pixel => Assert.Equal(black, pixel));
    }

    /// <summary>The sight covers what lies between its lines, what flies has a pen of two pixels, and a tile appears at once.</summary>
    [Fact]
    public void Fights_have_the_sight_the_flights_and_the_arrivals_of_the_original()
    {
        if (Start() is not var (_, _, display))
            return;
        const uint black = 0xFF000000, white = 0xFFFFFFFF;
        const int left = 16, top = 80, tile = 32, stones = 0x4F;
        var pixels = new uint[display.Width * display.Height];
        uint At(int x, int y) => pixels[(top + y) * display.Width + left + x];
        void Draw(Ultima5Drawing drawing, params int[] numbers) => display.Show(new Ultima5DrawEvent(drawing, numbers));
        display.Show(new Ultima5SceneEvent(Ultima5Scene.Frame, 1));
        display.Show(new Ultima5ViewEvent([.. Enumerable.Repeat((ushort)stones, Ultima5ViewEvent.Size * Ultima5ViewEvent.Size)]));
        display.Paint(pixels);
        var (before, beside) = (At(3 * tile + 14, 5 * tile + 6), At(4 * tile + 14, 5 * tile + 6));
        Assert.Equal(before, beside);
        display.Show(new Ultima5SightEvent(3, 5));
        display.Paint(pixels);
        Assert.Equal((black, black, white), (At(3 * tile + 14, 5 * tile + 6), At(3 * tile + 15, 5 * tile + 15), At(3 * tile + 4, 5 * tile + 12)));
        Assert.Equal(beside, At(4 * tile + 14, 5 * tile + 6));

        display.Show(new Ultima5FlightEvent(true));
        Draw(Ultima5Drawing.Colour, 15);
        Draw(Ultima5Drawing.Point, 8 + 16 * 7, 8 + 16 * 7);
        display.Show(new Ultima5FlightEvent(false));
        display.Paint(pixels);
        Assert.Equal((white, white), (At(7 * tile, 7 * tile), At(7 * tile + 1, 7 * tile + 1)));

        Draw(Ultima5Drawing.Tile, 1 << 8 | 1, 0x1D8);
        Draw(Ultima5Drawing.Dissolve, 2, 1, 0x1D8, 0, 1);
        display.Paint(pixels);
        for (var i = 0; i < tile * tile; i++)
            Assert.Equal(At(tile + i % tile, tile + i / tile), At(2 * tile + i % tile, tile + i / tile));
    }

    /// <summary>When the view trembles it moves up by three pixels and down again, and what comes in is black.</summary>
    [Fact]
    public void The_trembling_view_moves_whole()
    {
        if (Start() is not var (_, _, display))
            return;
        const int left = 16, top = 80, side = 352, rows = 3, stones = 0x4F;
        display.Show(new Ultima5SceneEvent(Ultima5Scene.Frame, 1));
        display.Show(new Ultima5ViewEvent([.. Enumerable.Repeat((ushort)stones, Ultima5ViewEvent.Size * Ultima5ViewEvent.Size)]));
        uint[] before = new uint[display.Width * display.Height], after = new uint[before.Length];
        display.Paint(before);
        for (var y = 8; y < 0xB4; y += 3)
            display.Show(new Ultima5DrawEvent(Ultima5Drawing.Scroll, 8, y, 0xB7, y + 4, -2));
        display.Paint(after);
        for (var y = top; y < top + side; y++)
            for (var x = left; x < left + side; x++)
                Assert.Equal(y < top + side - rows ? before[(y + rows) * display.Width + x] : 0xFF000000, after[y * display.Width + x]);
        for (var y = 0xB3; y >= 8; y -= 3)
            display.Show(new Ultima5DrawEvent(Ultima5Drawing.Scroll, 8, y, 0xB7, y + 4, 2));
        display.Paint(after);
        for (var y = top; y < top + side; y++)
            for (var x = left; x < left + side; x++)
                Assert.Equal(y >= top + rows ? before[y * display.Width + x] : 0xFF000000, after[y * display.Width + x]);
    }

    /// <summary>A pack without its pictures leaves the DOS edition's, and one without its sound leaves the speaker.</summary>
    [Theory]
    [InlineData("image/")]
    [InlineData("audio/")]
    public void Half_a_pack_is_no_failure(string missing)
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE") is not { } directory || !Ultima5TownsPresentation.HasPack(directory))
            return;
        var copy = Directory.CreateTempSubdirectory("sosaria-u5-half-").FullName;
        try
        {
            foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(copy, Path.GetRelativePath(directory, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
            var pack = Path.Combine(copy, "packs", Ultima5TownsPresentation.PackId, "pack.json");
            var content = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(pack))!;
            var resources = content["resources"]!.AsArray();
            foreach (var resource in resources.Where(resource => resource!["key"]!.GetValue<string>().StartsWith(missing, StringComparison.Ordinal)).ToArray())
                resources.Remove(resource);
            File.WriteAllText(pack, content.ToJsonString());
            var module = Ultima5DosModule.Load(copy);
            var display = Ultima5Graphics.Display(Ultima5PresentationChoice.Automatic, module, copy);
            Assert.Equal(missing == "audio/", display is Ultima5TownsDisplay);
            Assert.Equal(missing == "image/", Ultima5TownsAudio.Load(copy) is not null);
        }
        finally
        {
            Directory.Delete(copy, recursive: true);
        }
    }

    /// <summary>Rich parties at many places type what is offered, and nothing that is drawn may fail.</summary>
    [Fact]
    public void Draws_whatever_random_keys_lead_to()
    {
        const int parties = 10, keys = 250;
        for (var seed = 0; seed < parties; seed++)
        {
            if (Start() is not var (host, files, _))
                return;
            var random = new Random(seed);
            files.Written["SAVED.GAM"] = Ultima5HostTests.RichParty(Ultima5DosModule.Load(Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE")!), random, seed * 4 + 3);
            files.Written["SAVED.OOL"] = new byte[0x200];
            host.LoadGame();
            for (var key = 0; key < keys && !host.HasEnded; key++)
            {
                Ultima5HostTests.Settle(host);
                Assert.Null(host.Failure);
                var choices = Ultima5Choices.For(host.Session, true);
                if (choices.Length > 0)
                    host.Type(choices[random.Next(choices.Length)].Key);
            }
        }
    }

    /// <summary>Starts the games in the folder and types what stands behind the name's dash.</summary>
    [Fact]
    public void Shows_saved_games()
    {
        foreach (var path in Shots is { } folder ? Directory.EnumerateFiles(folder, "*.SAV") : [])
        {
            if (Start() is not var (host, files, display))
                return;
            var name = Path.GetFileNameWithoutExtension(path);
            files.Written["SAVED.GAM"] = File.ReadAllBytes(path)[..0x1060];
            files.Written["SAVED.OOL"] = new byte[0x200];
            host.LoadGame();
            Ultima5HostTests.Settle(host);
            Assert.Null(host.Failure);
            Ultima5HostTests.Pass(host, 1);
            foreach (var key in name.Split('-').Skip(1).FirstOrDefault() ?? "")
            {
                host.Type(key);
                Ultima5HostTests.Settle(host);
                Ultima5HostTests.Pass(host, 1);
            }
            Save(display, name);
        }
    }
}
