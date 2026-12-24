using OpenSosaria.Client;
using OpenSosaria.Core;
using OpenSosaria.Data;
using Xunit.Abstractions;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// Plays Ultima V without a window over a module imported from the player's files. Name its directory in OPENSOSARIA_U5_MODULE; without
/// one there is nothing to test. OPENSOSARIA_U5_CASES sets how many parties play with random keys.
/// </summary>
public sealed class Ultima5HostTests(ITestOutputHelper output)
{
    private const double Frame = 1.0 / 60;
    private const int SaveStart = 0x55A6, Places = 40, FirstDungeon = 0x21;

    internal sealed class Files(Ultima5DosModule module) : IUltima5Files
    {
        internal Dictionary<string, byte[]> Written { get; } = [];
        public byte[] Read(string name) => Written.TryGetValue(name, out var bytes) ? [.. bytes] : module.OriginalFile(name == "SAVED.GAM" ? "INIT.GAM" : name) ?? [];
        public void Write(string name, ReadOnlySpan<byte> content) => Written[name] = content.ToArray();
    }

    internal static (Ultima5Host Host, Files Files, Ultima5Display Display, Ultima5DosModule Module)? Start(Ultima5PresentationChoice look = Ultima5PresentationChoice.Automatic)
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE") is not { } directory)
            return null;
        var module = Ultima5DosModule.Load(directory);
        var (files, display) = (new Files(module), new Ultima5Display(module, look));
        return (new(module, files, display, _ => { }), files, display, module);
    }

    /// <summary>Passes time until the session wants something and what was typed is used.</summary>
    internal static void Settle(Ultima5Host host)
    {
        const int longest = 60 * 600;
        for (var frame = 0; frame < longest; frame++)
        {
            host.Advance(Frame);
            if (host.Failure is not null || host.HasEnded || !host.HasKeys && host.Session.Waiting is Ultima5Wait.Key or Ultima5Wait.StillKey)
                return;
        }
        Assert.Fail("Nothing was wanted for ten minutes.");
    }

    internal static void Pass(Ultima5Host host, double seconds)
    {
        for (var time = 0.0; time < seconds; time += Frame)
            host.Advance(Frame);
    }

    [Fact]
    public void A_new_game_reaches_the_first_room_and_is_saved()
    {
        if (Start() is not var (host, files, _, _))
            return;
        for (var second = 0; second < 60 && host.Session.Expects != Ultima5Input.List; second++)
        {
            Pass(host, 1);
            if (host.Session.Waiting == Ultima5Wait.Look)
                host.Type(' ');                     // Ends the opening, but not at its very start.
        }
        void Type(string keys)
        {
            foreach (var key in keys)
            {
                Pass(host, 1);                      // What is typed too early is thrown away.
                host.Type(key);
                Settle(host);
            }
        }
        Type("cAnn\rf ");
        for (var question = 0; question < 7; question++)
            Type("a");
        Type(" j");
        Pass(host, 1);
        Assert.Equal(Ultima5Input.Command, host.Session.Expects);
        Assert.Equal("Ann", host.Session.State.Character(0).Name);
        Assert.Contains("SAVED.GAM", files.Written.Keys);
    }

    /// <summary>
    /// Parties that own everything start at each place, half of the time inside of dungeons, and use what the prompts offer. Nothing may fail or hang.
    /// </summary>
    [Fact]
    public void Random_keys_never_stop_the_game()
    {
        const int keysInCase = 300;
        var cases = int.Parse(Environment.GetEnvironmentVariable("OPENSOSARIA_U5_CASES") ?? "24", System.Globalization.CultureInfo.InvariantCulture);
        var kinds = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
        var failures = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(0, cases, new ParallelOptions { MaxDegreeOfParallelism = 6 }, seed =>
        {
            Ultima5PresentationChoice[] looks = [Ultima5PresentationChoice.Dos, Ultima5PresentationChoice.Cga, Ultima5PresentationChoice.Tandy];
            if (Start(looks[seed % looks.Length]) is not var (host, files, _, module))
                return;
            var random = new Random(seed);
            files.Written["SAVED.GAM"] = RichParty(module, random, seed);
            files.Written["SAVED.OOL"] = new byte[0x200];
            var typed = new List<string>();
            try
            {
                host.LoadGame();
                for (var key = 0; key < keysInCase; key++)
                {
                    Settle(host);
                    if (host.Failure is not null)
                        throw new InvalidOperationException(host.Failure);
                    if (host.HasEnded)
                        break;
                    var session = host.Session;
                    kinds.AddOrUpdate($"{session.Expects}", 1, (_, count) => count + 1);
                    var choices = Ultima5Choices.For(session, true);
                    ushort chosen = session.Expects switch
                    {
                        Ultima5Input.Command when random.Next(8) == 0 && session.State.IsOutdoors => 'e',
                        Ultima5Input.Text or Ultima5Input.Number or Ultima5Input.List when random.Next(4) == 0 => 13,
                        _ => choices[random.Next(choices.Length)].Key
                    };
                    typed.Add(chosen is > 32 and < 127 ? ((char)chosen).ToString() : $"<{chosen:x}>");
                    host.Type(chosen);
                }
            }
            catch (Exception error)
            {
                failures.Add($"case {seed}, {typed.Count} keys, ...{string.Concat(typed.TakeLast(12))}: {error}");
            }
        });
        output.WriteLine(string.Join(", ", kinds.Select(kind => $"{kind.Key}: {kind.Value}")));
        Assert.True(failures.IsEmpty, string.Join("\n\n", failures));
    }

    /// <summary>Whoever goes back to the title from the game sees it on a black screen, as when the program starts.</summary>
    [Fact]
    public void The_title_starts_on_an_empty_screen()
    {
        if (Start() is not var (host, files, display, module))
            return;
        files.Written["SAVED.GAM"] = RichParty(module, new Random(1), 1);
        files.Written["SAVED.OOL"] = new byte[0x200];
        host.LoadGame();
        Settle(host);
        Pass(host, 2);
        Assert.True(display.Screen.Pixels.ContainsAnyExcept((byte)0));
        host.Restart();
        Assert.False(display.Screen.Pixels.ContainsAnyExcept((byte)0));
        Assert.False(display.Screen.Hidden.ContainsAnyExcept((byte)0));
    }

    /// <summary>Whoever comes to the king without his box stays there. No key is offered then, as none does anything.</summary>
    [Fact]
    public void Without_the_box_no_key_is_offered_at_the_end()
    {
        const int dungeonFloors = 0x595A, facing = 0x6603, floorsLength = 0x200, doom = 7, stepsToMirror = 4;
        const byte lastFloor = 7, east = 1, onFoot = 0x1C;
        if (Start() is not var (host, files, _, module))
            return;
        var party = new Ultima5State();
        RichParty(module, new Random(1), 1).CopyTo(party.Save, 0);
        (party.PartyCount, party.Location, party.X, party.Y, party.Floor, party.Vehicle) = (1, FirstDungeon + doom, 4, 7, lastFloor, onFoot);
        party.SandalwoodBox = 0;
        party.At(facing) = east;
        module.OriginalFile("DUNGEON.DAT")!.AsSpan(doom * floorsLength, floorsLength).CopyTo(party.Save.AsSpan(dungeonFloors - SaveStart));
        files.Written["SAVED.GAM"] = party.Save[..Ultima5State.SaveLength];
        files.Written["SAVED.OOL"] = new byte[0x200];
        host.LoadGame();
        Settle(host);
        for (var step = 0; step <= stepsToMirror; step++)
        {
            host.Type(Ultima5Keys.Up);
            Settle(host);
        }
        Assert.Equal(Ultima5Input.AnyKey, host.Session.Expects);
        const double untilAllHaveTheirSeats = 60;
        foreach (var key in " nn")
        {
            Assert.NotEmpty(Ultima5Choices.For(host.Session, capitals: false));
            host.Type(key);
            Pass(host, untilAllHaveTheirSeats);
        }
        Assert.True(host.Session.IsHeldForEver);
        Assert.Empty(Ultima5Choices.For(host.Session, capitals: false));
    }

    /// <summary>The guards' whole password is read from the conversations. It begins with the four letters that the program has.</summary>
    [Fact]
    public void The_whole_password_begins_with_the_programs_letters()
    {
        if (Start() is not var (_, files, _, module))
            return;
        var word = files.Read("KEEP.TLK").AsSpan(module.Rules().FilePlace("password"));
        var whole = string.Concat(word[..word.IndexOf((byte)0)].ToArray().Select(letter => (char)(letter & 0x7F)));
        Assert.True(whole.Length > 4 && whole.StartsWith(module.Text()["password"], StringComparison.OrdinalIgnoreCase), whole);
    }

    internal static byte[] RichParty(Ultima5DosModule module, Random random, int seed)
    {
        const int members = 0x55A8, dungeons = 8;
        const byte plenty = 90;
        var save = module.OriginalFile("INIT.GAM")!;
        var rules = module.Rules();
        var place = seed % Places;
        void Put(int address, int value) => save[address - SaveStart] = (byte)value;
        void Fill(int address, int count, int value) => save.AsSpan(address - SaveStart, count).Fill((byte)value);
        "Ann\0"u8.CopyTo(save.AsSpan(members - SaveStart));
        for (var i = 0; i < 6; i++)
        {
            var at = members + 32 * i;
            for (var ability = 12; ability <= 15; ability++)
                Put(at + ability, random.Next(12, 31));
            Put(at + 11, 'G');
            Put(at + 16, 200);
            Put(at + 18, 220);
            Put(at + 22, 8);
            Put(at + 31, 0);
        }
        Put(0x585B, 6);
        Fill(0x57A8, 2, 0x20);                      // Food and gold.
        Fill(0x57AA, 2, 0x10);
        Fill(0x57AC, 3, plenty);                    // Keys, gems, torches.
        Fill(0x57C0, 0x30, 3);                      // Arms.
        Fill(0x57F0, 0x30, plenty);                 // Mixed spells.
        Fill(0x5820, 0x10, 5);                      // Scrolls and potions.
        Fill(0x5850, 8, plenty);
        Put(0x5893, 0);
        Put(0x5895, 0);
        Put(0x5896, rules.PlaceColumns[place]);
        Put(0x5897, rules.PlaceRows[place]);
        Put(0x587C, 0x1C);                          // On foot.
        Fill(0x58D0, dungeons, 1);                  // The words of power were said.
        if (place + 1 >= FirstDungeon && random.Next(2) == 0)
        {
            Put(0x5893, place + 1);
            Put(0x5895, random.Next(8));
            Put(0x5896, 1);
            Put(0x5897, 1);
        }
        return save;
    }
}
