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
