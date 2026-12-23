using OpenSosaria.Client;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// The quest of Ultima V from the first shrine to the ending, by one party, on the player's own files and with the keys a player types.
/// Only the ways between the places are left out. Name the module's directory in OPENSOSARIA_U5_MODULE; without it this test does
/// nothing. See docs/re/ultima5/manual-check.md.
/// </summary>
public sealed class Ultima5JourneyTests
{
    private const byte Underworld = 0xFF, OnFoot = 0x1C, All = 0xFF, Codex = 0x11;
    private const byte Carpet = 0x1B, Box = 0x0E, Crown = 0xB5, Sceptre = 0xB6, Amulet = 0xB7, Shard = 0xB4, Shadowlord = 0xFC;
    private const int Castle = 0x11, Palace = 0x12, Stonegate = 0x1D, FirstDungeon = 32, Dungeons = 8, Doom = 7, Shrines = 8, Shadowlords = 3,
        CarpetItem = 16, AmuletItem = 18, FirstShard = 29, PartSide = 16;

    private sealed class Driver(Ultima5Host host, Ultima5HostTests.Files files, Ultima5DosModule module)
    {
        internal Ultima5Text Text { get; } = module.Text();
        internal Ultima5Rules Rules { get; } = module.Rules();
        internal Ultima5State State => host.Session.State;
        internal bool HasEnded => host.HasEnded || host.Session.HasEnded;
        internal byte[] File(string name) => module.OriginalFile(name)!;

        /// <summary>Saves the party at a place and goes on from there, as after a journey.</summary>
        internal void Travel(byte[] save, int x, int y, int location = 0, int floor = 0)
        {
            var party = new Ultima5State();
            save.CopyTo(party.Save, 0);
            (party.Location, party.X, party.Y, party.Floor, party.Vehicle) = ((byte)location, (byte)x, (byte)y, (byte)floor, OnFoot);
            (party.Hour, party.Minute) = (12, 0);
            for (var index = 0; index < Ultima5Object.Count; index++)
                party.Object(index).Tile = 0;
            files.Written["SAVED.GAM"] = party.Save[..Ultima5State.SaveLength];
            files.Written["SAVED.OOL"] = new byte[0x200];
            host.LoadGame();
            Settle();
            Assert.True(host.Session.Expects == Ultima5Input.Command, $"{host.Session.Expects} at {State.X},{State.Y} of {State.Location:x}, floor {State.Floor:x}, " +
                $"karma {State.Karma}, {string.Join(", ", Enumerable.Range(0, State.PartyCount).Select(i => State.Character(i)).Select(c => $"{c.Name} {c.Status} {c.HitPoints}"))}");
        }

        internal void Travel(int x, int y, int location = 0, int floor = 0) => Travel([.. State.Save], x, y, location, floor);

        internal void Settle()
        {
            Ultima5HostTests.Settle(host);
            Assert.Null(host.Failure);
        }

        internal void Press(ushort key)
        {
            host.Type(key);
            Settle();
        }

        internal void Type(string keys)
        {
            foreach (var key in keys)
                Press(key);
        }

        internal void Turn(int pages)
        {
            for (; pages > 0 && host.Session.Expects == Ultima5Input.AnyKey && !HasEnded; pages--)
                Press(' ');
        }

        /// <summary>Gets a thing that lies or stands somewhere on this map, from the cell south of it.</summary>
        internal void Get(byte tile)
        {
            var index = Find(tile);
            Assert.True(index > 0, $"no thing {tile:x} at location {State.Location:x}");
            var thing = State.Object(index);
            (State.X, State.Y, State.Floor) = (thing.X, (byte)(thing.Y + 1), thing.Floor);
            Type("g");
            Press(Ultima5Keys.Up);
        }

        /// <summary>The object with a tile, or 0.</summary>
        internal int Find(byte tile) => Enumerable.Range(1, Ultima5Object.Count - 1).FirstOrDefault(index => State.Object(index).Tile == tile);

        internal void ClimbUp()
        {
            const byte ladderUp = 0xC8;
            var ladder = State.Cells.AsSpan().IndexOf(ladderUp);
            Assert.True(ladder >= 0, $"no way up from floor {State.Floor} of location {State.Location:x}");
            (State.X, State.Y) = ((byte)(ladder % Ultima5State.MapSide), (byte)(ladder / Ultima5State.MapSide));
            var floor = State.Floor;
            Type("k");
            Assert.Equal(floor + 1, State.Floor);
        }

        internal void Use(int item)
        {
            Type("u");
            for (var before = State.ItemCounts.Take(item).Count(count => count != 0); before > 0; before--)
                Press(Ultima5Keys.Down);
            Press(Ultima5Keys.Enter);
        }
    }

    [Fact]
    public void The_quest_can_be_won()
    {
        if (Ultima5HostTests.Start() is not var (host, files, _, module))
            return;
        var driver = new Driver(host, files, module);
        var rules = driver.Rules;
        var party = new Ultima5State();
        driver.File("INIT.GAM").CopyTo(party.Save, 0);
        "Ann\0"u8.CopyTo(party.Character(0).NameField.Span);
        for (var member = 0; member < party.PartyCount; member++)
            party.Character(member).HitPoints = party.Character(member).MaximumHitPoints = 240;
        (party.Food, party.Torches) = (9000, 90);

        // The Codex stands in one of Britannia's parts, which its file leaves out where all is deep water.
        var at = Array.IndexOf(driver.File("BRIT.DAT"), Codex);
        var part = rules.BritanniaParts.IndexOf((byte)(at >> 8));
        var (codexX, codexY) = (part % PartSide * PartSide + at % PartSide, part / PartSide * PartSide + at / PartSide % PartSide);

        // Each shrine gives a task, the Codex has a passage for it, and the shrine rewards it.
        driver.Travel(party.Save, rules.ShrineColumns[0], rules.ShrineRows[0]);
        for (var shrine = 0; shrine < Shrines; shrine++)
        {
            var bit = 1 << shrine;
            var karma = driver.State.Karma = 50;
            void Meditate()
            {
                driver.Travel(rules.ShrineColumns[shrine], rules.ShrineRows[shrine]);
                if (host.Session.State.Cell(driver.State.Y, driver.State.X) != 0x19)
                    driver.State.Cell(driver.State.Y, driver.State.X) = 0x19;      // Spirituality has no place on the map: through the moongate.
                driver.Type("e" + driver.Text["shrine-word", shrine] + "\r");
                for (var time = 0; time < 3; time++)
                    driver.Type(driver.Text["mantra", shrine] + "\r");
                driver.Turn(9);
            }
            Meditate();
            Assert.True((driver.State.ShrineTasks & bit) != 0, $"no task from shrine {shrine}");
            driver.Travel(codexX, codexY);
            driver.Type("e");
            driver.Turn(20);
            Assert.True((driver.State.CodexTasks & bit) != 0, $"the Codex is silent for shrine {shrine}");
            Meditate();
            Assert.True((driver.State.ShrineTasks & bit) == 0 && driver.State.Karma > karma, $"no reward from shrine {shrine}");
        }
        Assert.Equal(All, driver.State.CodexTasks);

        // The box in the castle, the Crown in the palace, the Sceptre in Stonegate, the Amulet and the shards in the Underworld.
        foreach (var (location, tile) in ((int, byte)[])[(Castle, Carpet), (Castle, Box), (Palace, Crown), (Stonegate, Sceptre)])
        {
            driver.Travel(rules.PlaceColumns[location - 1], rules.PlaceRows[location - 1]);
            driver.Type("e");
            Assert.Equal(location, driver.State.Location);
            while (driver.Find(tile) == 0)
                driver.ClimbUp();
            if (location == Stonegate)
                driver.Use(CarpetItem);             // The floor around the Sceptre gives way under feet.
            driver.Get(tile);
        }
        Assert.True(driver.State.SandalwoodBox != 0 && driver.State.Crown != 0 && driver.State.Sceptre != 0);
        driver.Travel(rules.ShardColumns[0], rules.ShardRows[0], floor: Underworld);
        driver.Get(Amulet);
        Assert.NotEqual(0, driver.State.Amulet);
        for (var index = 0; index < Shadowlords; index++)
        {
            driver.Travel(rules.ShardColumns[index], rules.ShardRows[index] + 1, floor: Underworld);
            Assert.Equal(Shard, driver.State.Object(FirstShard + index).Tile);
            driver.Type("g");
            driver.Press(Ultima5Keys.Up);
            Assert.NotEqual(0, driver.State.Shard(rules.ShardKinds[index] & 3));
        }

        // Each Shadowlord is called behind the flame of its principle, steps into it, and its shard is thrown there.
        for (var lord = 0; lord < Shadowlords; lord++)
        {
            var (x, y, location, floor) = rules.Flame(lord);
            driver.Travel(x, y, location, floor);
            driver.Type("y" + driver.Text["shadowlord", lord] + "\r");
            for (var waited = 0; !Enumerable.Range(1, Ultima5Object.Count - 1).Any(index => driver.State.Object(index) is { Tile: Shadowlord } it && (it.X, it.Y) == (x, y - 1)); waited++)
            {
                Assert.True(waited < 20, $"Shadowlord {lord} does not come into the flame.");
                driver.Type(" ");
            }
            driver.Use(FirstShard + lord);
            Assert.True(driver.State.Shard(lord) == 0, $"Shadowlord {lord} lives");
        }

        // The word of power of each dungeon opens it. Seven lie in Britannia, Doom in the Underworld.
        for (var dungeon = 0; dungeon < Dungeons; dungeon++)
        {
            var place = FirstDungeon + dungeon;
            driver.Travel(rules.PlaceColumns[place], rules.PlaceRows[place] + 1, floor: dungeon == Doom ? Underworld : 0);
            if (dungeon == Doom)
                driver.Use(AmuletItem);             // Darkness lies around Doom.
            driver.Type("e");
            Assert.True(driver.State.IsOutdoors, $"dungeon {dungeon} is open without its word");
            driver.Type("y" + driver.Text["word-of-power", dungeon] + "\r");
            driver.Press(Ultima5Keys.Up);
            driver.Type("e");
            // Two of them begin with a room.
            Assert.Equal(place + 1, driver.State.IsInFight ? driver.State.LocationBefore : driver.State.Location);
        }

        // Doom's last room, through the mirror, with the box.
        const int lastFloor = 7, roomColumn = 5, roomRow = 7, mirrorColumn = 5, beforeMirror = 2;
        const byte east = 1;
        driver.State.At(0x6603) = east;             // Where the party looks.
        driver.Travel(roomColumn - 1, roomRow, FirstDungeon + Doom + 1, lastFloor);
        driver.Type("i");
        driver.Press(Ultima5Keys.Up);
        Assert.True(driver.State.IsInFight, "no room");
        for (var member = driver.State.PartyCount; member > 0; member--)
        {
            Assert.Equal(Ultima5Input.Command, host.Session.Expects);
            var actor = driver.State.Actor(driver.State.Acting);
            (actor.X, actor.Y) = (mirrorColumn, beforeMirror + 1);
            driver.Press(Ultima5Keys.Up);
        }
        driver.Turn(1);
        driver.Type("y");
        driver.Turn(60);
        Assert.True(host.Session.HasEnded, "The ending was not reached.");
    }
}
