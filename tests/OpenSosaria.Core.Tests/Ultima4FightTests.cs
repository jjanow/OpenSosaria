using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

/// <summary>Fights, magic, dungeons and the Codex with invented data. The numbers of the original are checked by replays.</summary>
public class Ultima4FightTests
{
    private const byte Rat = 0x90, Zorn = 0xEC, FloorTile = 0x16;
    private const ushort Attack = 0x1E61, Cast = 0x2E63;

    /// <summary>Texts are their own names, except for lists of file names. Tables are filled with what the rules need.</summary>
    private static Ultima4Session Start(Action<Ultima4Party>? change = null, Action<Dictionary<string, byte[]>>? files = null)
    {
        var party = new Ultima4Party(new byte[Ultima4Party.Length]) { Size = 1, Transport = 0x1F, Food = 10000, X = 100, Y = 100 };
        for (var i = 0; i < Ultima4Party.MaximumMembers; i++)
        {
            var member = party.Members[i];
            (member.HitPoints, member.MaximumHitPoints, member.Status) = (500, 500, Ultima4Character.Good);
            (member.Strength, member.Dexterity, member.Intelligence, member.MagicPoints) = (50, 50, 50, 50);
        }
        var karma = party.Karma;
        for (var i = 0; i < karma.Count; i++)
            karma[i] = 50;
        change?.Invoke(party);
        var disk = new Dictionary<string, byte[]>
        {
            ["WORLD.MAP"] = [.. Enumerable.Repeat((byte)4, 256 * 256)],
            ["PARTY.SAV"] = party.ToFile(),
            ["MONSTERS.SAV"] = new byte[Ultima4Objects.Length],
            ["FIELD"] = Field(),
            ["DUNGEON"] = new byte[512 + 16 * 256],
            ["DNGMAP.SAV"] = new byte[512]
        };
        files?.Invoke(disk);
        return new Ultima4Session(new Ultima4MemoryFiles(disk), new Ultima4Text(Texts()), new Ultima4Rules(Tables()), new Ultima4Random(new byte[16]));
    }

    private static byte[] Field()
    {
        var field = new byte[192];
        Array.Fill(field, FloorTile, 64, 121);
        // Creatures along the top row and below it, the party along the bottom.
        for (var i = 0; i < 16; i++)
            (field[i], field[16 + i]) = ((byte)(i % 8), (byte)(i / 8));
        for (var i = 0; i < 8; i++)
            (field[32 + i], field[40 + i]) = ((byte)i, 10);
        return field;
    }

    private static Dictionary<string, string> Texts()
    {
        var text = new Dictionary<string, string>();
        foreach (var name in new[] { "lost-eighth", "status-ship", "status-gold", "member-one", "north", "south", "east", "west", "pass",
            "battle", "battle-lost", "battle-won", "battle-with", "battle-bad-command", "battle-killed", "battle-experience",
            "battle-fleeing", "battle-critical", "battle-heavily", "battle-lightly", "battle-barely", "battle-wounded", "battle-missed",
            "battle-last-one", "battle-attack-direction", "battle-north", "battle-south", "battle-east", "battle-west", "slow-progress",
            "blocked", "battle-one-exit", "battle-flees", "battle-member-killed", "not-here", "none-left",
            "disabled", "cast", "cast-member", "cast-spell", "cast-end", "cast-no-magic", "spell-failed", "spell-outdoors-only",
            "spell-combat-only", "spell-dungeon-only", "cure-member", "ztats-mixtures", "ztats-reagents", "ztats-blank", "mix", "mix-spell",
            "mix-reagent", "mix-nothing", "mix-reagents", "mix-success", "mix-fizzles", "dungeon-direction", "dungeon-search",
            "dungeon-search-nothing", "altar-nothing", "altar-found", "altar-stone", "dungeon-winds", "falling-rocks", "dungeon-pit",
            "leave-room", "into-dungeon", "altar-room", "use-none", "use-no-effect", "stones-no-place", "stones-holes",
            "stones-used", "stones-key-part", "altar-virtue", "altar-virtue-end", "altar-use-stone", "altar-no-stone", "altar-changes",
            "chest-found", "chest-found-gold", "dungeon-dark" })
            text[name] = ".";
        void List(string name, int count, Func<int, string> value) =>
            Enumerable.Range(0, count).ToList().ForEach(i => text[$"{name}-{i}"] = value(i));
        List("frame-direction", 4, i => "d");
        List("battlefield", 13, _ => "FIELD");
        List("dungeon-battlefield", 7, _ => "FIELD");
        List("dungeon-file", 8, _ => "Dungeon");
        List("weapon", 16, i => "w" + i);
        List("name-creature", 28, i => "l" + i);
        List("spell", 26, i => "s" + i);
        List("herb", 8, i => "r" + i);
        List("stone-colour", 8, i => "stone" + (char)('a' + i));
        List("virtue-name", 8, i => "virtue" + (char)('a' + i));
        List("altar-question", 8, _ => "?");
        List("altar-room", 3, _ => ".");
        List("place", 24, _ => ".");
        return text;
    }

    private static Dictionary<string, byte[]> Tables() => new()
    {
        ["moon-gate-x"] = new byte[8], ["moon-gate-y"] = new byte[8],
        ["creature-hit-points"] = [.. Enumerable.Repeat((byte)100, 0x44)], ["creature-companion"] = [.. Enumerable.Repeat(Rat, 0x24)],
        ["creature-number"] = [.. Enumerable.Repeat((byte)1, 0x44)], ["weapon-damage"] = [.. Enumerable.Repeat((byte)200, 16)],
        ["weapon-ranged"] = [0, 0, 0, 1, 0, 0, 0, 1, 1, 1, 0, 1, 0, 1, 1, 0], ["armour-defence"] = [.. Enumerable.Repeat((byte)255, 8)],
        ["walkable"] = [4, FloorTile, 0], ["ground-past-north"] = new byte[256], ["ambusher"] = [.. Enumerable.Repeat(Rat, 8)],
        ["spell-cost"] = [.. Enumerable.Repeat((byte)5, 26)], ["spell-recipe"] = [.. Enumerable.Range(0, 26).Select(_ => (byte)0x60)],
        ["dungeon-step-x"] = [255, 0, 1, 0], ["dungeon-step-y"] = [0, 255, 0, 1], ["dungeon-ground"] = new byte[32],
        ["dungeon-view"] = [.. Enumerable.Range(0, 0x78).Select(i => (byte)i)], ["altar-room-exit"] = [.. Enumerable.Repeat((byte)18, 12)],
        ["altar-room-place-x"] = new byte[25], ["altar-room-place-y"] = new byte[25], ["altar-room-stones"] = [0x0F, 0x33, 0x55]
    };

    private static void Type(Ultima4Session session, params ushort[] keys)
    {
        foreach (var key in keys)
            session.Press(key);
    }

    private static ushort[] Word(string text) => [.. text.Select(letter => (ushort)letter), Ultima4Session.Enter];

    [Fact]
    public void SpellIsLostWhereItDoesNotWork()
    {
        var session = Start(party => { var mixtures = party.Mixtures; mixtures['F' - 'A'] = 2; });
        session.Start(() => session.RunFightRoutine("cast", []));
        Type(session, 'f');
        Assert.Equal((1, 50), (session.Party.Mixtures['F' - 'A'], (int)session.Party.Members[0].MagicPoints));
        Assert.Equal(Ultima4Wait.None, session.Waiting);
    }

    [Fact]
    public void CureTakesMagicPointsAndPoison()
    {
        var session = Start(party =>
        {
            var mixtures = party.Mixtures;
            mixtures['C' - 'A'] = 1;
            party.Members[0].Status = Ultima4Character.Poisoned;
        });
        session.Start(() => session.RunFightRoutine("cast", []));
        Type(session, 'c');
        Assert.Equal((45, Ultima4Character.Good), ((int)session.Party.Members[0].MagicPoints, session.Party.Members[0].Status));
    }

    [Fact]
    public void NegatedMagicCostsPointsAndFails()
    {
        var session = Start(party =>
        {
            var mixtures = party.Mixtures;
            mixtures['C' - 'A'] = 1;
            party.Members[0].Status = Ultima4Character.Poisoned;
        });
        (session.Aura, session.AuraTurns) = ((byte)'N', 5);
        session.Start(() => session.RunFightRoutine("cast", []));
        Type(session, 'c');
        Assert.Equal((45, Ultima4Character.Poisoned), ((int)session.Party.Members[0].MagicPoints, session.Party.Members[0].Status));
    }

    [Theory]
    [InlineData("bc", Ultima4Session.Enter, 1, 4)]
    [InlineData("cbb", Ultima4Session.Enter, 1, 3)]
    [InlineData("ab", Ultima4Session.Enter, 0, 4)]
    [InlineData("bc", Ultima4Session.Escape, 0, 5)]
    public void MixingNeedsTheRightReagents(string chosen, ushort end, int mixtures, int leftOfSecond)
    {
        var session = Start(party => { var reagents = party.Reagents; for (var i = 0; i < 8; i++) reagents[i] = 5; });
        session.Start(() => session.RunFightRoutine("mix", []));
        Type(session, ['a', .. chosen.Select(letter => (ushort)letter), end]);
        if (session.Waiting != Ultima4Wait.None)
            Type(session, Ultima4Session.Escape);
        Assert.Equal((mixtures, leftOfSecond), (session.Party.Mixtures[0], (int)session.Party.Reagents[1]));
    }

    [Fact]
    public void WonFightLeavesAChestAndGivesExperience()
    {
        var session = Start();
        session.LoadSurroundings();
        session.Objects.Tile[2] = session.Objects.Shown[2] = Zorn;
        (session.Objects.X[2], session.Objects.Y[2]) = (101, 100);
        session.Start(() => session.RunFightRoutine("fight", [2]));
        for (var turns = 0; turns < 400 && session.Waiting != Ultima4Wait.None; turns++)
        {
            // Strikes whoever is next to the first character, or waits for them.
            var field = session.Battlefield;
            var near = Enumerable.Range(0, 16).Where(i => field.Tile[i] != 0).FirstOrDefault(i =>
                Math.Abs(field.X[i] - field.MemberX[0]) + Math.Abs(field.Y[i] - field.MemberY[0]) == 1, -1);
            if (near < 0)
            {
                Type(session, Ultima4Session.Space);
                continue;
            }
            Type(session, Attack, (field.X[near] - field.MemberX[0], field.Y[near] - field.MemberY[0]) switch
            {
                (1, 0) => Ultima4Session.Right,
                (-1, 0) => Ultima4Session.Left,
                (0, 1) => Ultima4Session.Down,
                _ => Ultima4Session.Up
            });
        }
        Assert.Equal(Ultima4Wait.None, session.Waiting);
        Assert.Equal(Ultima4Scene.Outdoors, session.Scene);
        Assert.True(session.Party.Members[0].Experience > 0);
        Assert.Equal(0x3C, session.Objects.Tile[31]);
        Assert.Equal((101, 100), (session.Objects.X[31], session.Objects.Y[31]));
        Assert.Equal(0, session.Objects.Tile[2]);
    }

    [Fact]
    public void FleeingUnhurtFromEvilCostsValorAndSacrifice()
    {
        var session = Start();
        session.LoadSurroundings();
        session.Objects.Tile[0] = Zorn;
        (session.Objects.X[0], session.Objects.Y[0]) = (101, 100);
        session.Start(() => session.RunFightRoutine("fight", [0]));
        Type(session, Ultima4Session.Down);
        Assert.Equal(Ultima4Wait.None, session.Waiting);
        // Two for leaving and two for the lost fight.
        Assert.Equal((46, 48), (session.Party.Karma[(int)Ultima4Virtue.Valor], (int)session.Party.Karma[(int)Ultima4Virtue.Sacrifice]));
    }

    [Fact]
    public void AltarGivesItsStoneOnce()
    {
        var session = StartDungeon();
        session.Cells[0] = 0xB0;
        session.Under = 0xB0;
        session.Start(() => session.RunFightRoutine("search", []));
        Assert.Equal((1, 55, 200), (session.Party.Stones, session.Party.Karma[(int)Ultima4Virtue.Honor], (int)session.Party.Members[0].Experience));
        var again = StartDungeon(party => party.Stones = 1);
        again.Under = 0xB0;
        again.Start(() => again.RunFightRoutine("search", []));
        Assert.Equal(0, again.Party.Members[0].Experience);
    }

    [Fact]
    public void WindsPutOutTheLight()
    {
        var session = StartDungeon();
        session.Under = 0x80;
        session.Start(() => session.RunFightRoutine("hazard", []));
        Assert.Equal(0, session.Party.Lit);
    }

    [Fact]
    public void SavedDungeonIsPlayedOnWhereItWas()
    {
        var session = StartDungeon(party => party.Level = 1, files => files["DNGMAP.SAV"][64 + 1] = 0xF0);
        session.Scene = Ultima4Scene.Outdoors;
        session.Start(() => session.RunFightRoutine("resume", []));
        Assert.Equal((Ultima4Scene.Dungeon, Ultima4Wait.Command), (session.Scene, session.Waiting));
        Assert.Equal((0xF0, 0xF0), (session.Cells[64 + 1], (int)session.Ahead));
    }

    [Fact]
    public void ViewIsDrawnInFullOnlyWhenSomethingChanged()
    {
        var session = StartDungeon();
        session.Redraw();
        var first = Assert.Single(session.TakeEvents().OfType<Ultima4DungeonViewEvent>());
        Assert.Equal(0x14, first.Parts[0].Operation);
        session.Redraw();
        Assert.Empty(session.TakeEvents().OfType<Ultima4DungeonViewEvent>());
        session.Cells[1] = 0xF0;
        session.Redraw();
        Assert.Single(session.TakeEvents().OfType<Ultima4DungeonViewEvent>());
    }

    [Fact]
    public void RoomIsLeftByOneSideAndTriggersChangeIt()
    {
        var session = StartDungeon(party => (party.Size, party.Facing) = (2, 1), files =>
        {
            var room = files["DUNGEON"].AsSpan(512, 256);
            // A step on column 1, row 9 turns column 5, row 5 into lava.
            room[0] = 0x4C;
            (room[1], room[2]) = (0x19, 0x55);
            for (var side = 0; side < 4; side++)
                for (var i = 0; i < 8; i++)
                    (room[0x40 + side * 16 + i], room[0x48 + side * 16 + i]) = ((byte)(i + 1), 10);
            room[0x80..(0x80 + 121)].Fill(FloorTile);
        });
        session.Under = 0xD0;
        session.Start(() => session.RunFightRoutine("room", []));
        Type(session, Ultima4Session.Up, Ultima4Session.Down);
        Assert.Equal(0x4C, session.View[5 * 11 + 5]);
        Assert.Equal((11, 0), (session.ExitRow, (int)session.ExitColumn));
        Type(session, Ultima4Session.Down);
        // The first walks back and leaves on the same side.
        Type(session, Ultima4Session.Down);
        Assert.Equal(Ultima4Wait.None, session.Waiting);
        Assert.Equal((3, 1), (session.Party.Facing, (int)session.Party.Y));
    }

    [Fact]
    public void RightWordAndStoneOpenTheWayDown()
    {
        var session = StartDungeon(party => (party.Location, party.Stones, party.Level) = (24, 0xFF, 2));
        session.Cells[2 * 64] = session.Under = 0xB0;
        session.Start(() => session.RunFightRoutine("stone", []));
        Type(session, [.. Word("VIRTUEC"), .. Word("stonec")]);
        Assert.Equal((0x20, 0xFF), (session.Cells[2 * 64], (int)session.Party.Stones));
    }

    private static Ultima4Session StartDungeon(Action<Ultima4Party>? change = null, Action<Dictionary<string, byte[]>>? files = null)
    {
        var session = Start(party =>
        {
            (party.X, party.Y, party.Facing, party.Location, party.Lit) = (0, 0, 2, 17, 50);
            change?.Invoke(party);
        }, files);
        session.LoadDungeon();
        session.Scene = Ultima4Scene.Dungeon;
        return session;
    }
}
