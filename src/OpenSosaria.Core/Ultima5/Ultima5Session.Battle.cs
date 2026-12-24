namespace OpenSosaria.Core;

/// <summary>How a fight begins and ends: the battlefield, the party and its foes on it. See docs/re/ultima5/battle.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Bits of <see cref="FightKind"/>: a fight in a dungeon, a night's camp, and a room of a dungeon.</summary>
    internal const byte DungeonFight = 2, CampFight = 4, RoomFight = 0x80;
    /// <summary>What <see cref="Outcome"/> tells: who was hit died, went away, sleeps, is poisoned or was not hurt, or who stepped left the field.</summary>
    private const byte OutcomeKilled = 1, OutcomeVanished = 2, OutcomeSlept = 4, OutcomePoisoned = 8, OutcomeLeft = 0x10, OutcomeGrazed = 0x20;
    /// <summary>Tiles that fights name.</summary>
    private const byte ChestTile = 1, DeadMemberTile = 0x1E, DeadFoeTile = 0x1F, NothingTile = 0x16, PirateTile = 0x2C, PoolTile = 0x87;
    /// <summary>The ways out of a fight besides the four directions.</summary>
    private const byte ExitUp = 5, ExitDown = 6, ExitMirror = (byte)'M';
    private const int FieldMiddle = 5, FirstFoe = 6;

    /// <summary>The side, stair or mirror that a member left by (58a0), and whether no foe is left (58a3).</summary>
    internal ref byte ExitUsed => ref State.At(0x58A0);
    internal ref byte IsWon => ref State.At(0x58A3);

    /// <summary>A fight of any kind, or a camp that may become one. Everything about the place is put back afterwards (routine 5f86).</summary>
    /// <param name="hours">How long to camp.</param>
    /// <param name="foe">The object that is fought, or the member on guard in a camp.</param>
    /// <param name="kind">0 for a fight with an object, else bits as <see cref="DungeonFight"/>.</param>
    internal async Task RunFight(int hours, int foe, int kind)
    {
        FightKind = (byte)kind;
        var (x, y, floor, active) = (State.X, State.Y, State.Floor, State.ActivePlayer);
        State.LocationBefore = State.Location;
        State.Location = None;
        State.Objects.CopyTo(State.Aside);
        var isFought = true;
        if (kind == 0)
        {
            const byte manyMark = 0x80;
            var thing = State.Object(foe);
            PlaceFoes((thing.Tile & 0xFC) == PirateTile ? Ultima5Foe.Pirate : thing.Tile - Ultima5Foe.FirstTile >> 2, thing.Quality >= manyMark, false);
        }
        else if ((kind & CampFight) != 0)
            isFought = await Camp(hours, foe, kind);
        else if ((kind & DungeonFight) != 0)
            BuildField(2, 0);
        else
            isFought = false;
        if (isFought)
        {
            (State.ActivePlayer, State.Acting, IsWon) = (None, None, 0);
            await Fight();
        }
        if (State.HasDoubleLadder != 0)
        {
            State.HasDoubleLadder = 0;
            Draw(Ultima5Drawing.Effect, 1);
        }
        (State.X, State.Y, State.Floor, State.Location) = (x, y, floor, State.LocationBefore);
        SightChanged = 1;
        ShowParty();
        State.ActivePlayer = active != None && State.Character(active).Status is Ultima5Character.Dead or Ultima5Character.Asleep ? None : active;
        State.Aside.CopyTo(State.Objects);
    }

    /// <summary>A fight with an object of the map, on the battlefield that fits its cell (routine 6150).</summary>
    internal async Task BeginFight(int foe)
    {
        const byte shadowlord = 0xFC;
        var thing = State.Object(foe);
        var kind = (byte)(thing.Tile & 0xFC);
        Put((byte)'\n');
        Put(CentreOn);
        Print(text[kind < Ultima5Foe.FirstTile ? "foes-pirates" : $"foes-{kind - Ultima5Foe.FirstTile >> 2}"]);
        Put(CentreOff);
        PrintText("fight-line");
        var cell = State.Cell(thing.Y, thing.X);
        int field;
        if (kind == shadowlord)
        {
            const int shadowField = 10;
            field = shadowField;
            // The sceptre goes back to where it was.
            ref var sceptre = ref State.Sceptre;
            if (sceptre != 0)
            {
                PrintText("sceptre-reclaimed");
                Sweep(1, 1, 65000, 1, 0xFD2);
                sceptre = 0;
            }
        }
        else
            field = FieldFor(kind, cell);
        LoadField(field);
        await RunFight(0, foe, 0);
        await EndFight(foe);
        FindLight();
        PassTime(0);
    }

    /// <summary>The battlefield for a foe's tile and the cell it stands in.</summary>
    private int FieldFor(byte kind, byte cell)
    {
        const int shipWithPirates = 14, shipAtSea = 11, shipAtShore = 13, shoreWithPirates = 12, shore = 15;
        const int swamp = 1, grass = 2, brush = 3, desert = 4, wood = 5, hills = 6, bridge = 7, floor = 8;
        var isWater = cell < 4 || (cell & 0xFE) != 0x6A && (cell & 0xF0) == 0x60 || (kind & 0xF0) == 0x80;
        if (IsShip(State.Vehicle))
            return kind == PirateTile ? shipWithPirates : isWater ? shipAtSea : shipAtShore;
        if (kind == PirateTile)
            return shoreWithPirates;
        if (isWater)
            return shore;
        return cell switch
        {
            4 => swamp,
            5 => grass,
            6 or 8 => brush,
            7 or 0x1E or 0x1F => desert,
            9 or 10 => wood,
            >= 11 and <= 15 => hills,
            0x1D or 0x48 or 0x49 or 0x6A or 0x6B => bridge,
            0x44 => floor,
            _ => State.IsOutdoors ? grass : floor
        };
    }

    /// <summary>
    /// What a fight outdoors leaves behind (routine dfbe). A foe that was beaten is gone. The program takes it away also when the
    /// party fled. A ship whose pirates were beaten stays.
    /// </summary>
    internal async Task EndFight(int foe)
    {
        const byte toOwnShip = 8, soundHull = 99, boats = 2;
        if (ExitUsed == ExitMirror)
            await EndGame();
        State.Aside.CopyTo(State.Objects);
        if ((FightKind & (RoomFight | DungeonFight)) != 0)
            return;
        if (foe < Ultima5Object.Count)
        {
            var thing = State.Object(foe);
            if (IsWon != 0 && (thing.Tile & 0xFC) == PirateTile)
            {
                thing.Tile -= toOwnShip;
                thing.Shown -= toOwnShip;
                (thing.Quality, thing.Extra) = (soundHull, boats);
            }
            else if (IsWon != 0 || rules.PlaysAsProgram)
                thing.Record[..5].Clear();
        }
        Put((byte)'\n');
        State.Location = State.LocationBefore;
    }

    /// <summary>Takes away an object that was only made for a fight, if the party fled from it.</summary>
    private void ForgetFoe(int foe)
    {
        if (!rules.PlaysAsProgram)
            State.Object(foe).Record[..5].Clear();
    }

    /// <summary>A member comes on the field (routine 6506).</summary>
    /// <returns>Its record's number.</returns>
    internal int PlaceMember(int member, int x, int y)
    {
        for (var index = 0; index < Ultima5Actor.Count; index++)
        {
            var actor = Actor(index);
            if (!actor.IsFree)
                continue;
            var character = State.Character(member);
            if (character.Status != Ultima5Character.Dead)
            {
                actor.Dexterity = character.Dexterity;
                actor.StartWait();
                actor.Flags = Ultima5ActorFlags.Member | (character.CanAct ? 0 : Ultima5ActorFlags.Asleep);
            }
            return PlaceActor(index, member, x, y, 0, (byte)member);
        }
        return -1;
    }

    /// <summary>
    /// A foe comes on the field, by its number in <see cref="Ultima5Rules.Foe"/> (routine 6506). Summoning uses this too: set
    /// <see cref="Ultima5ActorFlags.Charmed"/> for one that shall fight for the party.
    /// </summary>
    /// <returns>Its record's number, or -1 if there is no room.</returns>
    internal int PlaceFoe(int number, int x, int y)
    {
        const int spread = 7, less = 4, most = 30;
        for (var index = FirstFoe; index < Ultima5Actor.Count; index++)
        {
            var actor = Actor(index);
            if (!actor.IsFree)
                continue;
            var foe = rules.Foe(number);
            actor.HitPoints = foe.HitPoints;
            actor.Dexterity = (byte)(Random.Next(spread) - less + foe.Dexterity);
            if (actor.Dexterity > most)
                actor.Dexterity = foe.Dexterity;
            actor.StartWait();
            actor.Flags = number is Ultima5Foe.NoBody or Ultima5Foe.NoBodyEither ? Ultima5ActorFlags.Gone : Ultima5ActorFlags.Foe;
            return PlaceActor(index, number, x, y, Ultima5Foe.TileOf(number), foe.HitPoints);
        }
        return -1;
    }

    /// <summary>A thing comes on the field: a chest, a field of energy, furniture (routine 6506).</summary>
    /// <returns>Its object's number, or -1.</returns>
    internal int PlaceThing(byte tile, int x, int y)
    {
        var index = PlaceObject(tile, x, y, tile);
        if (index >= 0)
            ForgetTarget(index);
        return index;
    }

    private int PlaceActor(int index, int number, int x, int y, byte tile, byte quality)
    {
        var actor = Actor(index);
        (actor.Number, actor.X, actor.Y) = ((byte)number, (byte)x, (byte)y);
        var thing = PlaceObject(tile, x, y, quality);
        if (thing < 0)
            return -1;
        actor.Thing = (byte)thing;
        ForgetTarget(index);
        return index;
    }

    private int PlaceObject(byte tile, int x, int y, byte quality)
    {
        for (var index = 0; index < Ultima5Object.Count; index++)
        {
            var thing = State.Object(index);
            if (thing.Tile != 0)
                continue;
            if (tile != 0)
                thing.Tile = thing.Shown = tile;
            (thing.X, thing.Y, thing.Floor, thing.Quality, thing.Extra) = ((byte)x, (byte)y, State.Floor, quality, None);
            return index;
        }
        return -1;
    }

    /// <summary>Nobody aims any more at the one who had this number before.</summary>
    private void ForgetTarget(int number)
    {
        for (var index = 0; index < Ultima5Actor.Count; index++)
            if (State.Object(Actor(index).Thing).Extra == number)
                State.Object(Actor(index).Thing).Extra = None;
    }

    /// <summary>Clears the field and brings those of the party who live on it (routine 6936). A ring may be used up now.</summary>
    internal void PlaceParty()
    {
        const int ring = 4, chance = 15, lost = 11;
        const byte regeneration = 0x2C;
        Array.Clear(State.Actors);
        for (var index = 0; index < Ultima5Object.Count; index++)
            State.Object(index).Record[..7].Clear();
        for (var member = 0; member < State.PartyCount; member++)
        {
            var character = State.Character(member);
            if (character.Status == Ultima5Character.Dead)
                continue;
            var worn = character.Worn[ring];
            if (worn is InvisibilityRing or regeneration && Random.Next(chance) == lost)
            {
                PrintText("ring-vanished");
                SoundLeaving();
                TakeOff(worn, member);
            }
            var index = PlaceMember(member, State.PartyEntryX[member], State.PartyEntryY[member]);
            var thing = State.Object(Actor(index).Thing);
            thing.Extra = None;
            thing.Tile = character.Profession switch
            {
                (byte)'A' => 0x4C,
                (byte)'B' or (byte)'S' or (byte)'T' => 0x44,
                (byte)'D' or (byte)'M' => 0x40,
                (byte)'F' or (byte)'P' or (byte)'R' => 0x48,
                _ => thing.Tile
            };
            thing.Shown = thing.Tile;
            if (character.Status == Ultima5Character.Asleep)
                PutToSleep(index);
            else
                UseRing(index);
        }
        ref var middle = ref State.Cell(FieldMiddle, FieldMiddle);
        if (middle != GateTile)
            return;
        var chest = PlaceThing(ChestTile, FieldMiddle, FieldMiddle);
        State.Object((byte)chest).Quality = (byte)(State.Floor * 3 + 7);
        middle = State.ArenaGround;
    }

    /// <summary>
    /// Foes come on the field, and unless the party camps here, the party before them (routine 6bc2). In a place a single one
    /// comes, but guards and those that are many come as a group. Up to a quarter of a group can be of another kind.
    /// </summary>
    /// <param name="isMany">Whether the object stands for a group, also in a place.</param>
    /// <param name="isNight">Whether the party is on the field already. The foes then come from all sides.</param>
    internal void PlaceFoes(int number, bool isMany, bool isNight)
    {
        const int companionChance = 8;
        ExitUsed = 0;
        if (!isNight)
            PlaceParty();
        var entries = new int[Ultima5State.FoeEntries];
        for (var i = 0; i < entries.Length; i++)
            entries[i] = i;
        if (isNight)
            // The program leaves out the last one.
            for (var i = 0; i < (rules.PlaysAsProgram ? entries.Length - 1 : entries.Length); i++)
            {
                var other = Random.Next(entries.Length - 1);
                (entries[i], entries[other]) = (entries[other], entries[i]);
            }
        PrintText("conflict");
        var foe = rules.Foe(number);
        var isInPlace = State.LocationBefore is not 0 and < FirstDungeon;
        int count = isInPlace && number != Ultima5Foe.Guard && !isMany ? 1 : foe.Group;
        if (count is not (1 or 8 or 16))
        {
            count = Random.Next(count, 1);
            if (AreFoesFewer != 0)
                count = Random.Next(count, 1);
            Redraw();
        }
        Place(0, number);
        for (var i = 1; i < count; i++)
            Place(i, i <= count / 4 && Random.Next(companionChance) == 0 ? foe.Companion : number);

        void Place(int entry, int kind) => PlaceFoe(kind, State.FoeEntryX[entries[entry]], State.FoeEntryY[entries[entry]]);
    }

    /// <summary>Whether groups are smaller until the month ends (5959).</summary>
    internal ref byte AreFoesFewer => ref State.At(0x5959);

    /// <summary>
    /// What a member's things protect (routine 6da8): the defence of all that is worn and 3 for the spell of protection, but nothing in Doom without mystic
    /// armour. The program compares the things' numbers so that it passes over all of them, and does not use the result. Here it counts.
    /// </summary>
    internal int ProtectionOf(int member)
    {
        const byte doom = 0x28, mysticArmour = 0x0F;
        const int armour = 1, spell = 3;
        var worn = State.Character(member).Worn;
        if (State.LocationBefore == doom && worn[armour] != mysticArmour)
            return 0;
        var protection = State.Aura == ProtectionAura ? spell : 0;
        if (!rules.PlaysAsProgram)
            foreach (var thing in worn)
                if (thing != Ultima5Character.Empty)
                    protection += rules.Defence(thing);
        return protection;
    }

    /// <summary>One leaves the field for good, dead or alive (routine b4c6). It keeps its number.</summary>
    internal void RemoveActor(int index)
    {
        var actor = Actor(index);
        RemoveThing(actor.Thing);
        var number = actor.Number;
        actor.Record.Clear();
        actor.Number = number;
    }

    /// <summary>An object leaves the field (routine b4c6 with a number above 0).</summary>
    internal void RemoveThing(int index) => State.Object(index).Record[..6].Clear();

    /// <summary>The falling tone when one leaves, is lost or gets off lightly.</summary>
    private void SoundLeaving() => Slide(1200, 2000, 1, 40);
}
