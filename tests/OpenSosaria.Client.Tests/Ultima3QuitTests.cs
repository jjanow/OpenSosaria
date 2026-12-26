using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>Quit on the surface leads to the party program's main menu, and Journey Onward goes on from there.</summary>
public sealed class Ultima3QuitTests
{
    private const ushort Quit = 0x1051, East = 0x4D00, Enter = 0x1C0D, Space = 0x3920;

    [Fact]
    public void QuitLeadsToTheMainMenuAndTheJourneyGoesOnFromThere()
    {
        var directory = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_MODULE");
        if (directory is null)
            return;
        var module = Ultima3DosModule.Load(directory);
        var files = new Files(module);
        var screen = new Ultima3Screen(module.Font(), new(module.Tiles()));
        var title = new Ultima3TitleSequence(screen, Ultima3TitleArt.Load(module), () => false, () => 0);

        // The usual way: title, request for the disk, view, main menu.
        title.Finish();
        var usual = new Ultima3Startup(files, module.StartupText());
        screen.Write(usual.Screen);
        usual.Press(Space);
        screen.Write(usual.Screen);
        usual.Press(Space);
        screen.Write(usual.Screen);
        var menu = screen.CgaDigest();

        var keys = new Keys(East, Quit);
        var journey = Begin(keys);
        var steps = 0;
        while (journey.Advance(0))
            Assert.True(++steps < 10_000);
        Assert.True(journey.Session.HasQuit);
        Assert.Empty(keys.Left);
        var (x, y) = (journey.Session.X, journey.Session.Y);
        Assert.NotEqual(menu, screen.CgaDigest());

        title.Finish();
        var again = new Ultima3Startup(files, module.StartupText(), atMenu: true);
        screen.Write(again.Screen);
        Assert.Equal(menu, screen.CgaDigest());

        again.Press(0x244A);
        again.Press(Enter);
        Assert.Equal(Ultima3StartupStage.Journey, again.Stage);
        var resumed = Begin(new());
        Assert.Equal((x, y, Ultima3Wait.Command), (resumed.Session.X, resumed.Session.Y, resumed.Session.Waiting));

        Ultima3Journey Begin(Keys typed) => new(module.CreateSession(files, new byte[16]), screen, module.GameText(), typed,
            name => module.OriginalFile(name)!, _ => { }, _ => { });
    }

    /// <summary>The Amiga's songs: Sosaria's, the plan's with Sosaria's after it, and Sosaria's again.</summary>
    [Fact]
    public void TheAmigaSongsFollowTheGameAndNothingMovesBehindThePage()
    {
        var directory = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_AMIGA_MODULE");
        if (directory is null)
            return;
        var module = Ultima3DosModule.Load(directory);
        var (art, _) = Ultima3AmigaPresentation.Load(directory)!.Value;
        var files = new Files(module, gems: 1);
        var screen = new Ultima3AmigaScreen(art, () => 0);
        new Ultima3AmigaTitle(screen, art, () => false).Finish();
        var keys = new Keys();
        var journey = new Ultima3Journey(module.CreateSession(files, new byte[16], forAmiga: true), screen, module.GameText(), keys,
            name => module.OriginalFile(name)!, _ => { }, _ => { }, art);
        var songs = new Ultima3AmigaSongs();
        Assert.Equal([(1, 1)], Play());
        Assert.Equal([(10, 1)], Play(0x1950, 0x0231));
        Assert.Equal([(1, 1)], Play(Space));
        Play(0x2C5A, 0x0231);
        var page = screen.Pixels.ToArray();
        Play();
        Assert.Equal(page, screen.Pixels.ToArray());
        Play(Space);
        Assert.NotEqual(page, screen.Pixels.ToArray());

        List<(int, int)> Play(params ushort[] typed)
        {
            foreach (var key in typed)
                keys.Left.Enqueue(key);
            var asked = new List<(int, int)>();
            for (var step = 0; step < 60; step++)
            {
                journey.Advance(0);
                if (songs.Next(journey) is { } song)
                    asked.Add(song);
            }
            Assert.Empty(keys.Left);
            return asked;
        }
    }

    internal sealed class Keys(params ushort[] keys) : IUltima3Keyboard
    {
        public Queue<ushort> Left { get; } = new(keys);
        public bool HasKey() => Left.Count > 0;
        public ushort Read() => Left.Dequeue();
        public void Forget() { }
    }

    internal sealed class Files : IUltima3Files
    {
        private readonly Ultima3DosModule module;
        private readonly Dictionary<string, byte[]> saved = [];

        internal Files(Ultima3DosModule module, byte gems = 0)
        {
            const byte east = 44, south = 20;
            this.module = module;
            var party = new byte[Ultima3Party.Length];
            (party[0], party[7], party[8], party[9], party[10]) = (63, 1, east, south, 1);
            party[18] = (byte)'A';
            party[18 + 0x11] = (byte)'G';
            party[18 + 0x25] = gems;
            (party[18 + 0x1A], party[18 + 0x1B], party[18 + 0x21], party[18 + 0x22]) = (0x99, 0x01, 0x99, 0x01);
            saved["PARTY.ULT"] = party;
            // One foe-free map, so that nothing keeps the party from quitting.
            var map = module.OriginalFile("SOSARIA.ULT")!.ToArray();
            map.AsSpan(0x1180, 32).Clear();
            saved["SOSARIA.ULT"] = map;
        }

        public byte[] Read(string file) => saved.TryGetValue(file, out var data) ? [.. data] : module.OriginalFile(file)!;
        public void Write(string file, ReadOnlySpan<byte> content) => saved[file] = content.ToArray();
    }
}
