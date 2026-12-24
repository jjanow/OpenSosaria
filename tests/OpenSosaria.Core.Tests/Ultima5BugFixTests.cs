using System.Collections;
using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

/// <summary>
/// The mistakes of the DOS program that OpenSosaria does not make. Each is tried with the switch of the replays, which keeps it, and without. See
/// docs/re/ultima5/original-bugs.md. On invented data.
/// </summary>
public class Ultima5BugFixTests
{
    private const byte InFight = 0xFF, Doom = 0x28, FirstDungeon = 0x21, Town = 5, Person = 0x40, Male = 0x0B, Female = 0x0C;
    private const int Side = 32, FoeIndex = 6;

    /// <summary>Has something under every name.</summary>
    private sealed class Every<T>(Dictionary<string, T> known, Func<string, T> make) : IReadOnlyDictionary<string, T>
    {
        public T this[string key] => TryGetValue(key, out var value) ? value : throw new KeyNotFoundException(key);
        public bool TryGetValue(string key, out T value)
        {
            if (!known.TryGetValue(key, out value!))
                value = make(key);
            return true;
        }
        public bool ContainsKey(string key) => true;
        public IEnumerable<string> Keys => known.Keys;
        public IEnumerable<T> Values => known.Values;
        public int Count => known.Count;
        public IEnumerator<KeyValuePair<string, T>> GetEnumerator() => known.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>Tables of zeros but for the values given, and texts that are their own names in brackets.</summary>
    private static Ultima5Session Begin(bool asProgram, byte location, Dictionary<string, byte[]>? tables = null, Dictionary<string, string>? texts = null,
        Dictionary<string, byte[]>? files = null, ushort seed = 1)
    {
        const int enough = 0x400;
        var rules = new Ultima5Rules(new Every<byte[]>(tables ?? [], _ => new byte[enough])) { PlaysAsProgram = asProgram };
        var session = new Ultima5Session(new Ultima5MemoryFiles(files ?? []), new(new Every<string>(texts ?? [], name => $"[{name}]")), rules, new Ultima5Random(seed));
        session.State.Location = location;
        return session;
    }

    private static byte[] Table(params (int Index, byte Value)[] values)
    {
        var table = new byte[0x400];
        foreach (var (index, value) in values)
            table[index] = value;
        return table;
    }

    private static string Printed(Ultima5Session session) => string.Concat(session.TakeEvents().OfType<Ultima5CharacterEvent>().Select(shown => (char)(shown.Code & 0x7F)));

    private static Ultima5Actor Place(Ultima5Session session, int index, Ultima5ActorFlags flags, byte number, byte x = 5, byte y = 5)
    {
        var actor = session.Actor(index);
        (actor.Flags, actor.Number, actor.Thing, actor.HitPoints, actor.X, actor.Y) = (flags, number, (byte)index, 100, x, y);
        var thing = session.State.Object(index);
        (thing.Tile, thing.Shown, thing.X, thing.Y) = (Person, Person, x, y);
        return actor;
    }

    private static void Join(Ultima5Session session, int member, byte status = Ultima5Character.Good)
    {
        session.State.PartyCount = (byte)Math.Max(session.State.PartyCount, member + 1);
        var character = session.State.Character(member);
        (character.Status, character.HitPoints, character.MaximumHitPoints) = (status, 100, 100);
        character.Worn.Fill(Ultima5Character.Empty);
    }

    [Theory]
    [InlineData(true, -1)]
    [InlineData(false, 1)]
    public void TextIsFoundBehindItsOwnFirstLetter(bool asProgram, int place) =>
        Assert.Equal(place, Begin(asProgram, Town).FindText("NNAME", "name"));

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void LongWordsKeepTheirSeventeenthLetter(bool asProgram, bool isKept)
    {
        const string word = "abcdefghijklmnopqrs";
        var session = Begin(asProgram, Town);
        foreach (var letter in word)
            session.WriteLetter(letter | 0x80);
        session.WriteWord();
        Assert.Equal(isKept, Printed(session).Replace("\n", "") == word);
    }

    [Theory]
    [InlineData(true, 19, 0)]
    [InlineData(true, 20, 0)]
    [InlineData(true, 3, 3)]
    [InlineData(false, 19, 0)]
    [InlineData(false, 20, 3)]
    [InlineData(false, 3, 3)]
    public void EveningBringsMoreCreatures(bool asProgram, byte hour, int more)
    {
        const int usual = 1;
        var session = Begin(asProgram, 0);
        session.State.Hour = hour;
        Assert.Equal(usual + more, session.DangerHere());
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void MoonstoneUnderSomethingIsFoundOnce(bool asProgram, bool isFoundAgain)
    {
        const byte rock = 0x19, body = 0x1E, x = 3, y = 4;
        var session = Begin(asProgram, Town);
        var state = session.State;
        (session.StoneX(0), session.StoneY(0), session.StoneLocation(0), session.StoneFloor(0)) = (x, y, Town, 0);
        for (var stone = 1; stone < 8; stone++)
            session.StoneLocation(stone) = 1;
        foreach (var (index, tile) in new[] { (3, body), (4, rock) })
            (state.Object(index).Tile, state.Object(index).X, state.Object(index).Y, state.Object(index).Quality) = (tile, x, y, 0);
        Assert.Equal(isFoundAgain, session.DigUpMoonstone(0, y, x));
    }

    [Theory]
    [InlineData(true, 0x40, 0xFC, 0x40)]
    [InlineData(false, 0xFC, 0x40, 0x40)]
    public void EachPersonIsSwayedByItsOwnKind(bool asProgram, byte fourth, byte fifth, byte sixth)
    {
        // Seeds differ, so that chance leaves out nobody for good.
        bool isFifthSwayed = false, isSixthSwayed = false;
        for (ushort seed = 1; seed < 40; seed++)
        {
            const byte hatred = 1;
            var session = Begin(asProgram, Town, seed: seed);
            session.State.ShadowlordHere = hatred;
            foreach (var (number, tile) in new[] { (4, fourth), (5, fifth), (6, sixth) })
                (session.State.Person(number).Tile, session.State.Person(number).Hour[0]) = (tile, 8);
            session.Start(async () => await session.RunWorld("sway", []));
            isFifthSwayed |= session.State.Person(5).Conversation == Ultima5Person.Hateful;
            isSixthSwayed |= session.State.Person(6).Conversation == Ultima5Person.Hateful;
        }
        Assert.True(isFifthSwayed);
        Assert.True(isSixthSwayed);
    }

    /// <summary>One wall after another, each with a gap at the other end: about two legs for each wall.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void LongWaysAreWalkedToTheEnd(bool asProgram, bool arrives)
    {
        const byte wall = 0x4D, goalX = 0, goalY = 30;
        var barriers = new byte[0x20];
        barriers[wall >> 3] |= (byte)(0x80 >> (wall & 7));
        var session = Begin(asProgram, Town, new() { ["peoples-barriers"] = barriers });
        var state = session.State;
        for (var y = 1; y < Side; y += 2)
            for (var x = 0; x < Side; x++)
                state.Cells[y * Side + x] = x == (y / 2 % 2 == 0 ? 8 : 0) || y == 31 ? (byte)0 : wall;
        for (var y = 0; y < Side; y++)
            for (var x = 9; x < Side; x++)
                state.Cells[y * Side + x] = wall;
        (state.X, state.Y) = (31, 0);
        var person = state.Person(1);
        (person.Tile, person.X, person.Y, person.Doing, person.Object, person.RoutePosition) = (Person, 0, 0, Ultima5Person.WalksToGoal, 1, -1);
        (person.HomeX[0], person.HomeY[0]) = (goalX, goalY);
        person.HomeX[1..].Fill(goalX);
        person.HomeY[1..].Fill(goalY);
        (state.Object(1).Tile, state.Object(1).X, state.Object(1).Y) = (Person, 0, 0);
        for (var turn = 0; turn < 600 && person.Doing != Ultima5Person.Stays; turn++)
            session.MovePeople(12);
        Assert.Equal(arrives, (person.X, person.Y) == (goalX, goalY));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void OneWhoReachesALadderDoesNotStopTheOthers(bool asProgram, bool moves)
    {
        var session = Begin(asProgram, Town);
        foreach (var number in (int[])[1, 2])
        {
            var person = session.State.Person(number);
            (person.Tile, person.X, person.Y, person.Object, person.RoutePosition) = (Person, (short)(number * 5), 5, (short)number, -1);
            person.Doing = number == 1 ? Ultima5Person.WalksToLadder : Ultima5Person.IsElsewhere;
            person.HomeX.Fill(9);
        }
        session.MovePeople(12);
        Assert.Equal(moves, session.State.Person(2).X == 9);
    }

    [Theory]
    [InlineData(true, 1, 0)]
    [InlineData(false, 1, 0xFF)]
    public void DoomLeadsToTheUnderworld(bool asProgram, byte x, byte floor)
    {
        var session = Begin(asProgram, Doom, new() { ["place-columns"] = Table((Doom - 1, x)) });
        session.LeaveDungeon();
        Assert.Equal((x, floor, (byte)0), (session.State.X, session.State.Floor, session.State.Location));
    }

    [Fact]
    public void OtherDungeonsStillLeadToBritannia()
    {
        var session = Begin(false, FirstDungeon);
        session.LeaveDungeon();
        Assert.Equal(0, session.State.Floor);
    }

    [Theory]
    [InlineData(true, "[exit-what]")]
    [InlineData(false, "[board-not-here]")]
    public void VehiclesAreNotForDungeons(bool asProgram, string answer)
    {
        var session = Begin(asProgram, FirstDungeon);
        session.State.Vehicle = 0x1C;
        session.Start(async () => await session.RunWorld("exit-vehicle", []));
        Assert.Contains(answer, Printed(session));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void SettingSailsTakesATurn(bool asProgram, int turn)
    {
        const byte ship = 0x24, sails = 0x20;
        var session = Begin(asProgram, 0);
        session.State.Vehicle = ship;
        int? result = null;
        session.Start(async () => result = await session.RunWorld("yell", []));
        Assert.Equal((turn, sails), (result, session.State.Vehicle));
    }

    // No key that is no command takes a turn, in either.
    [Theory]
    [InlineData(true, 'D')]
    [InlineData(false, 'D')]
    [InlineData(false, 'W')]
    [InlineData(false, '#')]
    public void WhatIsNoCommandTakesNoTurn(bool asProgram, char key)
    {
        int? result = null;
        var session = Begin(asProgram, 0);
        session.Start(async () => result = await session.RunMagic("command", [key]));
        Assert.Equal(0, result);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void GlassSwordBreaksForItsOwner(bool asProgram, bool isOwners)
    {
        const int owner = 2, place = 1;
        var session = Begin(asProgram, InFight);
        for (var member = 0; member < 3; member++)
        {
            Join(session, member);
            session.State.Character(member).Worn[2] = Ultima5Attack.GlassSword;
        }
        Place(session, place, Ultima5ActorFlags.Member, owner);
        Place(session, FoeIndex, Ultima5ActorFlags.Foe, 0);
        session.AttackInUse = Ultima5Attack.GlassSword;
        session.DamageOf(FoeIndex, place);
        Assert.Equal(isOwners, session.State.Character(owner).Worn[2] == Ultima5Character.Empty);
        Assert.Equal(!isOwners, session.State.Character(place).Worn[2] == Ultima5Character.Empty);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CharmedFoeFightsWithItsOwnSkill(bool asProgram)
    {
        const int tries = 200;
        var hits = 0;
        for (ushort seed = 1; seed <= tries; seed++)
        {
            var session = Begin(asProgram, InFight, seed: seed);
            Place(session, FoeIndex, Ultima5ActorFlags.Foe | Ultima5ActorFlags.Charmed, 0).Dexterity = 30;
            Place(session, FoeIndex + 1, Ultima5ActorFlags.Foe | Ultima5ActorFlags.Asleep, 0);
            hits += session.Hits(Ultima5Attack.BareHands, FoeIndex, FoeIndex + 1) ? 1 : 0;
        }
        Assert.Equal(!asProgram, hits == tries);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void PolearmThatMissesStrikesNobody(bool asProgram, bool strikes)
    {
        var hasStruck = false;
        for (ushort seed = 1; seed < 60; seed++)
        {
            var session = Begin(asProgram, InFight, seed: seed);
            Place(session, 0, Ultima5ActorFlags.Member, 0, 1, 5);
            Place(session, FoeIndex, Ultima5ActorFlags.Foe, 0, 5, 5);
            Place(session, FoeIndex + 1, Ultima5ActorFlags.Foe, 0, 5, 6);
            session.AttackInUse = Ultima5Attack.Halberd;
            hasStruck |= session.Shoot(0, false, 5, 5, 0) >= 0;
        }
        Assert.Equal(strikes, hasStruck);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void WaitingBetweenWallsIsNoStep(bool asProgram, bool countsAsMoved)
    {
        var hasMoved = false;
        for (ushort seed = 1; seed < 60000; seed += 101)
        {
            // Only the cell to the north is free, where all but some of the tries do not lead.
            const byte onLand = 4, grass = 5;
            var kinds = new byte[0x40];
            kinds.AsSpan().Fill(onLand);
            var session = Begin(asProgram, InFight, new() { ["movement-kinds"] = kinds }, seed: seed);
            session.State.Field.Fill(grass);
            Place(session, 0, Ultima5ActorFlags.Member, 0, 5, 8);
            var foe = Place(session, FoeIndex, Ultima5ActorFlags.Foe, 0, 5, 5);
            foreach (var (x, y) in new[] { (4, 5), (6, 5), (5, 6) })
                session.State.Cell(y, x) = 0xFF;
            hasMoved |= session.StepFoe(FoeIndex) && (foe.X, foe.Y) == ((byte)5, (byte)5);
        }
        Assert.Equal(countsAsMoved, hasMoved);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 9)]
    public void FoeThatThePartyFledFromStays(bool asProgram, byte left)
    {
        const int foe = 9;
        foreach (var isWon in (bool[])[false, true])
        {
            var session = Begin(asProgram, InFight);
            session.State.Aside[foe * Ultima5Object.Length] = left == 0 ? Person : left;
            session.IsWon = (byte)(isWon ? 1 : 0);
            session.Start(async () => await session.RunFights("end", [foe]));
            Assert.Equal(isWon ? 0 : left, session.State.Object(foe).Tile);
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void SleepingPotionWorksOnWhoDrinksIt(bool asProgram, bool isDrinker)
    {
        const int sleepColour = 4, place = 1, member = 2;
        for (ushort seed = 1; seed < 20; seed++)
        {
            var session = Begin(asProgram, InFight, seed: seed);
            for (var i = 0; i < 4; i++)
                Join(session, i);
            Place(session, 0, Ultima5ActorFlags.Member, 0);
            Place(session, place, Ultima5ActorFlags.Member, member);
            Place(session, member, Ultima5ActorFlags.Member, 3);
            session.State.Acting = place;
            session.State.Potions(sleepColour) = 1;
            session.Start(async () => await session.RunMagic("potion", [sleepColour]));
            if (session.State.Character(member).Status != Ultima5Character.Asleep && session.State.Character(3).Status != Ultima5Character.Asleep)
                continue;
            Assert.Equal(isDrinker, session.Actor(place).Is(Ultima5ActorFlags.Asleep));
            return;
        }
        Assert.Fail("No potion put anybody to sleep.");
    }

    [Theory]
    [InlineData(true, "[glance-6]")]
    [InlineData(false, "[glance-0]")]
    public void TrapdoorBelowAHoleIsHidden(bool asProgram, string sight)
    {
        const byte trapdoor = 0x61, hole = 8;
        var session = Begin(asProgram, FirstDungeon);
        Join(session, 0);
        var state = session.State;
        (state.X, state.Y, state.TorchLight, state.ActivePlayer) = (3, 3, 100, 0);
        state.Dungeon.Fill(trapdoor | hole);
        session.Start(async () => await session.RunDungeon("look", []));
        if (session.Waiting != Ultima5Wait.None)
            session.Press(0x103);
        Assert.Contains(sight, Printed(session));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void CodexSpeaksForTheNextTask(bool asProgram, int shrine)
    {
        // The tasks of the first two shrines are open, and the Codex was read for the first.
        var session = Begin(asProgram, 0, files: new() { ["MISCMAPS.DAT"] = new byte[0x1000], ["MISCMSG.DAT"] = new byte[0x4000] });
        var state = session.State;
        (state.ShrineTasks, state.CodexTasks) = (3, 1);
        state.Cell(0, 0) = 0x11;
        session.Start(async () => await session.RunEnding("visit"));
        for (var i = 0; i < 20 && session.Waiting != Ultima5Wait.None; i++)
            session.Press(' ');
        Assert.Equal(1 | 1 << shrine, state.CodexTasks);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void ShipwrightKnowsLadies(int seed)
    {
        // The same letters stand for the sex everywhere: 0B and 0C.
        foreach (var (asProgram, sex, word) in new[] { (true, Female, "[ship-sir]"), (false, Female, "[ship-lady]"), (false, Male, "[ship-sir]") })
        {
            var session = Begin(asProgram, Town, seed: (ushort)seed, files: new() { ["SHOPPE.DAT"] = new byte[0x4000] });
            session.State.Character(0).Sex = sex;
            session.Start(async () => await session.CloseShipDeal(0, false, false));
            Assert.Contains(word, Printed(session));
        }
    }

    /// <summary>One with a foe beside it that comes in the night. The dead stay dead.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AmbushRaisesNobody(bool asProgram, bool staysDead)
    {
        const int guard = 2, hours = 9, camp = 1;
        var ambushes = 0;
        for (ushort seed = 1; seed < 400 && ambushes == 0; seed++)
        {
            var session = Begin(asProgram, InFight, new() { ["foes"] = Table((6, 1)) }, seed: seed);
            for (var member = 0; member < 3; member++)
                Join(session, member, member == 0 ? Ultima5Character.Dead : Ultima5Character.Good);
            var begins = false;
            session.Start(async () => begins = await session.Camp(hours, guard, camp));
            if (!begins)
                continue;
            ambushes++;
            Assert.Equal(staysDead, session.State.Character(0).Status == Ultima5Character.Dead);
        }
        Assert.Equal(1, ambushes);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ShotAtNobodyTakesAnArrow(bool asProgram, bool isKept)
    {
        const byte range = 9, north = 3;
        var session = Begin(asProgram, InFight, new() { ["attack-ranges"] = Table((Ultima5Attack.Bow, range)), ["attack-damage"] = Table((Ultima5Attack.Bow, 10)), ["fly-over-tiles"] = [.. Enumerable.Repeat((byte)0xFF, 0x40)] });
        Join(session, 0);
        session.State.Character(0).Worn[2] = Ultima5Attack.Bow;
        Place(session, 0, Ultima5ActorFlags.Member, 0);
        ref var arrows = ref session.State.At(0x57C0 + Ultima5Attack.Arrows);
        arrows = 10;
        session.Start(async () => await session.RunFights("attack", [1, 0]));
        foreach (var key in (ushort[])[0x100 + north, 0x100 + north, 13])
            if (session.Waiting != Ultima5Wait.None)
                session.Press(key);
        Assert.Equal(isKept ? 10 : 9, session.State.At(0x57C0 + Ultima5Attack.Arrows));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void TextsAreNoLightAtTheEdgeOfTheWorld(bool asProgram, bool isSeen)
    {
        // By night at 2, 2 with the loaded map going round the world's edge. The wall two cells away is beyond the party's light, and no lamp is near.
        const byte grass = 5, wall = 0x4F, corner = 0xF0, place = 2;
        const int half = 6, row = 5, column = 7;
        var distances = Table([.. Enumerable.Range(0, half * half).Select(i => (i, (byte)((5 - i / half) * (5 - i / half) + (5 - i % half) * (5 - i % half))))]);
        var session = Begin(asProgram, 0, new()
        {
            ["opaque-tiles"] = [wall], ["light-tiles"] = [], ["distances"] = distances, ["texts-taken-for-light"] = [.. Enumerable.Repeat((byte)'e', 0x500)]
        });
        session.State.Cells.AsSpan().Fill(grass);
        (session.State.CornerX, session.State.CornerY) = (corner, corner);
        session.State.Cell(place, place + column - row) = wall;
        session.FindSight(place - corner, place - corner, 1);
        Assert.Equal(isSeen ? wall : (byte)0xFF, session.State.View[row * Side + column]);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void LampsLightNothingOnTheOtherSide(bool asProgram, bool lights)
    {
        // The last column of the map's row has a lamp. What it lights must not come up at the row's other end.
        const byte lamp = 0x2A, floor = 0x44;
        var session = Begin(asProgram, Town, new() { ["light-tiles"] = [lamp], ["opaque-tiles"] = [0xEE] });
        session.State.Cells.AsSpan().Fill(floor);
        session.State.Cells[10 * Side + Side - 1] = lamp;
        session.FindLight();
        Assert.NotEqual(0, session.State.Field[10 * Side + Side - 2]);
        Assert.Equal(lights, session.State.Field[11 * Side] != 0 || session.State.Field[10 * Side] != 0);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void SleepPastMidnightEndsInTime(bool asProgram, byte wakes)
    {
        // An hour's sleep from eleven in the evening.
        var session = Begin(asProgram, Town, new() { ["peoples-barriers"] = new byte[0x40] }, files: new() { ["CASTLE.DAT"] = new byte[0x8000], ["TOWNE.DAT"] = new byte[0x8000] });
        Join(session, 0);
        (session.State.Hour, session.State.X, session.State.Y) = (23, 10, 10);
        session.Start(async () => await session.RunWorld("bed", []));
        session.Press('1');
        Assert.Equal(wakes, session.State.Hour);
    }

    [Theory]
    [InlineData(true, -3)]
    [InlineData(false, 0)]
    public void TrollsPayNobody(bool asProgram, int toll)
    {
        for (ushort seed = 1; seed < 400; seed++)
        {
            var session = Begin(asProgram, 0, seed: seed);
            Join(session, 0);
            (session.State.Vehicle, session.State.Gold, session.State.Character(0).Strength) = (0x1C, 100, 34);
            session.Start(async () => await session.RunWorld("trolls", []));
            if (session.Waiting == Ultima5Wait.None)
                continue;
            session.Press('Y');
            Assert.Equal(100 - toll, session.State.Gold);
            return;
        }
        Assert.Fail("No trolls came.");
    }

    /// <summary>The DOS edition's sight blinks. An edition whose sight does not is told at every turn of the view.</summary>
    [Fact]
    public void The_sight_is_told_at_every_turn_and_drawn_at_every_second()
    {
        var session = Begin(asProgram: false, 0xFF);
        Place(session, 0, Ultima5ActorFlags.Member, 0);
        // In stopped time nothing needs the tables of what moves.
        (session.State.Acting, session.State.ViewShown, session.State.Aura) = (0, 1, (byte)'T');
        (session.State.Aims, session.State.AimX, session.State.AimY) = (1, 7, 5);
        session.TakeEvents();
        var turns = Enumerable.Range(0, 4).Select(_ => { session.Redraw(); return session.TakeEvents().ToArray(); }).ToArray();
        Assert.All(turns, turn => Assert.Equal(new(7, 5), Assert.Single(turn.OfType<Ultima5SightEvent>())));
        Assert.Equal(2, turns.Count(turn => turn.OfType<Ultima5DrawEvent>().Any(drawing => drawing.Operation == Ultima5Drawing.Row)));
        session.State.Aims = 0;
        session.Redraw();
        Assert.Empty(session.TakeEvents().OfType<Ultima5SightEvent>());
    }
}
