using OpenSosaria.Client;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// Spells where only the manual's chart allows them, and the tremor, with the player's own tables and texts. Name the module's directory in
/// OPENSOSARIA_U5_MODULE; without it there is nothing to test. See docs/differences/ultima5.md.
/// </summary>
public sealed class Ultima5CastingTests
{
    private const byte Outdoors = 0, Town = 5, FirstDungeon = 0x21, InFight = 0xFF, Mixed = 5, Points = 30, Rock = 0xB0, Chest = 0x40;
    private const int Member = 0, MostKeys = 10;
    private const ushort East = 0x102;

    private static Ultima5DosModule? Module { get; } = Environment.GetEnvironmentVariable("OPENSOSARIA_U5_MODULE") is { } directory ? Ultima5DosModule.Load(directory) : null;

    private static Ultima5Session Begin(Ultima5DosModule module, byte location, ushort seed = 1)
    {
        var session = module.CreateSession(new Ultima5HostTests.Files(module), seed);
        var state = session.State;
        module.OriginalFile("INIT.GAM")!.CopyTo(state.Save, 0);
        (state.Location, state.X, state.Y, state.Floor, state.PartyCount, state.ActivePlayer, state.TorchLight, state.SpellLight) = (location, 1, 1, 0, 1, Member, 0, 0);
        var caster = state.Character(Member);
        (caster.Status, caster.MagicPoints, caster.Level, caster.Intelligence) = (Ultima5Character.Good, Points, 8, Points);
        for (var spell = 0; spell < Ultima5State.SpellKinds; spell++)
            state.Spells(spell) = Mixed;
        return session;
    }

    /// <summary>Casts to the east if a direction is asked for.</summary>
    /// <returns>What the command means for the turn.</returns>
    private static int? Cast(Ultima5DosModule module, Ultima5Session session, Ultima5Spell spell)
    {
        int? result = null;
        session.Start(async () => result = await session.RunMagic("cast", []));
        foreach (var letter in module.Text()["spell-letters", (int)spell])
            session.Press(letter);
        session.Press(13);
        for (var key = 0; key < MostKeys && session.Waiting != Ultima5Wait.None; key++)
            session.Press(East);
        return result;
    }

    public static TheoryData<int, byte> NewPlaces()
    {
        var places = new TheoryData<int, byte>();
        foreach (var spell in (Ultima5Spell[])[Ultima5Spell.DispelField, Ultima5Spell.MagicLock, Ultima5Spell.MagicUnlock, Ultima5Spell.ChangeWind, Ultima5Spell.Locate, Ultima5Spell.XRay])
            foreach (var place in (byte[])[Outdoors, Town, FirstDungeon])
                places.Add((int)spell, place);
        return places;
    }

    [Theory]
    [MemberData(nameof(NewPlaces))]
    public void The_charts_spells_work_everywhere_but_in_fights(int spell, byte location)
    {
        if (Module is not { } module)
            return;
        var session = Begin(module, location);
        var before = session.State.Dungeon.ToArray();
        Assert.Equal(Ultima5Session.TurnTaken, Cast(module, session, (Ultima5Spell)spell));
        Assert.Equal(Mixed - 1, session.State.Spells(spell));
        Assert.Equal(before, session.State.Dungeon.ToArray());
    }

    [Theory]
    [InlineData(Town)]
    [InlineData(FirstDungeon)]
    public void Locate_tells_where_the_entrance_lies(byte location)
    {
        if (Module is not { } module)
            return;
        var session = Begin(module, location);
        Cast(module, session, Ultima5Spell.Locate);
        var runes = session.TakeEvents().OfType<Ultima5CharacterEvent>().Where(shown => shown.Font != 0 && shown.Code is >= (byte)'A' and <= (byte)'P').Select(shown => shown.Code - 'A').ToArray();
        var rules = module.Rules();
        int x = rules.PlaceColumns[location - 1], y = rules.PlaceRows[location - 1];
        Assert.Equal([y >> 4, y & 15, x >> 4, x & 15], runes);
    }

    [Fact]
    public void Sight_reaches_through_rock_in_dungeons()
    {
        if (Module is not { } module)
            return;
        var session = Begin(module, FirstDungeon);
        session.State.Dungeon.Fill(Rock);
        session.State.Dungeon[1 * 8 + 1] = 0;
        session.State.Dungeon[1 * 8 + 3] = Chest;
        session.TakeEvents();
        // The party looks at a chest two cells to the east, with rock between, and without a light.
        session.State.At(0x6603) = 1;
        Cast(module, session, Ultima5Spell.XRay);
        var drawn = session.TakeEvents().OfType<Ultima5DrawEvent>().Where(drawing => drawing.Operation is Ultima5Drawing.Sprite && drawing.Numbers[0] == (int)Ultima5PictureFile.Items);
        Assert.NotEmpty(drawn);
    }

    [Fact]
    public void The_tremor_reaches_every_enemy()
    {
        if (Module is not { } module)
            return;
        const int foes = 6;
        const byte nimble = 30, hitPoints = 100;
        var session = Begin(module, InFight);
        session.State.Actors.AsSpan().Clear();
        for (var i = 0; i < Ultima5Object.Count; i++)
            session.State.Object(i).Tile = 0;
        var caster = session.Actor(0);
        (caster.Flags, caster.Number, caster.X, caster.Y) = (Ultima5ActorFlags.Member, Member, 5, 9);
        for (byte i = 1; i <= foes; i++)
        {
            var foe = session.Actor(i);
            (foe.Flags, foe.Number, foe.Thing, foe.Dexterity, foe.HitPoints, foe.X, foe.Y) = (Ultima5ActorFlags.Foe, 0x14, i, nimble, hitPoints, i, 2);
            session.State.Object(i).Tile = Ultima5Foe.TileOf(0x14);
        }
        session.State.Acting = 0;
        Cast(module, session, Ultima5Spell.Tremor);
        for (var i = 1; i <= foes; i++)
            Assert.InRange(session.Actor(i).HitPoints, 1, hitPoints - 1);
    }
}
