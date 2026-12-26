using OpenSosaria.Client;
using OpenSosaria.Core;
using OpenSosaria.Data;
using Xunit.Abstractions;

namespace OpenSosaria.Client.Tests;

/// <summary>Plays without a window over a module imported from the player's files. Without one there is nothing to test.</summary>
public sealed class Ultima4HostTests(ITestOutputHelper output)
{
    private const double Frame = 1.0 / 60;

    internal sealed class Files(Ultima4DosModule module) : IUltima4Files
    {
        internal Ultima4DosModule Module => module;
        internal Dictionary<string, byte[]> Written { get; } = [];
        public byte[] Read(string name) => Written.TryGetValue(name, out var bytes) ? [.. bytes] : module.OriginalFile(name)!;
        public void Write(string name, ReadOnlySpan<byte> content) => Written[name] = content.ToArray();
    }

    internal static (Ultima4Host Host, Files Files, Ultima4Screen Screen)? Start(int seed = 4, Ultima4AmigaSound? amiga = null)
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U4_MODULE") is not { } directory)
            return null;
        var module = Ultima4DosModule.Load(directory);
        var (files, random, screen) = (new Files(module), new Random(seed), new Ultima4Screen(module.Font(), module.Tiles()));
        return (new(module, files, screen, periods => Ultima4Speaker.Length(periods, 8), () => [.. Enumerable.Repeat((byte)(seed * 37), 16)], () => (byte)random.Next(256), amiga),
            files, screen);
    }

    private static void Run(Ultima4Host host, double seconds)
    {
        for (var time = 0.0; time < seconds; time += Frame)
            host.Advance(Frame);
    }

    private static void RunUntil(Ultima4Host host, Func<bool> isReached, string what, Action? eachSecond = null)
    {
        for (var second = 0; second < 600; second++)
        {
            for (var frame = 0; frame < 60; frame++)
            {
                if (isReached())
                    return;
                host.Advance(Frame);
            }
            eachSecond?.Invoke();
        }
        Assert.Fail($"Not reached in ten minutes: {what}. {host.Failure}");
    }

    private static bool Asks(Ultima4Host host, Ultima4TitleInput input) =>
        host.Title is { Waiting: Ultima4TitleWait.Key } title && title.Expects == input;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NewGame_WithTheKeysOffered_ReachesBritanniaAndGoesOn(bool withAmigaSound)
    {
        using var amiga = withAmigaSound ? new Ultima4AmigaSound(Ultima4AmigaSoundTests.Audio()) : null;
        if (Start(amiga: amiga) is not var (host, files, screen))
            return;
        void PressSpace() => host.Type(Ultima3Keys.Space);
        RunUntil(host, () => Asks(host, Ultima4TitleInput.Menu), "menu", PressSpace);
        CheckSong('O');
        host.Type(Ultima3Keys.ForCharacter('i')!.Value);
        RunUntil(host, () => Asks(host, Ultima4TitleInput.Name), "name", PressSpace);
        CheckSong(null);
        foreach (var letter in "Ann\r")
            host.Type(Ultima3Keys.ForCharacter(letter)!.Value);
        RunUntil(host, () => Asks(host, Ultima4TitleInput.Sex), "sex");
        host.Type(Ultima3Keys.ForCharacter('f')!.Value);
        // Each question takes an answer; the pages of the story and the cards take any key.
        RunUntil(host, () => host.Session is not null, "Britannia", () =>
        {
            if (host.Title is { } title)
                host.Type(Ultima4Choices.For(title.Expects, true)[0].Key);
        });
        Assert.Equal(["MONSTERS.SAV", "PARTY.SAV"], files.Written.Keys.Order());

        var session = host.Session!;
        RunUntil(host, () => session.Waiting == Ultima4Wait.Command, "command");
        CheckSong('O');
        var before = screen.Pixels.ToArray();
        Run(host, 2);
        Assert.False(screen.Pixels.SequenceEqual(before), "The view must move while the player thinks.");
        var moves = session.Party.Moves;
        host.Type(Ultima3Keys.Space);
        Run(host, 3);
        Assert.Equal(moves + 1, session.Party.Moves);
        // The turn passes by itself after the program's 25 seconds.
        Run(host, Ultima4Session.IdleSeconds - 4);
        Assert.Equal(moves + 1, session.Party.Moves);
        Run(host, 6);
        Assert.Equal(moves + 2, session.Party.Moves);
        Assert.Null(host.Failure);

        void CheckSong(char? set)
        {
            if (amiga is null)
                return;
            // The host shows and plays what the rules have done a little later.
            Run(host, 0.1);
            amiga.RenderFrame(new short[2]);
            Assert.Equal(set, amiga.Song?.Set);
        }
    }

    [Fact]
    public void LoadGame_WithoutAParty_GoesBackToTheTitle()
    {
        if (Start() is not var (host, files, _))
            return;
        files.Written["PARTY.SAV"] = new byte[502];
        host.LoadGame();
        Assert.Null(host.Session);
        Assert.Null(host.Title);
        RunUntil(host, () => host.Title is not null, "title");
    }

    [Fact]
    public void Failure_OfTheFiles_IsToldAndEndsTheGameOnly()
    {
        if (Start() is not var (host, files, _))
            return;
        files.Written["PARTY.SAV"] = [];
        host.LoadGame();
        Run(host, 1);
        Assert.NotNull(host.Failure);
        host.ShowTitle();
        Assert.Null(host.Failure);
        Assert.NotNull(host.Title);
    }

    /// <summary>
    /// The last altar of the Abyss, the chamber of the Codex and the ending, from a saved game. Name a directory in
    /// OPENSOSARIA_U4_ENDING_SCREENS to look at the screens, one for each time that something is awaited.
    /// </summary>
    [Fact]
    public void Ending_PlaysFromTheLastAltarToTheLastPage()
    {
        const int abyss = 24, last = 7, side = 8, altar = 0xB0;
        if (Start() is not var (host, files, screen))
            return;
        var text = files.Module.GameText();
        var cells = files.Module.OriginalFile(text["dungeon-file", abyss - 17])!.AsSpan(0, last * 64 + 64).ToArray();
        var at = Array.IndexOf(cells, (byte)altar, last * 64) - last * 64;
        var party = new Ultima4Party(RichParty(files, abyss - 1, isInside: true)) { X = (byte)(at % side), Y = (byte)(at / side), Level = last };
        var karma = party.Karma;
        for (var i = 0; i < karma.Count; i++)
            karma[i] = 0;
        (files.Written["PARTY.SAV"], files.Written["DNGMAP.SAV"]) = (party.ToFile(), cells);
        host.LoadGame();

        var pictures = 0;
        void Look()
        {
            if (Environment.GetEnvironmentVariable("OPENSOSARIA_U4_ENDING_SCREENS") is not { } directory)
                return;
            var pixels = screen.Pixels.ToArray().SelectMany(pixel => new[] { screen.Colours[pixel].Red, screen.Colours[pixel].Green, screen.Colours[pixel].Blue });
            File.WriteAllBytes(Path.Combine(directory, $"{pictures++:000}.ppm"),
                [.. System.Text.Encoding.ASCII.GetBytes($"P6 {Ultima4Screen.Width} {Ultima4Screen.Height} 255\n"), .. pixels]);
        }
        void Answer(string line)
        {
            RunUntil(host, () => host.Failure is not null || host.Session is { Waiting: Ultima4Wait.Key }, line);
            Assert.Null(host.Failure);
            // Keys are lost while the game still draws, as in the original.
            Run(host, 3);
            Look();
            foreach (var letter in line + "\r")
            {
                host.Type(Ultima3Keys.ForCharacter(letter)!.Value);
                Run(host, 0.5);
            }
        }
        RunUntil(host, () => host.Failure is not null || host.Session is { Waiting: Ultima4Wait.Command }, "command");
        Run(host, 5);
        Look();
        host.Type(Ultima3Keys.ForCharacter('u')!.Value);
        Run(host, 0.5);
        Answer("stone");
        Answer(text["virtue-name", last]);
        Answer(text["stone-colour", last]);
        Answer(text["codex-password"]);
        for (var i = 0; i < Ultima4Party.Virtues; i++)
            Answer(text["virtue-name", i]);
        for (var i = 0; i < 3; i++)
            Answer(text["codex-principle", i]);
        // The pages before and after the last question turn by themselves.
        RunUntil(host, () => host.Failure is not null || host.Session is { Waiting: Ultima4Wait.Key }, "last question");
        Answer(text["codex-infinity"]);
        RunUntil(host, () => host.Failure is not null || host.HasEnded, "the end", Look);
        Assert.Null(host.Failure);
        Assert.True(host.Session!.HasEnded);
        Look();
    }

    /// <summary>
    /// Plays at random from each place with nothing but the keys that the mouse and the gamepad are offered. Every wait must
    /// have a way on, and everything that is reported must be something the screen can show.
    /// </summary>
    [Fact]
    public void OfferedKeys_AreEnoughAtEveryWait()
    {
        const int cases = 64, keysInCase = 250, places = 32, firstDungeon = 16, dungeons = 8;
        var kinds = new SortedDictionary<string, int>();
        for (var seed = 0; seed < cases; seed++)
        {
            if (Start(seed) is not var (host, files, _))
                return;
            var random = new Random(seed);
            var place = seed % places;
            files.Written["PARTY.SAV"] = RichParty(files, place, isInside: seed >= places && place is >= firstDungeon and < firstDungeon + dungeons);
            host.LoadGame();
            for (var typed = 0; typed < keysInCase; typed++)
            {
                RunUntil(host, () => host.Failure is not null || host.HasEnded || host.Session is null ||
                    Ultima4Choices.For(host, true).Length > 0, $"a choice in case {seed}");
                Assert.True(host.Failure is null, $"case {seed}, key {typed}: {host.Failure}");
                if (host.Session is not { Waiting: not Ultima4Wait.None } session)
                    break;
                var kind = $"{session.Waiting} {session.Expects}";
                kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
                var choices = Ultima4Choices.For(host, true);
                var enters = session is { Waiting: Ultima4Wait.Command, Scene: Ultima4Scene.Outdoors } && random.Next(8) == 0;
                // Every second line of text is ended, so that not all the time goes to spelling.
                var ends = session.Expects is Ultima4Input.Text or Ultima4Input.Number && random.Next(4) == 0;
                host.Type(enters ? Ultima3Keys.ForCharacter('e')!.Value : ends ? Ultima3Keys.Enter : choices[random.Next(choices.Length)].Key);
                Run(host, 0.1);
            }
        }
        output.WriteLine(string.Join(", ", kinds.Select(kind => $"{kind.Key}: {kind.Value}")));
        // Answers with yes or no and numbers are too far into a conversation to be reached by chance.
        foreach (var input in Enum.GetValues<Ultima4Input>().Except([Ultima4Input.YesNo, Ultima4Input.Number]))
            Assert.Contains(kinds.Keys, kind => kind.EndsWith($" {input}", StringComparison.Ordinal));
        foreach (var wait in Enum.GetValues<Ultima4Wait>().Where(wait => wait is not (Ultima4Wait.None or Ultima4Wait.Delay)))
            Assert.Contains(kinds.Keys, kind => kind.StartsWith($"{wait} ", StringComparison.Ordinal));
    }

    private static byte[] RichParty(Files files, int place, bool isInside)
    {
        const ushort plenty = 90, health = 700;
        var tables = files.Module.GameTables();
        var party = new Ultima4Party(files.Module.OriginalFile("PARTY.NEW"))
        {
            Size = 8, Food = 200_000, Gold = 9000, Torches = plenty, Gems = plenty, Keys = plenty, Sextants = 1, Items = 0xFFFF,
            Stones = 0xFF, Runes = 0xFF, Transport = 0x1F, X = tables["place-x"][place], Y = tables["place-y"][place]
        };
        var (mixtures, reagents) = (party.Mixtures, party.Reagents);
        foreach (var member in party.Members)
            (member.HitPoints, member.MaximumHitPoints, member.MagicPoints) = (health, health, 50);
        for (var i = 0; i < mixtures.Count; i++)
            mixtures[i] = plenty;
        for (var i = 0; i < reagents.Count; i++)
            reagents[i] = plenty;
        if (isInside)
            (party.OtherX, party.OtherY, party.X, party.Y, party.Location, party.Level, party.Facing, party.Lit) =
                (party.X, party.Y, 1, 1, (ushort)(place + 1), 0, 1, 200);
        return party.ToFile();
    }
}
