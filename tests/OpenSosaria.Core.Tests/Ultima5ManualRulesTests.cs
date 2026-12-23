using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

/// <summary>The rules that were decided for the manual and against the DOS program, and the repair of armour. See docs/differences/ultima5.md. On invented data.</summary>
public class Ultima5ManualRulesTests
{
    private const byte InFight = 0xFF, Doom = 0x28, FirstDungeon = 0x21;
    private const ushort East = 0x102;
    private const int Things = 48, Attacks = 56, Tables = 64;

    private static Ultima5Rules Rules(bool asProgram, params (string Name, int Index, byte Value)[] values)
    {
        var tables = new Dictionary<string, byte[]>
        {
            ["foes"] = new byte[Things * 8], ["foe-traits"] = new byte[Things * 2], ["foe-ranges"] = new byte[Things], ["foe-missiles"] = new byte[Things],
            ["foe-companions"] = new byte[Things], ["attack-damage"] = new byte[Attacks], ["attack-ranges"] = new byte[Attacks], ["attack-missiles"] = new byte[Attacks],
            ["arms-defences"] = new byte[Things], ["recipes"] = new byte[Things], ["spell-places"] = new byte[Things], ["place-columns"] = new byte[Tables],
            ["place-rows"] = new byte[Tables]
        };
        foreach (var name in (string[])["spell-sound-steps", "spell-sound-starts", "spell-sound-falls", "spell-sound-added"])
            tables[name] = new byte[Tables];
        foreach (var (name, index, value) in values)
            tables[name][index] = value;
        return new(tables) { PlaysAsProgram = asProgram };
    }

    private static Ultima5Session Begin(Ultima5Rules rules, byte location, params string[] texts)
    {
        var session = new Ultima5Session(new Ultima5MemoryFiles([]), new(texts.ToDictionary(name => name, name => name[..1])), rules, new Ultima5Random(1));
        session.State.Location = location;
        return session;
    }

    private static int Run(Ultima5Session session, string name, params int[] arguments)
    {
        int? result = null;
        session.Start(async () => result = await session.RunFights(name, arguments));
        return result ?? 0;
    }

    [Theory]
    [InlineData(true, 0xD9)]
    [InlineData(false, 0xDB)]
    public void CloneTakesNightshade(bool asProgram, int expected)
    {
        var rules = Rules(asProgram, ("recipes", (int)Ultima5Spell.Clone, 0xD9), ("recipes", (int)Ultima5Spell.Kill, 0x04));
        Assert.Equal(expected, rules.Recipe((int)Ultima5Spell.Clone));
        Assert.Equal(0x04, rules.Recipe((int)Ultima5Spell.Kill));
    }

    [Theory]
    [InlineData((int)Ultima5Spell.DispelField, 3, 15)]
    [InlineData((int)Ultima5Spell.MagicLock, 5, 15)]
    [InlineData((int)Ultima5Spell.MagicUnlock, 5, 15)]
    [InlineData((int)Ultima5Spell.ChangeWind, 8, 14)]
    [InlineData((int)Ultima5Spell.Locate, 8, 14)]
    [InlineData((int)Ultima5Spell.XRay, 12, 14)]
    [InlineData((int)Ultima5Spell.Blink, 9, 9)]
    [InlineData((int)Ultima5Spell.Quickness, 15, 15)]
    [InlineData((int)Ultima5Spell.Kill, 1, 1)]
    public void SpellsWorkWhereEitherAllowsThem(int spell, byte program, int both)
    {
        Assert.Equal(program, (int)Rules(true, ("spell-places", spell, program)).SpellPlaces(spell));
        Assert.Equal(both, (int)Rules(false, ("spell-places", spell, program)).SpellPlaces(spell));
    }

    [Theory]
    [InlineData(true, 1, 0)]
    [InlineData(false, 3, 5)]
    public void SpidersSpitLikeSnakes(bool asProgram, int range, int missile)
    {
        var spider = Rules(asProgram, ("foe-ranges", Ultima5Foe.Spider, 1), ("foe-ranges", Ultima5Foe.Snake, 3), ("foe-missiles", Ultima5Foe.Snake, 5),
            ("foes", Ultima5Foe.Spider * 8 + 5, 10)).Foe(Ultima5Foe.Spider);
        Assert.Equal((range, missile, 10), (spider.Range, spider.Missile, spider.HitPoints));
    }

    private static Ultima5Session Dress(bool asProgram, byte location, byte aura, params byte[] worn)
    {
        var session = Begin(Rules(asProgram, ("arms-defences", 0, 1), ("arms-defences", 14, 7), ("arms-defences", 15, 10), ("arms-defences", 20, 1)), InFight);
        (session.State.LocationBefore, session.State.Aura) = (location, aura);
        var slots = session.State.Character(0).Worn;
        slots.Fill(Ultima5Character.Empty);
        worn.CopyTo(slots);
        return session;
    }

    [Fact]
    public void ArmourAndProtectionAddUp()
    {
        const byte helm = 0, plate = 14, mystic = 15, mainGauche = 20, protection = (byte)'P';
        Assert.Equal(0, Dress(false, 0, 0).ProtectionOf(0));
        Assert.Equal(9, Dress(false, 0, 0, helm, plate, mainGauche).ProtectionOf(0));
        Assert.Equal(12, Dress(false, 0, protection, helm, plate, mainGauche).ProtectionOf(0));
        Assert.Equal(3, Dress(true, 0, protection, helm, plate, mainGauche).ProtectionOf(0));
        // In Doom the program's own rule leaves only those who wear mystic armour protected.
        Assert.Equal(0, Dress(false, Doom, protection, helm, plate).ProtectionOf(0));
        Assert.Equal(14, Dress(false, Doom, protection, helm, mystic).ProtectionOf(0));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void PlateTakesPartOfAHit(bool asProgram, bool isWorn)
    {
        const int member = 0, foe = 6, hits = 200, damage = 20, usual = 7;
        const byte plate = 14;
        int most = 0, least = damage;
        var rules = Rules(asProgram, ("foes", 4, damage), ("arms-defences", plate, 10));
        for (ushort seed = 1; seed <= hits; seed++)
        {
            var session = new Ultima5Session(new Ultima5MemoryFiles([]), new(new Dictionary<string, string>()), rules, new Ultima5Random(seed));
            var state = session.State;
            state.Location = InFight;
            var character = state.Character(member);
            character.Worn.Fill(Ultima5Character.Empty);
            character.Worn[1] = plate;
            character.Armour = usual;
            var taken = damage - session.DamageOf(member, Place(session, foe, Ultima5ActorFlags.Foe, 0));
            (most, least) = (Math.Max(most, taken), Math.Min(least, taken));
        }
        Assert.Equal((1, isWorn ? 10 : usual), (least, most));
    }

    private static int Place(Ultima5Session session, int index, Ultima5ActorFlags flags, byte number)
    {
        var actor = session.Actor(index);
        (actor.Flags, actor.Number, actor.Thing, actor.HitPoints) = (flags, number, (byte)index, 100);
        return index;
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void MorningStarHitsByStrength(bool asProgram, bool always)
    {
        const int tries = 200;
        var hits = 0;
        for (ushort seed = 1; seed <= tries; seed++)
        {
            var session = new Ultima5Session(new Ultima5MemoryFiles([]), new(new Dictionary<string, string>()), Rules(asProgram), new Ultima5Random(seed));
            session.State.Location = InFight;
            var attacker = session.Actor(Place(session, 0, Ultima5ActorFlags.Member, 0));
            attacker.Dexterity = 1;
            session.State.Character(0).Strength = 30;
            Place(session, 6, Ultima5ActorFlags.Foe | Ultima5ActorFlags.Asleep, 0);
            hits += session.Hits(Ultima5Attack.MorningStar, 0, 6) ? 1 : 0;
        }
        Assert.Equal(always, hits == tries);
    }

    /// <summary>A dungeon of rock with the party in one cell, and behind the rock a chest that no way leads to.</summary>
    private static Ultima5Session InRock(bool asProgram, params string[] texts)
    {
        const byte rock = 0xB0, chest = 0x40;
        var session = Begin(Rules(asProgram, ("place-columns", FirstDungeon - 1, 0x12), ("place-rows", FirstDungeon - 1, 0x34)), FirstDungeon, texts);
        session.State.Dungeon.Fill(rock);
        (session.State.X, session.State.Y) = (1, 1);
        session.State.Dungeon[1 * 8 + 1] = 0;
        session.State.Dungeon[5 * 8 + 5] = chest;
        return session;
    }

    // The square of 22 by 22 cells holds each cell of the 8 by 8 more than once. Here the chest is in it twice both ways.
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 4)]
    public void GemShowsWhatNoWayLeadsTo(bool asProgram, int chests)
    {
        const int chestSign = 0x70;
        var session = InRock(asProgram);
        session.Start(async () => await session.ViewGemInDungeon());
        Assert.Equal(chests, session.TakeEvents().OfType<Ultima5CharacterEvent>().Count(shown => shown.Code == chestSign));
    }

    /// <summary>A field beside the party goes, on this floor only. The Sceptre still finds none outside dungeons.</summary>
    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(1, 1, false)]
    [InlineData(0, 0, false)]
    public void DispelWorksInPlaces(int isSpell, byte floor, bool isGone)
    {
        const byte town = 5, field = 0xEA;
        var session = Begin(Rules(false), town, "cast-direction", "cast-east");
        (session.State.X, session.State.Y) = (10, 10);
        var thing = session.State.Object(3);
        (thing.Tile, thing.X, thing.Y, thing.Floor) = (field, 11, 10, floor);
        int? result = null;
        session.Start(async () => result = await session.RunMagic("dispel", [isSpell]));
        if (isSpell != 0)
            session.Press(East);
        Assert.Equal((int)(isGone ? Ultima5Session.MagicResult.Succeeded : Ultima5Session.MagicResult.Failed), result);
        Assert.Equal(isGone ? 0 : field, session.State.Object(3).Tile);
    }
}
