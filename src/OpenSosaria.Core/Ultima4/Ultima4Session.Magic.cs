namespace OpenSosaria.Core;

/// <summary>Casting and mixing spells. See docs/re/ultima4/magic.md.</summary>
public sealed partial class Ultima4Session
{
    private const int AuraLength = 10, DungeonLast = DungeonLevels - 1;
    private const char TitleLeft = '\u0010', TitleRight = '\u0011', FrameLine = '\r';

    // Routine 6e4a
    private async Task Cast()
    {
        await Print(text["cast"]);
        var fights = Scene >= Ultima4Scene.Combat;
        if (!fights)
        {
            // Outside a fight whoever casts takes the place of the character at turn.
            Active = await ReadMember(text["cast-member"]);
            if (Active < 0)
                return;
            if (!CanAct(Active))
            {
                await Decline("disabled");
                return;
            }
        }
        ClearParty();
        await DrawMixtures();
        (Row, Column) = (WindowRow, WindowColumn);
        var spell = await ReadChoice(text["cast-spell"], 'A', 'Z') - 'A';
        ClearParty();
        DrawPartyBorder();
        ShowParty();
        if (fights)
            InvertMember(Active, isTurn: true);
        if (spell < 0)
            return;
        await Print(text["spell", spell]);
        await Print(text["cast-end"]);
        var mixtures = Party.Mixtures;
        if (mixtures[spell] == 0)
        {
            await Print(text["none-left"]);
            return;
        }
        // The mixture is gone even when the magic points do not suffice.
        mixtures[spell]--;
        if (Party.Members[Active].MagicPoints < rules.SpellCost(spell))
        {
            await Print(text["cast-no-magic"]);
            await FailSpell();
            return;
        }
        await CastSpell(spell);
        ShowParty();
    }

    private Task CastSpell(int spell) => (char)('A' + spell) switch
    {
        'A' => Awaken(spell),
        'B' => Blink(spell),
        'C' => CurePoison(spell),
        'D' => Dispel(spell),
        'E' => PlaceField(spell),
        'F' => ShootSpell(spell, Ultima4Tiles.Blast),
        'G' => TravelByGate(spell),
        'H' => HealBySpell(spell),
        'I' => ShootSpell(spell, Ultima4Tiles.MagicBolt),
        'J' => SetAura(spell, 'J'),
        'K' => ShootSpell(spell, Ultima4Creatures.Whirlpool),
        'L' => MakeLight(spell),
        'M' => ShootSpell(spell, Ultima4Tiles.Missile),
        'N' => SetAura(spell, 'N'),
        'O' => OpenBySpell(spell),
        'P' => SetAura(spell, 'P'),
        'Q' => SetAura(spell, 'Q'),
        'R' => Resurrect(spell),
        'S' => PutCreaturesToSleep(spell),
        'T' => Tremor(spell),
        'U' => TurnUndead(spell),
        'V' => ViewMap(spell),
        'W' => TurnWindBySpell(spell),
        'X' => ExitDungeon(spell),
        'Y' => ChangeLevel(spell, -1),
        _ => ChangeLevel(spell, 1)
    };

    /// <summary>Pays for a spell and shows it. False when magic is negated (routine 63b4).</summary>
    private async Task<bool> Invoke(int spell)
    {
        const int spellSounds = 0x60;
        var cost = rules.SpellCost(spell);
        Party.Members[Active].MagicPoints -= cost;
        Sound(CastCue, cost);
        Report(new Ultima4InvertViewEvent());
        Sound(SpellCue, spell + spellSounds);
        Report(new Ultima4InvertViewEvent());
        if (Aura != 'N')
            return true;
        await FailSpell();
        return false;
    }

    // Routine 6399
    private async Task FailSpell()
    {
        await Print(text["spell-failed"]);
        Effect = 0;
        Sound(FleeCue, occasion: Ultima4Occasion.SpellFailed);
    }

    /// <summary>Fails a spell that does not work here, for the mixture but no magic points (routines 6409, 6428, 6447).</summary>
    private async Task<bool> WorksHere(bool works, string reason)
    {
        if (works)
            return true;
        await Print(text[reason]);
        await FailSpell();
        return false;
    }

    private Task<bool> WorksOutdoors() => WorksHere(Scene == Ultima4Scene.Outdoors, "spell-outdoors-only");
    private Task<bool> WorksInFight() => WorksHere(Scene >= Ultima4Scene.Combat, "spell-combat-only");
    private Task<bool> WorksInDungeon() => WorksHere(Scene == Ultima4Scene.Dungeon, "spell-dungeon-only");
    /// <summary>On a ship and in a balloon some spells of movement fail.</summary>
    private bool IsOnCraft => IsSailing || Party.Transport == Ultima4Places.Balloon;

    // Routine 6558
    private async Task Awaken(int spell)
    {
        var member = await ReadMember(text["awaken-member"]);
        if (member < 0 || !await Invoke(spell))
            return;
        if (Party.Members[member].Status != Ultima4Character.Asleep)
        {
            await FailSpell();
            return;
        }
        Party.Members[member].Status = Ultima4Character.Good;
        if (Scene >= Ultima4Scene.Combat)
            ShowMemberAs(member, PictureOf(member));
    }

    /// <summary>Goes as far as the loaded cells reach in a direction, to the last that can be walked on (routine 65aa).</summary>
    private async Task Blink(int spell)
    {
        const int sealedLand = 0xC0;
        if (!IsOnCraft)
        {
            if (!await WorksOutdoors())
                return;
            var way = await ReadDirection(text["blink-direction"]);
            if (way == (0, 0) || !await Invoke(spell))
                return;
            // The land around the Abyss cannot be left or crossed this way.
            if ((Party.X & Party.Y) < sealedLand)
            {
                int x = Local.X, y = Local.Y;
                while (x is >= 0 and < MapSize && y is >= 0 and < MapSize)
                    (x, y) = (x + way.X, y + way.Y);
                do
                    (x, y) = (x - way.X, y - way.Y);
                while ((x, y) != (Local.X, Local.Y) && !IsWalkable(Cells[y * MapSize + x]));
                if ((x, y) != (Local.X, Local.Y))
                {
                    (Party.X, Party.Y) = ((byte)(Party.X + x - Local.X), (byte)(Party.Y + y - Local.Y));
                    LoadSurroundings();
                    return;
                }
            }
        }
        await FailSpell();
    }

    // Routine 669b
    private async Task CurePoison(int spell)
    {
        var member = await ReadMember(text["cure-member"]);
        if (member < 0 || !await Invoke(spell))
            return;
        if (Party.Members[member].Status == Ultima4Character.Poisoned)
            Party.Members[member].Status = Ultima4Character.Good;
        else
            await FailSpell();
    }

    /// <summary>Removes a field next to the caster or before the party (routine 66da).</summary>
    private async Task Dispel(int spell)
    {
        if (Scene == Ultima4Scene.Dungeon)
        {
            if (!await Invoke(spell))
                return;
            if ((CellAhead & 0xF0) == DungeonField)
            {
                CellAhead = 0;
                return;
            }
        }
        // Not from the air.
        else if (Scene > Ultima4Scene.Dungeon || Party.Lit == 0)
        {
            var way = await ReadDirection(text["dispel-direction"]);
            if (way == (0, 0) || !await Invoke(spell))
                return;
            if (Scene > Ultima4Scene.Dungeon)
            {
                var (x, y) = (Battlefield.MemberX[Active], Battlefield.MemberY[Active]);
                if (IsOnField((byte)(x + way.X), (byte)(y + way.Y)) &&
                    IsField(View[CellIndex(x + way.X, y + way.Y)]))
                {
                    View[CellIndex(x + way.X, y + way.Y)] = View[CellIndex(x, y)];
                    return;
                }
            }
            else
            {
                var (x, y) = Scene == Ultima4Scene.Outdoors ? Local : (Party.X, Party.Y);
                var (toX, toY) = (x + way.X, y + way.Y);
                if (toX is >= 0 and < MapSize && toY is >= 0 and < MapSize && IsField(Cells[toY * MapSize + toX]))
                {
                    Cells[toY * MapSize + toX] = Under;
                    return;
                }
            }
        }
        await FailSpell();

        static bool IsField(byte tile) => tile is >= Ultima4Tiles.PoisonField and <= Ultima4Tiles.SleepField;
    }

    /// <summary>The cell before the party in a dungeon.</summary>
    private ref byte CellAhead
    {
        get
        {
            var (x, y) = rules.DungeonStep(Party.Facing);
            return ref DungeonCell(Party.X + x, Party.Y + y);
        }
    }

    // Routine 6882
    private async Task PlaceField(int spell)
    {
        await Print(text["energy-type"]);
        var letter = UpperCase(await ReadKey(Ultima4Input.Choice, "FLPS"));
        byte field = letter switch
        {
            'F' => Ultima4Tiles.FireField,
            'L' => Ultima4Tiles.EnergyField,
            'P' => Ultima4Tiles.PoisonField,
            'S' => Ultima4Tiles.SleepField,
            _ => 0
        };
        if (field != 0)
        {
            Put(letter);
            NewLine();
            if (Scene == Ultima4Scene.Dungeon)
            {
                if (!await Invoke(spell))
                    return;
                // The program says that it failed and puts the field over whatever is there all the same, ladders and altars too.
                if (CellAhead != 0)
                {
                    await FailSpell();
                    if (!PlaysAsProgram)
                        return;
                }
                CellAhead = (byte)(field & 3 | DungeonField);
                return;
            }
            if (Scene > Ultima4Scene.Dungeon)
            {
                var way = await ReadDirection(text["energy-direction"]);
                if (way == (0, 0) || !await Invoke(spell))
                    return;
                var (x, y) = ((byte)(Battlefield.MemberX[Active] + way.X), (byte)(Battlefield.MemberY[Active] + way.Y));
                if (IsOnField(x, y) && IsWalkable(View[CellIndex(x, y)]))
                {
                    View[CellIndex(x, y)] = field;
                    return;
                }
            }
        }
        await FailSpell();
    }

    /// <summary>Fireball, iceball, kill and magic missile fly until they meet a creature (routine 6466).</summary>
    private async Task ShootSpell(int spell, byte tile)
    {
        const byte deadly = 0xE8;
        if (!await WorksInFight())
            return;
        var way = await ReadDirection(text["spell-shot-direction"]);
        if (way == (0, 0) || !await Invoke(spell))
            return;
        Effect = tile;
        EffectAt = (Battlefield.MemberX[Active], Battlefield.MemberY[Active]);
        var creature = -1;
        while (creature < 0 && MoveEffect(way))
        {
            RedrawBattle();
            creature = CreatureAt(EffectAt.X, EffectAt.Y);
        }
        if (creature < 0)
        {
            await FailSpell();
            return;
        }
        Sound(HarmCue);
        var harm = tile switch
        {
            Ultima4Tiles.Missile => Random.Next() % 0x40 | 0x10,
            Ultima4Tiles.MagicBolt => Random.Next() % 0xE0 | 0x20,
            Ultima4Tiles.Blast => Random.Next() % 0x80 | 0x18,
            _ => deadly
        };
        Effect = 0;
        await HarmCreature((byte)harm, Active, creature);
    }

    /// <summary>Goes to the moongate of a phase (routine 69e5).</summary>
    private async Task TravelByGate(int spell)
    {
        if (IsOnCraft)
        {
            await FailSpell();
            return;
        }
        if (!await WorksOutdoors())
            return;
        var phase = await ReadChoice(text["gate-phase"], '0', '8') - '1';
        if (phase < 0 || !await Invoke(spell))
            return;
        (Party.X, Party.Y) = rules.MoonGate(phase);
        LoadSurroundings();
    }

    // Routine 6a40
    private async Task HealBySpell(int spell)
    {
        var member = await ReadMember(text["heal-member"]);
        if (member < 0 || !await Invoke(spell))
            return;
        if (Party.Members[member].IsAlive)
            Heal(member, Random.Next() % 25 + 75);
        else
            await FailSpell();
    }

    /// <summary>Jinx, negate, protection and quickness last ten turns (routines 6a90, 6ae9, 6b36, 6b4f).</summary>
    private async Task SetAura(int spell, char aura)
    {
        if (await Invoke(spell))
            (Aura, AuraTurns) = ((byte)aura, AuraLength);
    }

    // Routine 6ab7
    private async Task MakeLight(int spell)
    {
        const int turns = 100;
        if (!await WorksInDungeon() || !await Invoke(spell))
            return;
        Party.Lit += turns;
        LookAround();
    }

    // Routine 6b02
    private async Task OpenBySpell(int spell)
    {
        if (!await Invoke(spell))
            return;
        if (Scene == Ultima4Scene.Outdoors && Party.Transport == Ultima4Places.Balloon)
            await FailSpell();
        else if (Scene < Ultima4Scene.Combat)
            await OpenChestHere(NoMember);
        else
            // In the program the spell does not disarm the trap here.
            await TakeChestInFight(PlaysAsProgram ? Active : NoMember);
    }

    // Routine 6b68
    private async Task Resurrect(int spell)
    {
        if (Scene < Ultima4Scene.Combat)
        {
            var member = await ReadMember(text["resurrect-member"]);
            if (member < 0 || !await Invoke(spell))
                return;
            if (Party.Members[member].Status == Ultima4Character.Dead)
            {
                Party.Members[member].Status = Ultima4Character.Good;
                return;
            }
        }
        await FailSpell();
    }

    // Routine 6bae
    private async Task PutCreaturesToSleep(int spell)
    {
        if (!await WorksInFight() || !await Invoke(spell))
            return;
        for (var i = Ultima4Battlefield.Creatures - 1; i >= 0; i--)
            if (Battlefield.Tile[i] is not (0 or Ultima4Creatures.Balron) && !Ultima4Creatures.IsUndead(Battlefield.Tile[i]) &&
                Random.Next() > Battlefield.HitPoints[i])
                Battlefield.Asleep[i] = true;
    }

    /// <summary>Kills half of the weaker creatures and frightens a quarter (routine 6bf8).</summary>
    private async Task Tremor(int spell)
    {
        const byte tooStrong = 0xC0, all = 0xFF;
        if (!await WorksInFight() || !await Invoke(spell))
            return;
        Shake();
        Effect = Ultima4Tiles.Blast;
        for (var i = Ultima4Battlefield.Creatures - 1; i >= 0; i--)
        {
            if (Battlefield.Tile[i] == 0 || Battlefield.HitPoints[i] >= tooStrong)
                continue;
            if ((Random.Next() & 1) == 0)
            {
                EffectAt = (Battlefield.X[i], Battlefield.Y[i]);
                RedrawBattle();
                Sound(HarmCue);
                await HarmCreature(all, Active, i);
            }
            else if ((Random.Next() & 1) != 0)
                Battlefield.HitPoints[i] = FleesBelow - 1;
        }
        Effect = 0;
    }

    // Routine 6c71
    private async Task TurnUndead(int spell)
    {
        if (!await WorksInFight() || !await Invoke(spell))
            return;
        for (var i = Ultima4Battlefield.Creatures - 1; i >= 0; i--)
            if (Ultima4Creatures.IsUndead(Battlefield.Tile[i]) && (Random.Next() & 1) != 0)
                Battlefield.HitPoints[i] = Math.Min(Battlefield.HitPoints[i], (byte)(FleesBelow - 1));
    }

    // Routine 6cb2
    private async Task ViewMap(int spell)
    {
        if (await Invoke(spell))
            await PeerFromAbove();
    }

    // Routine 6cc3
    private async Task TurnWindBySpell(int spell)
    {
        if (!await WorksOutdoors())
            return;
        var way = await ReadDirection(text["wind-direction"]);
        if (way != (0, 0) && await Invoke(spell))
            Wind = way switch { (-1, _) => 0, (1, _) => 2, (_, 1) => 3, _ => 1 };
    }

    // Routine 6d22
    private async Task ExitDungeon(int spell)
    {
        if (await WorksInDungeon() && await Invoke(spell))
            Party.Level = ushort.MaxValue;
    }

    /// <summary>
    /// Goes to a random empty cell a level up or down, but not in the Abyss. From the first level up leads out
    /// (routines 6d3d, 6dc1).
    /// </summary>
    private async Task ChangeLevel(int spell, int down)
    {
        const int mostTries = 32;
        if (!await WorksInDungeon() || !await Invoke(spell))
            return;
        if (Party.Location != Ultima4Places.LastDungeon && (down < 0 || Party.Level != DungeonLast))
        {
            Party.Level = (ushort)(Party.Level + down);
            if (HasLeftDungeon)
                return;
            for (var tries = mostTries; tries > 0; tries--)
            {
                var (x, y) = ((byte)(Random.Next() & 7), (byte)(Random.Next() & 7));
                if (DungeonCell(x, y) != 0)
                    continue;
                (Party.X, Party.Y) = (x, y);
                return;
            }
            Party.Level = (ushort)(Party.Level - down);
        }
        await FailSpell();
    }

    // The party window

    // Mixing

    /// <summary>Mixes until no spell is chosen or a mixture is given up with Escape (routine 8c08).</summary>
    private async Task Mix()
    {
        const int mostMixtures = 99;
        while (true)
        {
            ClearParty();
            DrawPartyBorder();
            await DrawMixtures();
            (Row, Column) = (WindowRow, WindowColumn);
            await Print(text["mix"]);
            var spell = await ReadChoice(text["mix-spell"], 'A', 'Z') - 'A';
            if (spell < 0)
                break;
            await Print(text["spell", spell]);
            NewLine();
            ClearParty();
            DrawPartyBorder();
            if (await MixReagents(spell))
                break;
        }
        ClearParty();
        DrawPartyBorder();
        ShowParty();

        // True when it was given up, which returns the reagents. In the program a reagent that is not there ends it without that.
        async Task<bool> MixReagents(int spell)
        {
            const int none = -1, first = 0x80;
            var (reagents, mixtures) = (Party.Reagents, Party.Mixtures);
            var before = Enumerable.Range(0, reagents.Count).Select(i => (byte)reagents[i]).ToArray();
            var mixed = 0;
            while (true)
            {
                await DrawReagents();
                (Row, Column) = (WindowRow, WindowColumn);
                var choice = await ReadChoice(text["mix-reagent"], 'A', 'H');
                if (choice < none)
                {
                    for (var i = 0; i < before.Length; i++)
                        reagents[i] = before[i];
                    return true;
                }
                if (choice == none)
                    break;
                choice -= 'A';
                if (reagents[choice] == 0)
                {
                    await Print(text["none-left"]);
                    if (PlaysAsProgram)
                        return false;
                    continue;
                }
                mixed |= first >> choice;
                reagents[choice]--;
            }
            if (mixed == 0)
            {
                await Print(text["mix-nothing"]);
                return false;
            }
            await Print(text["mix-reagents"]);
            if (mixed == rules.SpellRecipe(spell))
            {
                await Print(text["mix-success"]);
                mixtures[spell] = (ushort)Math.Min(mixtures[spell] + 1, mostMixtures);
            }
            else
                await Print(text["mix-fizzles"]);
            return false;
        }
    }
}
