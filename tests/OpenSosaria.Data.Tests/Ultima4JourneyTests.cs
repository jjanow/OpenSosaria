using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Data.Tests;

/// <summary>
/// The quest of Ultima IV from the first rune to the ending, by one party, on the player's own files. Only the ways between the
/// places are left out. Import the files and name the module's directory in OPENSOSARIA_U4_MODULE; without it this test does
/// nothing. See docs/re/ultima4/manual-check.md.
/// </summary>
public class Ultima4JourneyTests
{
    private const int FirstDungeon = 17, Dungeons = 7, StoneDungeons = 6, Abyss = 24, FirstShrine = 25, Spirituality = 6, Levels = 8, Side = 8;
    private const byte Altar = 0xB0, AltarRoom = 0xDF, OnFoot = 0x1F;
    private const ushort Up = 0x4800, Left = 0x4B00;

    private sealed class Files(Ultima4DosModule module) : IUltima4Files
    {
        internal Dictionary<string, byte[]> Written { get; } = [];
        public byte[] Read(string name) => Written.TryGetValue(name, out var bytes) ? [.. bytes] : module.OriginalFile(name)!;
        public void Write(string name, ReadOnlySpan<byte> content) => Written[name] = content.ToArray();
    }

    private sealed class Driver(Ultima4DosModule module)
    {
        private readonly Files files = new(module);
        private readonly IReadOnlyDictionary<string, byte[]> tables = module.GameTables();
        internal Ultima4Text Strings { get; } = module.GameText();
        internal Ultima4Session Session { get; private set; } = null!;
        internal Ultima4Party Party => Session.Party;

        /// <summary>Saves the party at a place of Britannia and goes on from there, as after a journey.</summary>
        internal void Travel(Ultima4Party party, byte x, byte y)
        {
            (party.Location, party.Lit, party.X, party.Y, party.Transport) = (0, 0, x, y, OnFoot);
            files.Written["PARTY.SAV"] = party.ToFile();
            files.Written["MONSTERS.SAV"] = files.Written["OUTMONST.SAV"] = new byte[Ultima4Objects.Length];
            Session = module.CreateSession(files, new byte[16]);
            Session.Play();
            Settle();
        }

        /// <summary>Travels to a place by its number, from 1, and enters it.</summary>
        internal void Enter(int location)
        {
            Travel(Party, tables["place-x"][location - 1], tables["place-y"][location - 1]);
            Type("e");
        }

        internal void StandAt(int x, int y, int level = 0) => (Party.X, Party.Y, Party.Level) = ((byte)x, (byte)y, (ushort)level);

        internal void NewMoons()
        {
            Session.MoonSteps = (0, 0, 0);
            (Party.Trammel, Party.Felucca) = (0, 0);
        }

        /// <summary>Lets the time of pauses pass and turns pages, until the session wants something typed.</summary>
        internal void Settle()
        {
            for (var steps = 0; !Session.HasEnded && Session.Waiting is Ultima4Wait.Delay or Ultima4Wait.AnyKey; steps++)
            {
                Assert.True(steps < 100_000, "The session goes on without wanting a key.");
                if (Session.Waiting == Ultima4Wait.Delay)
                    Session.Tick();
                else
                    Session.Press(' ');
            }
        }

        internal void Press(ushort key)
        {
            Settle();
            Session.Press(key);
            Settle();
        }

        internal void Type(string keys)
        {
            foreach (var key in keys)
                Press(key switch { '\r' => 0x1C0D, ' ' => 0x3920, _ => key });
        }

        internal IEnumerable<(int X, int Y, int Level)> CellsWith(byte cell) =>
            from level in Enumerable.Range(0, Levels) from y in Enumerable.Range(0, Side) from x in Enumerable.Range(0, Side)
            where Session.Cells[(level * Side + y) * Side + x] == cell select (x, y, level);

        internal byte[] SearchPlaces => tables["search-places"];
        internal byte CellAt(int x, int y, int level) => Session.Cells[(level * Side + (y & 7)) * Side + (x & 7)];
        internal (byte X, byte Y) Gate(int phase) => (tables["moon-gate-x"][phase], tables["moon-gate-y"][phase]);
    }

    [Fact]
    public void HealerOfSerpentsHoldAnswers()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U4_MODULE") is not { } directory)
            return;
        const int serpentsHold = 4;
        var module = Ultima4DosModule.Load(directory);
        var driver = new Driver(module);
        var party = new Ultima4Party(new Files(module).Read("PARTY.NEW")) { Size = 1, Food = 900_000, Gold = 99 };
        (party.Members[0].Status, party.Members[0].HitPoints, party.Members[0].MaximumHitPoints) = (Ultima4Character.Poisoned, 200, 300);
        driver.Travel(party, 86, 108);
        driver.Enter(serpentsHold);
        // In front of the counter, whose sign is in row 18.
        driver.StandAt(22, 17);
        driver.Type(" t");
        driver.Press(0x5000);
        driver.Type("ya");
        driver.Type("yb");
        Assert.Equal((99, Ultima4Character.Good, 300), (driver.Party.Gold, driver.Party.Members[0].Status, (int)driver.Party.Members[0].HitPoints));
    }

    [Fact]
    public void AvatarhoodAndTheCodexAreWithinReach()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U4_MODULE") is not { } directory)
            return;
        var module = Ultima4DosModule.Load(directory);
        var driver = new Driver(module);
        var party = new Ultima4Party(new Files(module).Read("PARTY.NEW")) { Size = 8, Food = 900_000, Gold = 9000, Torches = 90 };
        foreach (var member in party.Members)
            (member.Status, member.HitPoints, member.MaximumHitPoints) = (Ultima4Character.Good, 800, 800);
        (party.Items, party.Stones, party.Runes) = (0, 0, 0);
        driver.Travel(party, 86, 108);

        // Everything that lies hidden: runes, bell, book, candle, horn, wheel, skull, two stones, herbs.
        const int entry = 5, telescope = 12, firstRune = 15;
        for (var i = 0; i < driver.SearchPlaces.Length / entry; i++)
        {
            var (location, x, y) = (driver.SearchPlaces[i * entry], driver.SearchPlaces[i * entry + 1], driver.SearchPlaces[i * entry + 2]);
            if (i is >= telescope and < firstRune)
                continue;
            if (location == 0)
                driver.Travel(driver.Party, x, y);
            else
            {
                driver.Enter(location);
                Assert.Equal(location, driver.Party.Location);
                driver.StandAt(x, y);
            }
            driver.NewMoons();
            driver.Party.Moves += 16;
            driver.Type("s");
        }
        Assert.Equal(0xFF, driver.Party.Runes);
        Assert.Equal(0xC0, driver.Party.Stones);

        // A stone on an altar in each of six dungeons.
        for (var dungeon = 0; dungeon < StoneDungeons; dungeon++)
        {
            driver.Enter(FirstDungeon + dungeon);
            Assert.Equal(Ultima4Scene.Dungeon, driver.Session.Scene);
            foreach (var (x, y, level) in driver.CellsWith(Altar).ToArray())
            {
                driver.StandAt(x, y, level);
                driver.Type(" s");
                driver.Type("1");
            }
            Assert.True((driver.Party.Stones & 1 << dungeon) != 0, $"no stone in dungeon {dungeon}");
        }
        Assert.Equal(0xFF, driver.Party.Stones);

        // Three cycles at each shrine with a perfect virtue.
        for (var virtue = 0; virtue < Ultima4Party.Virtues; virtue++)
        {
            var karma = driver.Party.Karma;
            karma[virtue] = 99;
            driver.Party.Moves += 500;
            if (virtue == Spirituality)
            {
                // Through the open moongate under two full moons.
                const byte openGate = 0x43;
                var (x, y) = driver.Gate(4);
                driver.Travel(driver.Party, (byte)(x + 1), y);
                driver.Session.MoonSteps = (0, 128, 128);
                for (var waited = 0; driver.Session.MoonGateTile != openGate; waited++)
                {
                    Assert.True(waited < 20, "The moongate does not open.");
                    driver.Type(" ");
                }
                driver.Press(Left);
            }
            else
                driver.Enter(FirstShrine + virtue);
            var mantra = driver.Strings["mantra", virtue] + "\r";
            driver.Type(driver.Strings["virtue-name", virtue] + "\r3" + mantra + mantra + mantra);
            Assert.True(driver.Party.Karma[virtue] == 0, $"no eighth for virtue {virtue}: {driver.Party.Karma[virtue]}");
        }

        // The three altar rooms, each a part of the key.
        string Colours(int stones) => string.Concat(Enumerable.Range(0, 8).Where(i => (stones & 1 << i) != 0)
            .Select(i => driver.Strings["stone-colour", i] + "\r"));
        var found = 0;
        for (var dungeon = 0; dungeon < Dungeons && found != 7; dungeon++)
        {
            driver.Enter(FirstDungeon + dungeon);
            foreach (var (x, y, level) in driver.CellsWith(AltarRoom).ToArray())
            {
                var principle = x < 3 ? 0 : x == 3 ? 1 : 2;
                (int X, int Y)[] steps = [(-1, 0), (0, -1), (1, 0), (0, 1)];
                var from = Array.FindIndex(steps, step => driver.CellAt(x - step.X, y - step.Y, level) is < 0x10);
                if ((found & 1 << principle) != 0 || from < 0)
                    continue;
                driver.Enter(FirstDungeon + dungeon);
                driver.StandAt(x - steps[from].X & 7, y - steps[from].Y & 7, level);
                driver.Party.Facing = (ushort)from;
                driver.Press(Up);
                Assert.Equal(Ultima4Scene.DungeonRoom, driver.Session.Scene);
                Assert.Equal(principle, driver.Session.AltarPrinciple);
                var field = driver.Session.Battlefield;
                (field.MemberX[driver.Session.Active], field.MemberY[driver.Session.Active]) = (5, 5);
                driver.Type("ustone\r" + Colours(module.Rules().AltarRoomStones(principle)));
                Assert.True((driver.Party.Items & 0x80 >> principle) != 0, $"no part {principle} of the key");
                found |= 1 << principle;
            }
        }
        Assert.Equal(7, found);

        // Bell, book and candle open the Abyss. Each altar takes its virtue and stone.
        driver.Enter(Abyss);
        Assert.Equal(Ultima4Scene.Outdoors, driver.Session.Scene);
        driver.Type("ubell\rubook\rucandle\re");
        Assert.Equal((Abyss, Ultima4Scene.Dungeon), (driver.Party.Location, driver.Session.Scene));
        for (var level = 0; level < Levels; level++)
        {
            var (x, y, _) = driver.CellsWith(Altar).First(cell => cell.Level == level);
            driver.StandAt(x, y, level);
            driver.Type(" ustone\r" + driver.Strings["virtue-name", level] + "\r" + driver.Strings["stone-colour", level] + "\r");
            if (level < Levels - 1)
                Assert.NotEqual(Altar, driver.CellAt(x, y, level));
        }
        driver.Type(driver.Strings["codex-password"] + "\r");
        for (var virtue = 0; virtue < Ultima4Party.Virtues; virtue++)
            driver.Type(driver.Strings["virtue-name", virtue] + "\r");
        for (var principle = 0; principle < 3; principle++)
            driver.Type(driver.Strings["codex-principle", principle] + "\r");
        driver.Type(driver.Strings["codex-infinity"] + "\r");
        Assert.True(driver.Session.HasEnded);
    }
}
