using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

/// <summary>
/// Turns, commands, talk, shops and shrines with invented data. Ultima4WorldReplayTests checks them against the program.
/// </summary>
public class Ultima4WorldTests
{
    private const byte Grass = 4, Wall = 0x7F, Water = 0, Door = 0x3B, Sign = 0x60, Merchant = 0x52, Beggar = 0x58, OnFoot = 0x1F;
    private const int Towne = 5;

    /// <summary>Every text is its own name, but for those a test gives.</summary>
    private sealed class Texts(Dictionary<string, string> own) : IReadOnlyDictionary<string, string>
    {
        public string this[string key] => own.GetValueOrDefault(key, key);
        public IEnumerable<string> Keys => own.Keys;
        public IEnumerable<string> Values => own.Values;
        public int Count => own.Count;
        public bool ContainsKey(string key) => true;
        public bool TryGetValue(string key, [MaybeNullWhen(false)] out string value)
        {
            value = this[key];
            return true;
        }
        public IEnumerator<KeyValuePair<string, string>> GetEnumerator() => own.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class World
    {
        internal byte[] Britannia { get; } = [.. Enumerable.Repeat(Grass, 65536)];
        internal byte[] Place { get; } = [.. Enumerable.Repeat(Grass, 1024), .. new byte[256]];
        internal Ultima4Party Party { get; } = new(new byte[Ultima4Party.Length]);
        internal Dictionary<string, byte[]> Tables { get; } = new()
        {
            ["walkable"] = [Grass, 0x3E, 0], ["moon-gate-x"] = new byte[8], ["moon-gate-y"] = new byte[8],
            ["place-x"] = new byte[32], ["place-y"] = new byte[32], ["sellers"] = new byte[136], ["search-places"] = [],
            ["pirate-x"] = new byte[8], ["pirate-y"] = new byte[8], ["pirate-heading"] = new byte[8]
        };
        internal Dictionary<string, string> Text { get; } = new() { ["shrine-file"] = "SHRINE", ["talk-file-4"] = "TALK" };
        internal Dictionary<string, byte[]> Files { get; } = new() { ["OUTMONST.SAV"] = new byte[256], ["SHRINE"] = new byte[121] };
        internal bool InTowne { get; init; }

        internal World()
        {
            (Party.Size, Party.Transport, Party.Food, Party.Gold, Party.Hull) = (1, OnFoot, 100000, 1000, 50);
            (Party.X, Party.Y) = (100, 100);
            foreach (var member in Party.Members)
                (member.HitPoints, member.MaximumHitPoints, member.Status, member.Name) = (100, 100, Ultima4Character.Good, "Nobody");
            var karma = Party.Karma;
            for (var i = 0; i < karma.Count; i++)
                karma[i] = 50;
        }

        internal Ultima4Session Start()
        {
            if (InTowne)
            {
                (Party.Location, Party.X, Party.Y) = (Towne, 10, 10);
                (Party.OtherX, Party.OtherY) = (100, 100);
            }
            for (var i = 0; i < 16; i++)
                Files[$"place-file-{i}"] = Place;
            Files["castle-upstairs"] = Place;
            Files["WORLD.MAP"] = Britannia;
            Files["PARTY.SAV"] = Party.ToFile();
            Files["MONSTERS.SAV"] = InTowne ? Place[1024..] : new byte[256];
            var session = new Ultima4Session(new Ultima4MemoryFiles(Files), new Ultima4Text(new Texts(Text)), new Ultima4Rules(Tables),
                new Ultima4Random([.. Enumerable.Range(1, 16).Select(i => (byte)(i * 37))]))
            {
                // Fights and hazards have tests of their own.
                StandIn = (routine, _) => routine is "hazard" or "fight" ? new Ultima4ReplayMark(routine, 0) : null,
                Scene = InTowne ? Ultima4Scene.Building : Ultima4Scene.Outdoors,
                TicksPerSecond = 1
            };
            session.LoadSurroundings();
            if (InTowne)
            {
                Place.AsSpan(0, 1024).CopyTo(session.Cells);
                session.Local = (10, 10);
            }
            session.Start(session.PlayTurns);
            return session;
        }

        internal void PutPerson(int index, byte tile, byte x, byte y, byte talk = 1) =>
            (Place[1024 + index], Place[1056 + index], Place[1088 + index], Place[1120 + index], Place[1248 + index]) = (tile, x, y, tile, talk);
    }

    private static void Type(Ultima4Session session, string keys)
    {
        foreach (var key in keys)
        {
            while (session.Waiting == Ultima4Wait.Delay)
                session.Tick();
            session.Press(key switch
            {
                '^' => Ultima4Session.Up, '_' => Ultima4Session.Down, '<' => Ultima4Session.Left, '>' => Ultima4Session.Right,
                '\n' => Ultima4Session.Enter, ' ' => Ultima4Session.Space, _ => key
            });
        }
        while (session.Waiting == Ultima4Wait.Delay)
            session.Tick();
    }

    /// <summary>What was written in the message window, without the line breaks.</summary>
    private static string Written(Ultima4Session session) => string.Concat(session.TakeEvents().OfType<Ultima4TextEvent>()
        .Where(text => text.Row == 23 && text.Column >= 24).Select(text => text.Text));

    [Fact]
    public void WalksOnGrassAndNotIntoWater()
    {
        var world = new World();
        // The block of 32 by 32 that holds 100, 101.
        world.Britannia[(3 * 8 + 3) * 1024 + 5 * 32 + 4] = Water;
        var session = world.Start();
        Type(session, "_>");
        Assert.Equal((101, 100), (session.Party.X, session.Party.Y));
        Assert.Equal(2u, session.Party.Moves);
        Assert.Contains("blocked", Written(session));
    }

    [Fact]
    public void ShipTurnsBeforeItSails()
    {
        var world = new World();
        Array.Fill(world.Britannia, Water);
        world.Party.Transport = 0x10;
        var session = world.Start();
        session.Wind = 0;
        Type(session, "^");
        Assert.Equal((100, 0x11), (session.Party.Y, session.Party.Transport));
        session.Wind = 0;
        Type(session, "^");
        Assert.Equal(99, session.Party.Y);
    }

    [Fact]
    public void LeavesTowneOverItsEdge()
    {
        var world = new World { InTowne = true };
        world.Files["OUTMONST.SAV"][96 + 9] = 0x3C;
        var session = world.Start();
        Type(session, new string('<', 11));
        Assert.Equal((Ultima4Scene.Outdoors, 0, 100, 100),
            (session.Scene, (int)session.Party.Location, (int)session.Party.X, (int)session.Party.Y));
        Assert.Equal(0x3C, session.Objects.Tile[9]);
    }

    [Fact]
    public void DoorClosesInTheFifthTurn()
    {
        var world = new World { InTowne = true };
        world.Place[10 * 32 + 11] = Door;
        var session = world.Start();
        Type(session, "o>   ");
        Assert.Equal(0x3E, session.Cells[10 * 32 + 11]);
        Type(session, " ");
        Assert.Equal(Door, session.Cells[10 * 32 + 11]);
    }

    [Fact]
    public void DeathLeadsToTheCastleWithoutArms()
    {
        var world = new World();
        world.Party.Members[0].Status = Ultima4Character.Dead;
        var weapons = world.Party.Weapons;
        weapons[3] = 9;
        var session = world.Start();
        Type(session, "");
        Assert.Equal((1, 19, 8), ((int)session.Party.Location, (int)session.Party.X, (int)session.Party.Y));
        Assert.Equal((200, 0, 100), ((int)session.Party.Gold, (int)session.Party.Weapons[3], (int)session.Party.Members[0].HitPoints));
        Assert.True(session.Party.Members[0].IsAlive);
    }

    [Fact]
    public void BellBookAndCandleHaveTheirOrder()
    {
        var world = new World();
        for (var i = 0; i < 10; i++)
            world.Text[$"use-word-{i}"] = new[] { "stone", "stones", "bell", "book", "candle", "key", "keys", "horn", "wheel", "skull" }[i];
        world.Party.Items = 0x1C;
        (world.Party.X, world.Party.Y) = (0xE9, 0xE9);
        var session = world.Start();
        Type(session, "ubook\n");
        Assert.Equal(0x1C, session.Party.Items);
        Type(session, "ubell\nubook\nucandle\n");
        Assert.Equal(0x1C1C, session.Party.Items);
    }

    private static World WithTalk(byte tile, string question = "", byte questionWord = 0)
    {
        var world = new World { InTowne = true };
        world.PutPerson(31, tile, 11, 10);
        var record = new byte[0x120];
        (record[0], record[1]) = (questionWord, 1);
        Encoding.ASCII.GetBytes(string.Join('\0', "Ann", "She", "A person", "I test.", "Well.", "One.", "Two.", question, "Yes.", "No.",
            "alph", "beta") + "\0").CopyTo(record, 3);
        world.Files["TALK"] = record;
        for (var i = 0; i < 9; i++)
            world.Text[$"talk-word-{i}"] = new[] { "bye", "name", "look", "job", "health", "", "", "join", "give" }[i];
        return world;
    }

    [Fact]
    public void PersonAnswersTheirWordsAndAsks()
    {
        var world = WithTalk(0x20, "Proud?", questionWord: 5);
        world.Party.LastVirtue = 7;
        var session = world.Start();
        Type(session, "t>");
        session.TakeEvents();
        Type(session, "alpha\n n\n");
        var written = Written(session);
        Assert.Contains("One.", written);
        Assert.Contains("Proud?", written);
        Assert.Equal((60, Ultima4Wait.Key), (session.Party.Karma[7], session.Waiting));
        Type(session, "\n");
        Assert.Equal(Ultima4Wait.Command, session.Waiting);
    }

    [Fact]
    public void BeggarTakesGoldOfferedInCompassion()
    {
        var world = WithTalk(Beggar);
        world.Party.LastVirtue = 7;
        var session = world.Start();
        Type(session, "t>give\n25\nbye\n");
        Assert.Equal((975, 52), (session.Party.Gold, session.Party.Karma[1]));
    }

    [Theory]
    [InlineData(39, 1)]
    [InlineData(40, 2)]
    [InlineData(0, 2)]
    public void CompanionJoinsAVirtuousLeader(int karma, int size)
    {
        var world = WithTalk(0x20);
        world.Party.Members[0].MaximumHitPoints = 200;
        world.Party.Members[0].Profession = Ultima4Profession.Fighter;
        for (var i = 1; i < 8; i++)
            world.Party.Members[i].Profession = (Ultima4Profession)(8 - i & 7);
        world.Party.Members[6].Profession = Ultima4Profession.Mage;
        var virtues = world.Party.Karma;
        virtues[0] = (ushort)karma;
        var session = world.Start();
        Type(session, "t>join\n");
        Assert.Equal(size, session.Party.Size);
        Assert.Equal(size == 2, session.Objects.Tile[31] == 0);
        if (size == 2)
            Assert.Equal(Ultima4Profession.Mage, session.Party.Members[1].Profession);
    }

    private static World WithShop(int kind, params (string Name, byte[] Table)[] tables)
    {
        var world = new World { InTowne = true };
        world.Place[10 * 32 + 11] = Sign;
        world.PutPerson(20, Merchant, 12, 10, 0);
        world.Tables["sellers"][Towne * 8 + kind] = 10;
        foreach (var (name, table) in tables)
            world.Tables[name] = table;
        return world;
    }

    private static byte[] ShopAt(int number)
    {
        var shops = new byte[17];
        shops[Towne] = (byte)number;
        return shops;
    }

    private static byte[] Words(params int[] values) => [.. values.SelectMany(value => new[] { (byte)value, (byte)(value >> 8) })];

    [Fact]
    public void SmithSellsAtFullAndBuysAtHalfPrice()
    {
        var world = WithShop(0, ("weapon-shop-at", ShopAt(1)), ("weapon-shop-stock", [1, 2, 3, 4]), ("weapon-shop-price", Words(0, 40, 33000, 7, 8)));
        var session = world.Start();
        Type(session, "t>bb3\nn");
        Assert.Equal((880, 3), (session.Party.Gold, session.Party.Weapons[1]));
        Type(session, "t>sb2\ny ");
        Assert.Equal((920, 1), (session.Party.Gold, session.Party.Weapons[1]));
    }

    [Fact]
    public void CheatedHerbalistCostsVirtue()
    {
        var world = WithShop(4, ("herb-shop-at", ShopAt(1)), ("herb-shop-price", [2, 5, 6, 3, 6, 9]));
        var session = world.Start();
        // Ten for 5 gold each, but only 20 paid: 30 owed.
        Type(session, "t>yb10\n20\nn");
        Assert.Equal((980, 10), (session.Party.Gold, session.Party.Reagents[1]));
        Assert.Equal((42, 50, 42, 42), (session.Party.Karma[0], session.Party.Karma[1], session.Party.Karma[3], session.Party.Karma[5]));
    }

    [Fact]
    public void HealerCuresThePoorForNothing()
    {
        var world = WithShop(5, ("healer-at", ShopAt(1)));
        world.Party.Gold = 99;
        world.Party.Members[0].Status = Ultima4Character.Poisoned;
        var session = world.Start();
        Type(session, "t>ya");
        Assert.Equal((99, Ultima4Character.Good), (session.Party.Gold, session.Party.Members[0].Status));
    }

    private static World AtShrine(int karma)
    {
        var world = new World();
        world.Britannia[(3 * 8 + 3) * 1024 + 4 * 32 + 4] = 0x1E;
        (world.Tables["place-x"][24], world.Tables["place-y"][24]) = (100, 100);
        (world.Text["virtue-name-0"], world.Text["mantra-0"]) = ("candour", "hum");
        (world.Party.Runes, world.Party.LastMeditation) = (1, 9);
        var virtues = world.Party.Karma;
        virtues[0] = (ushort)karma;
        return world;
    }

    [Theory]
    [InlineData(99, 3, 0, 50)]
    [InlineData(98, 3, 98, 59)]
    [InlineData(99, 2, 99, 56)]
    public void MeditationWinsTheEighthAtFullVirtueOnly(int karma, int cycles, int after, int spirituality)
    {
        var session = AtShrine(karma).Start();
        Type(session, $"ecandour\n{cycles}" + string.Concat(Enumerable.Repeat("hum\n", cycles)) + "  ");
        Assert.Equal((after, spirituality), (session.Party.Karma[0], session.Party.Karma[6]));
        Assert.Equal((0, Ultima4Scene.Outdoors), (session.Party.Location, session.Scene));
    }

    [Fact]
    public void WrongMantraEndsTheMeditation()
    {
        var session = AtShrine(50).Start();
        Type(session, "ecandour\n3hum\nham\n");
        Assert.Equal((47, Ultima4Wait.Command), (session.Party.Karma[6], session.Waiting));
    }

    [Fact]
    public void LordBritishRaisesLevels()
    {
        var world = WithTalk(0x5E);
        (world.Party.MetLordBritish, world.Party.Members[0].Experience) = (1, 250);
        (world.Party.Members[0].Strength, world.Party.Members[0].Dexterity) = (10, 50);
        for (var i = 0; i < 27; i++)
            world.Text[$"british-word-{i}"] = $"w{(char)('a' + i)}rd";
        var session = world.Start();
        Type(session, "t>\n");
        var leader = session.Party.Members[0];
        Assert.Equal((300, 300, 50), ((int)leader.HitPoints, (int)leader.MaximumHitPoints, (int)leader.Dexterity));
        Assert.InRange(leader.Strength, 11, 18);
        Assert.Equal(Ultima4Wait.Command, session.Waiting);
    }
}
