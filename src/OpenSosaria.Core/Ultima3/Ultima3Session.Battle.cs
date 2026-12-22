namespace OpenSosaria.Core;

/// <summary>Combat: the field, the members' turns and the outcome. See docs/re/ultima3/combat.md.</summary>
public sealed partial class Ultima3Session
{
    // Tile numbers, as the field shows them. Map cells hold them times four.
    private const byte ChestTile = 9, FrigateTile = 11, PirateTile = 15, FirstLandFoe = 16, GuardTile = 18,
        LordBritishTile = 19, ThiefTile = 23, OrcTile = 24, SkeletonTile = 25, SpellMark = 60, StrikeMark = Explosion,
        UnknownFigure = 63;
    private const byte BareHands = 0, Dagger = 1, Sling = 3, Bow = 5, BowPlus2 = 9, BowPlus4 = 13;
    private const byte ByteRange = 0xFF, HalfRange = 0x80;
    /// <summary>The first of 32 names for foes that stand on odd rows, two for each land creature.</summary>
    private const int FirstVariantName = 0x79;
    /// <summary>The name of bare hands, which the weapons follow.</summary>
    private const int HandName = 65;

    /// <summary>Where the fight began.</summary>
    private Ultima3Place combatPlace;
    private bool turningTried;

    /// <summary>The combat field, or null outside combat.</summary>
    public Ultima3Battlefield? Battlefield { get; private set; }
    /// <summary>The tile number of the creatures being fought.</summary>
    public byte Foe { get; private set; }
    /// <summary>The member whose turn it is (0 to 3), or -1 while the creatures move.</summary>
    public int ActingMember { get; private set; } = -1;

    private Ultima3Battlefield Field => Battlefield ?? throw new InvalidOperationException("There is no combat.");

    /// <summary>
    /// Fights the creature that was in a slot of the surface, a towne or a castle, by its tile number. The caller has
    /// taken it off the map and left its chest. A turn of the place follows, in which the next fight may start.
    /// </summary>
    private async Task RunCombat(int creatureSlot, byte creatureTile, byte groundTile)
    {
        await Fight(creatureTile);
        DrawView();
        await PlaceTurn();
    }

    /// <summary>The fight itself, which dungeon encounters start directly.</summary>
    private async Task Fight(byte kind)
    {
        Foe = kind;
        turningTried = false;
        AngerGuards();
        Print(text["combat-start"]);
        PrintFoe(plural: true);
        Write("\n");
        Write("\n");
        Battlefield = new(files.Read(FieldFile()));
        combatPlace = Place;
        Party.Place = Ultima3Place.Combat;
        PlaceMembers();
        PlaceCreatures();
        DrawField();
        Sound(Transition, Tone(0xF0, 0x10), Ultima3Occasion.Conflict);
        Sound(Transition, Tone(0xF0, 0x10), Ultima3Occasion.Continued);
        Sound(Transition, Tone(0xF0, 0x04), Ultima3Occasion.Continued);
        Sound(Transition, Tone(0xF0, 0x10), Ultima3Occasion.Continued);
        ForgetKeys();
        while (!await RunMembers())
            await RunCreatures();
        negatedTurns = 0;
        Print(text["combat-victory"]);
        ForgetKeys();
        Sound(Transition, Tone(0x80, 0x10), Ultima3Occasion.Victory);
        Sound(Transition, Tone(0x80, 0x10), Ultima3Occasion.Continued);
        Sound(Transition, Tone(0x80, 0x10), Ultima3Occasion.Continued);
        Sound(Transition, Tone(0x60, 0x40), Ultima3Occasion.Continued);
        Party.Place = combatPlace;
        ActingMember = -1;
        Battlefield = null;
    }

    /// <summary>Any fight turns the guards and Lord British of the place against the party.</summary>
    private void AngerGuards()
    {
        for (var slot = 0; slot < Ultima3Map.CreatureCount; slot++)
            if (map.CreatureTiles[slot] is GuardTile << 2 or LordBritishTile << 2)
                map.CreatureFlags[slot] = Ultima3Map.Hostile;
    }

    private string FieldFile() => $"CNFLCT-{ChooseField()}.ULT";

    private char ChooseField()
    {
        var sailing = Party.Transport == Ultima3Transport.Ship;
        if (Place == Ultima3Place.Dungeon)
            return 'C';
        if (Foe == PirateTile)
        {
            // Once the ship is boarded its crew are thieves.
            Foe = ThiefTile;
            return sailing ? 'S' : 'A';
        }
        if (sailing)
            return Foe < FirstLandFoe ? 'Q' : 'R';
        if (Foe is >= FrigateTile and < FirstLandFoe)
            return 'M';
        // The ground is that of the last view, so a party caught as it steps fights on the ground it came from.
        var ground = (int)tileHere;
        if (ground == ChestTile)
            ground = (map[X, Y] & 3) == 0 ? FloorTile : map[X, Y] & 3;
        return ground switch
        {
            GrassTile => 'G',
            BrushTile => 'B',
            ForestTile => 'F',
            FloorTile or ForceFieldTile or LavaTile => 'C',
            _ => Foe == FloorTile ? 'C' : 'G'
        };
    }

    private void PlaceMembers()
    {
        for (var i = Party.Size - 1; i >= 0; i--)
        {
            var figure = Field.Members[i];
            if (!Party.Members[i].IsActive)
            {
                figure.X = figure.Y = Ultima3Battlefield.OffField;
                continue;
            }
            var profession = rules.FigureProfessions.IndexOf(Party.Members[i].Profession);
            figure.Tile = profession < 0 ? UnknownFigure : rules.FigureTiles[profession];
            figure.Ground = Field[figure.X, figure.Y];
            Field[figure.X, figure.Y] = figure.Tile;
        }
    }

    private void PlaceCreatures()
    {
        var count = Ultima3Battlefield.CreatureCount;
        if (!FightsInExodusCastle)
        {
            if (combatPlace is Ultima3Place.Sosaria or Ultima3Place.Dungeon or Ultima3Place.Ambrosia)
                count = Random.Next(Ultima3Battlefield.CreatureCount) + 1;
            else if (Foe != GuardTile)
                count = 1;
        }
        for (; count > 0; count--)
        {
            Ultima3Combatant creature;
            do
                creature = Field.Creatures[Random.Next(Ultima3Battlefield.CreatureCount)];
            while (creature.HitPoints != 0);
            creature.HitPoints = (byte)(Random.Next(rules.FoeStrength[Foe % Ultima3Rules.FoeKinds]) | 15);
            creature.Ground = Field[creature.X, creature.Y];
            creature.Tile = Foe;
            Field[creature.X, creature.Y] = Foe;
        }
    }

    /// <summary>One turn for each member. Returns true once no creature is left.</summary>
    private async Task<bool> RunMembers()
    {
        Upkeep();
        // The original looks for survivors only after a blow, and goes round for ever when hunger or poison took the last.
        await HaltWhenAllAreOut();
        for (var member = 0; member == 0 || member < Party.Size; member++)
        {
            ActingMember = member;
            Report(new Ultima3MarkMemberEvent(member));
            if (Party.Members[member].IsActive)
                await RunMemberTurn(member);
            CountMoves(1);
            if (FightsInExodusCastle)
                negatedTurns = 0;
            Report(new Ultima3MarkMemberEvent(member));
            if (Field.Cleared)
                return true;
            DrawField();
            ReportStatus();
        }
        ActingMember = -1;
        return false;
    }

    private async Task RunMemberTurn(int member)
    {
        Print(text["combat-turn-start"]);
        Write(((char)('1' + member)).ToString());
        Print(text["combat-turn-end"]);
        while (true)
        {
            Write(Prompt);
            switch (UpperCase(await ReadKey(Ultima3Wait.Command)))
            {
                case Up: MoveMember(member, "north", 0, -1); return;
                case Down: MoveMember(member, "south", 0, 1); return;
                case Right: MoveMember(member, "east", 1, 0); return;
                case Left: MoveMember(member, "west", -1, 0); return;
                case IdleKey: Print(text["combat-pass"]); return;
                case Ultima3Keys.A: await Attack(member); return;
                case Ultima3Keys.C:
                    Print(text["combat-cast"]);
                    await CastSpell(member);
                    return;
                case Ultima3Keys.N:
                    Print(text["combat-negate"]);
                    UsePowder(member);
                    return;
                case Ultima3Keys.R:
                    Print(text["combat-ready"]);
                    await ReadyWeapon(Party.Members[member]);
                    return;
                case Ultima3Keys.Z:
                    Print(text["combat-status"]);
                    Report(new Ultima3MarkMemberEvent(member));
                    await ShowStats(member);
                    Report(new Ultima3MarkMemberEvent(member));
                    return;
                case Ultima3Keys.V or Ultima3Keys.AltS or Ultima3Keys.AltV:
                    VolumeCommand();
                    return;
                case var key when Ultima3Keys.IsLetter(key):
                    Refuse("combat-unusable", Refused);
                    continue;
                default:
                    Refuse("what", Refused);
                    return;
            }
        }
    }

    private void UsePowder(int member)
    {
        if (Spend(ref Party.Members[member].Record[Ultima3Character.PowdersOffset]))
            negatedTurns = StoppedByNegateTime;
    }

    private void MoveMember(int member, string direction, int dx, int dy)
    {
        Print(text[direction]);
        var figure = Field.Members[member];
        var x = (byte)(figure.X + dx);
        var y = (byte)(figure.Y + dy);
        if (!Ultima3Battlefield.Contains(x, y) || !IsOpenGround(Field[x, y]))
        {
            Refuse("invalid-move", Unable);
            return;
        }
        Sound(Step);
        Sound(Step, occasion: Ultima3Occasion.Continued);
        Field[figure.X, figure.Y] = figure.Ground;
        (figure.X, figure.Y, figure.Ground) = (x, y, Field[x, y]);
        Field[x, y] = figure.Tile;
    }

    private static bool IsOpenGround(byte tile) => tile is GrassTile or BrushTile or ForestTile or FloorTile;

    private async Task Attack(int member)
    {
        var record = Party.Members[member];
        PrintItem(HandName + record.Weapons[0]);
        Print(text["combat-attack"]);
        var (dx, dy) = await ReadDirection();
        if (dx == 0 && dy == 0)
            return;
        Sound(Transition, Tone((byte)(member * 8 + 0xE0), 6), Ultima3Occasion.Swing);
        var figure = Field.Members[member];
        var weapon = record.Weapons[0];
        var target = -1;
        if (weapon is not (Sling or Bow or BowPlus2 or BowPlus4))
        {
            target = Field.CreatureAt((byte)(figure.X + dx), (byte)(figure.Y + dy));
            if (target < 0 && weapon != Dagger)
            {
                Miss();
                return;
            }
            if (target < 0)
            {
                // The dagger is thrown, and is gone whether it hits or not.
                record.Weapons[Dagger] = Decrease(record.Weapons[Dagger], 1);
                if (record.Weapons[Dagger] == 0)
                    record.Weapons[0] = BareHands;
            }
        }
        if (target < 0)
            target = Shoot(figure, dx, dy, StrikeMark);
        if (target < 0 || !Hits(record))
        {
            Miss();
            return;
        }
        PrintFoe(plural: false);
        Print(text["combat-hit"]);
        StrikeCreature(target);
        // The roll is odd-limited by strength. Strength's packed byte, not its value, is what is halved and added.
        var damage = Random.Next((byte)(Ultima3Bcd.ToInt(record.Strength) | 1)) + (record.Strength >> 1) +
            (record.Strength & 1) + record.Weapons[0] * 3 + 4;
        WoundCreature(target, record, (byte)damage);
        DrawField();
    }

    private void Miss()
    {
        Print(text["combat-attack-missed"]);
        DrawField();
    }

    private bool Hits(Ultima3Character record)
    {
        if (FightsInExodusCastle && record.Weapons[0] != ExoticWeapon)
            return false;
        // Half the attacks hit outright. The rest need a roll of 0 to 98 below dexterity.
        return Random.Next(ByteRange) >= HalfRange || PackDecimal(Random.Next(0x63)) < record.Dexterity;
    }

    /// <summary>Sends a missile over the field until it meets a creature. Nothing else stops it.</summary>
    private int Shoot(Ultima3Combatant from, int dx, int dy, byte mark)
    {
        var (x, y) = (from.X, from.Y);
        while (true)
        {
            x = (byte)(x + dx);
            y = (byte)(y + dy);
            if (!Ultima3Battlefield.Contains(x, y))
            {
                DrawField();
                return -1;
            }
            ShowMark(x, y, mark);
            var target = Field.CreatureAt(x, y);
            if (target >= 0)
                return target;
        }
    }

    /// <summary>Draws the field with a mark on one cell, which is then put back without drawing.</summary>
    private void ShowMark(byte x, byte y, byte mark)
    {
        var tile = Field[x, y];
        Field[x, y] = mark;
        DrawField();
        Field[x, y] = tile;
    }

    private void StrikeCreature(int target)
    {
        ShowMark(Field.Creatures[target].X, Field.Creatures[target].Y, StrikeMark);
        Sound(Blast);
    }

    /// <summary>Takes a creature's hit points and rewards the attacker for a kill. Lord British cannot be hurt.</summary>
    private void WoundCreature(int target, Ultima3Character attacker, byte damage)
    {
        if (Foe == LordBritishTile)
            return;
        var creature = Field.Creatures[target];
        if (creature.HitPoints > damage)
        {
            creature.HitPoints -= damage;
            return;
        }
        Print(text["combat-killed"]);
        creature.HitPoints = 0;
        Field[creature.X, creature.Y] = creature.Ground;
        var experience = rules.FoeExperience[Foe % Ultima3Rules.FoeKinds];
        Write($"{experience:X2}");
        attacker.Experience = Increase(attacker.Experience, experience);
        Write("\n");
        DrawField();
    }

    /// <summary>Prints the foes' name. On odd rows of the world, land creatures go by one of two other names.</summary>
    private void PrintFoe(bool plural)
    {
        int name;
        if ((Y & 1) != 0 && Foe >= ThiefTile)
            name = FirstVariantName + (Foe - ThiefTile) * 2 + (X & 1);
        else if (Foe == ThiefTile && plural)
        {
            Print(text["combat-thieves"]);
            Write("\n");
            Write("\n");
            return;
        }
        else
            name = Foe + 1;
        PrintItem(name);
        if (!plural)
            return;
        // Grass, Floor, Lord British and Orcus take no plural ending; the name after Mane takes a longer one.
        Print(name switch
        {
            0x02 or 0x09 or 0x14 or 0x87 => "\n\n",
            0x83 => text["combat-plural-es"],
            _ => text["combat-plural"]
        });
    }

    private void PrintItem(int number) => Print(ItemName(number));

    private void DrawField() => Report(new Ultima3ViewEvent([.. Field.Cells]));

    /// <summary>The castle is known by the place in Sosaria where the party entered it.</summary>
    private bool FightsInExodusCastle => combatPlace == Ultima3Place.Castle && Party.SosariaX == rules.PlaceX(ExodusCastle);
}
