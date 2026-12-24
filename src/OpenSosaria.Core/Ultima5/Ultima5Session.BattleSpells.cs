namespace OpenSosaria.Core;

/// <summary>Spells that work on those in a fight (overlays CAST and CAST2). See docs/re/ultima5/magic.md.</summary>
public sealed partial class Ultima5Session
{
    private const int SpellRange = 15, PlaceTries = 8;

    /// <summary>A spell that is aimed and flies like a weapon's shot (CAST_bfb2).</summary>
    private async Task<MagicResult> CastAt(byte attack)
    {
        AttackInUse = attack;
        await AttackWith(attack, State.Acting);
        return MagicResult.Told;
    }

    /// <summary>Shadowlords, Blackthorn and Lord British, whom no spell can change (CAST_bf80).</summary>
    private bool IsBeyondMagic(int index) => Actor(index).Number is Ultima5Foe.Shadowlord or Ultima5Foe.Blackthorn or Ultima5Foe.LordBritish;

    private static bool IsPlainFoe(Ultima5Actor actor) => actor.IsFoe && !actor.IsMember;

    /// <summary>Foes who do not withstand it flee with one hit point: the dead who walk (CAST_c3be), or all (CAST_cc18).</summary>
    private MagicResult Frighten(bool undeadOnly)
    {
        SoundSpell(undeadOnly ? 2 : 7);
        for (var index = 0; index < Ultima5Actor.Count; index++)
        {
            var actor = Actor(index);
            if (!IsPlainFoe(actor) || IsBeyondMagic(index) || undeadOnly && !rules.Foe(actor.Number).Is(Ultima5FoeTraits.Undead) || Resists(0, index, State.Acting))
                continue;
            actor.HitPoints = 1;
            actor.Set(Ultima5ActorFlags.Flees);
        }
        return MagicResult.Told;
    }

    /// <summary>A random cell where a creature can stand, in StepX and StepY.</summary>
    private bool FindRoom(byte tile, int tries)
    {
        for (var i = 0; i < tries; i++)
            if (PickCell() && CanStandInFight(State.StepY, State.StepX, tile))
                return true;
        return false;
    }

    /// <summary>A rat, a spider, a bat or a snake fights for the party (CAST_c430).</summary>
    private MagicResult SummonAnimal()
    {
        const int rat = 0x14, bat = 0x15, spider = 0x16, snake = 0x22;
        const byte anyAnimal = 0x90;
        SoundSpell(2);
        var animal = Random.Next(15) switch { < 6 => rat, < 11 => spider, < 14 => bat, _ => snake };
        if (!FindRoom(anyAnimal, PlaceTries) || PlaceFoe(animal, State.StepX, State.StepY) is not (>= 0 and var index))
            return MagicResult.Failed;
        AppearActor(index, Ultima5Foe.TileOf(animal));
        Actor(index).Set(Ultima5ActorFlags.Charmed);
        return MagicResult.Succeeded;
    }

    /// <summary>Four swarms of insects fight for the party, all from one cell (CAST_c734).</summary>
    private MagicResult SummonSwarm()
    {
        const int swarms = 4;
        SoundSpell(5);
        if (!FindRoom(Ultima5Foe.TileOf(Ultima5Foe.InsectSwarm), PlaceTries))
            return MagicResult.Failed;
        for (var swarm = 0; swarm < swarms; swarm++)
        {
            if (PlaceFoe(Ultima5Foe.InsectSwarm, State.StepX, State.StepY) is not (>= 0 and var index))
                return swarm == 0 ? MagicResult.Failed : MagicResult.Succeeded;
            Actor(index).Set(Ultima5ActorFlags.Charmed);
        }
        return MagicResult.Succeeded;
    }

    /// <summary>
    /// A daemon comes (CAST2_e6a2). It fights for the party, but against it if the caster of the spell is not clever enough. A scroll's always obeys.
    /// </summary>
    private MagicResult SummonDaemon(bool isScroll)
    {
        var tile = Ultima5Foe.TileOf(Ultima5Foe.Daemon);
        SoundSpell(isScroll ? 5 : 8);
        if (!FindRoom(tile, PlaceTries) || PlaceFoe(Ultima5Foe.Daemon, State.StepX, State.StepY) is not (>= 0 and var index))
            return MagicResult.Failed;
        Sweep(5, 500, 12000, 1, 0xAC8);
        AppearActor(index, tile);
        if (!isScroll && Ability(AbilityKind.Intelligence, State.Acting) <= Roll30())
        {
            PrintText("spell-oops");
            return MagicResult.Told;
        }
        Actor(index).Set(Ultima5ActorFlags.Charmed);
        return MagicResult.Succeeded;
    }

    /// <summary>The caster is somewhere else on the field, if one of seven tries finds room (CAST_c55c). Not in a dungeon's corridor.</summary>
    private MagicResult BlinkInFight()
    {
        const int tries = 7;
        if ((FightKind & DungeonFight) != 0)
            return MagicResult.Failed;
        SoundSpell(3);
        var actor = Actor(State.Acting);
        var thing = State.Object(actor.Thing);
        if (!FindRoom(thing.Tile, tries))
            return MagicResult.Failed;
        actor.X = thing.X = (byte)State.StepX;
        actor.Y = thing.Y = (byte)State.StepY;
        return MagicResult.Succeeded;
    }

    /// <summary>Foes who are unseen can be seen again (CAST_c6cc).</summary>
    private MagicResult Reveal()
    {
        SoundSpell(4);
        for (var index = 0; index < Ultima5Actor.Count; index++)
        {
            var actor = Actor(index);
            if (actor.IsMember || !actor.Is(Ultima5ActorFlags.Unseen))
                continue;
            actor.Clear(Ultima5ActorFlags.Unseen);
            State.Object(actor.Thing).Shown = State.Object(actor.Thing).Tile;
            PlaceObjects();
            ReportView();
        }
        return MagicResult.Told;
    }

    /// <summary>
    /// The ground shakes, and all hostile ones lose 1 to 20 hit points, as the manual says (CAST_c89e). The program spares the nimble.
    /// </summary>
    private MagicResult ShakeFoes()
    {
        const int most = 20;
        SoundSpell(6);
        ShakeView();
        for (var index = 0; index < Ultima5Actor.Count; index++)
            if (!Actor(index).IsFree && IsHostile(index) && (!rules.PlaysAsProgram || Roll30() >= Ability(AbilityKind.Evasion, index)))
            {
                FlashObject(index);
                HurtBySpell(Random.Next(most, 1), index, State.Acting);
                ShowWound(State.Acting, index);
            }
        return MagicResult.Told;
    }

    private void HurtBySpell(int points, int index, int caster) => AddExperience(caster, Damage(points, index));

    /// <summary>Aims a spell at someone in the field.</summary>
    /// <returns>Who is there, <see cref="NobodyThere"/>, or null if the player gave up.</returns>
    private async Task<int?> AimSpell(string prompt, int circle)
    {
        PrintText(prompt);
        if (await AimInFight(SpellRange, State.Acting) == 0)
            return null;
        SoundSpell(circle);
        return ActorAt(State.AimY, State.AimX);
    }

    private const int NobodyThere = -1;

    /// <summary>
    /// A hostile one changes sides: a foe fights for the party, and a charmed member comes to (CAST_c920). It fails on those in stocks or manacles.
    /// </summary>
    private async Task<MagicResult> Charm()
    {
        if (await AimSpell("spell-charm", 6) is not { } index)
            return MagicResult.Told;
        if (State.Cell(State.AimY, State.AimX) is Ultima5Ground.Stocks or Ultima5Ground.Manacles || index == NobodyThere || IsBeyondMagic(index) || !IsHostile(index) ||
            Resists(0, index, State.Acting))
            return MagicResult.Failed;
        var actor = Actor(index);
        actor.Flags ^= Ultima5ActorFlags.Charmed;
        if (actor.IsMember)
        {
            State.Character(actor.Number).Status = Ultima5Character.Good;
            // The program forgets this: a charmed active player never gets a turn, and nobody else is asked. Possession does end it.
            if (actor.Is(Ultima5ActorFlags.Charmed) && State.ActivePlayer == actor.Number)
                State.ActivePlayer = None;
            ShowParty();
        }
        ShowActor(index);
        PrintText("spell-charmed");
        return MagicResult.Told;
    }

    /// <summary>One becomes a hostile rat, friend or foe (CAST_c9dc). A member is off the field then.</summary>
    private async Task<MagicResult> Polymorph()
    {
        const int rat = 0x14;
        if (await AimSpell("spell-change", 6) is not { } index)
            return MagicResult.Told;
        if (index == NobodyThere || IsBeyondMagic(index) || Resists(0, index, State.Acting))
            return MagicResult.Failed;
        var (x, y) = (Actor(index).X, Actor(index).Y);
        RemoveActor(index);
        PlaceFoe(rat, x, y);
        return MagicResult.Succeeded;
    }

    /// <summary>The caster is unseen (CAST_ca7e).</summary>
    private MagicResult Disappear()
    {
        State.Object(Actor(State.Acting).Thing).Shown = UnseenPicture;
        Actor(State.Acting).Set(Ultima5ActorFlags.Unseen);
        SoundSpell(7);
        return MagicResult.Succeeded;
    }

    /// <summary>
    /// A second one of somebody, with everything that it has now, stands in a random cell (CAST_caa8). It is on the same side. A member's double shares its
    /// character.
    /// </summary>
    private async Task<MagicResult> Clone()
    {
        const byte anyone = 0x1C;
        if (await AimSpell("spell-clone", 7) is not { } index)
            return MagicResult.Told;
        if (index == NobodyThere)
            return MagicResult.Failed;
        var thing = 0;
        while (thing < Ultima5Object.Count && State.Object(thing).Tile != 0)
            thing++;
        var other = 0;
        while (other < Ultima5Actor.Count && !Actor(other).IsFree)
            other++;
        // With 32 of either the spell fails. The program says nothing more; it answers with what earlier routines left on its stack.
        if (thing == Ultima5Object.Count || other == Ultima5Actor.Count)
            return rules.PlaysAsProgram ? MagicResult.Told : MagicResult.Failed;
        var actor = Actor(other);
        Actor(index).Record.CopyTo(actor.Record);
        State.Object(actor.Thing).Record.CopyTo(State.Object(thing).Record);
        actor.Thing = (byte)thing;
        while (!FindRoom(anyone, 1))
        {
        }
        actor.X = State.Object(thing).X = (byte)State.StepX;
        actor.Y = State.Object(thing).Y = (byte)State.StepY;
        return MagicResult.Succeeded;
    }
}
