namespace OpenSosaria.Core;

/// <summary>Search (overlay SJOG). See docs/re/ultima5/searching.md.</summary>
public sealed partial class Ultima5Session
{
    // Kinds of things, which are the tiles of their objects.
    private const byte ChestThing = 1, GoldThing = 2, PotionThing = 3, ScrollThing = 4, WeaponThing = 5, ShieldThing = 6, KeysThing = 7, GemThing = 8,
        HelmThing = 9, RingThing = 10, ArmourThing = 11, AmuletThing = 12, TorchesThing = 13, BoxThing = 14, FoodThing = 15,
        MoonstoneThing = 0x19, CarpetThing = 0x1B, BodyThing = 0x1E, CorpseThing = 0x1F,
        ShardThing = 0xB4, CrownThing = 0xB5, SceptreThing = 0xB6, AmuletOfBritishThing = 0xB7;
    // Tiles of the ground that these commands know.
    private const byte FloorTile = 0x44, SecretDoorTile = 0x4E, DoorTile = 0xB8, LockedDoorTile = 0xB9, WindowedDoorTile = 0xBA, LockedWindowedDoorTile = 0xBB,
        MagicDoorTile = 0x97, MagicWindowedDoorTile = 0x98;
    /// <summary>A chest's quality above this is a trap, and its lock is as hard as the rest of the number.</summary>
    private const byte Trapped = 0x80;

    /// <summary>The cells of the eight floors of a dungeon (595a). The upper half is the kind; 8 is a ladder in the ceiling.</summary>
    private ref byte DungeonCell(int floor, int y, int x) => ref State.At(0x595A + floor * 64 + (y & 7) * 8 + (x & 7));
    /// <summary>The direction that the party looks in a dungeon, 0 to 3 from the north to the west (6603), and the dungeon's looks (6604).</summary>
    private ref byte Facing => ref State.At(0x6603);
    private ref byte DungeonLooks => ref State.At(0x6604);

    private void MarkSight() => SightChanged |= 2;

    /// <summary>The last unused record of an object, or 0 (routine bf80).</summary>
    private int FindLastUnused()
    {
        for (var index = Ultima5Object.Count - 1; index >= 0; index--)
            if (State.Object(index).Tile == 0)
                return index;
        return 0;
    }

    /// <summary>The cell next to one in a direction, left in the two answer words (routine bfaa).</summary>
    private void StepFrom(int y, int x, int direction)
    {
        (State.StepX, State.StepY) = direction switch
        {
            0 => ((short)x, (short)(y - 1)),
            1 => ((short)(x + 1), (short)y),
            2 => ((short)x, (short)(y + 1)),
            3 => ((short)(x - 1), (short)y),
            _ => ((short)x, (short)y)
        };
    }

    /// <summary>
    /// A direction in a dungeon, seen from the way the party looks (routine bfec). The cell is left in the two answer words.
    /// </summary>
    /// <returns>0 if the player passes.</returns>
    internal async Task<int> ChooseDungeonDirection(int facing)
    {
        PrintText("dungeon-direction");
        int key;
        do
            key = await ReadCommandKey(Ultima5Input.Direction);
        while (key is not (' ' or North or South or West or East));
        switch (key)
        {
            case ' ':
                PrintText("dungeon-pass");
                return 0;
            case South:
                PrintText("dungeon-here");
                (State.StepX, State.StepY) = (State.X, State.Y);
                return 1;
            case West:
                PrintText("dungeon-left");
                facing = (facing + 3) % 4;
                break;
            case East:
                PrintText("dungeon-right");
                facing = (facing + 1) % 4;
                break;
            default:
                PrintText("dungeon-ahead");
                break;
        }
        StepFrom(State.Y, State.X, facing);
        return 1;
    }

    /// <summary>Names a thing that was found (routine c0aa).</summary>
    private void ShowFound(int kind) => PrintText(kind switch
    {
        ChestThing => "find-chest",
        GoldThing => "find-gold",
        PotionThing => "find-potion",
        ScrollThing => "find-scroll",
        WeaponThing => "find-weapon",
        ShieldThing => "find-shield",
        KeysThing => "find-keys",
        GemThing => "find-gem",
        HelmThing => "find-helm",
        RingThing => "find-ring",
        ArmourThing => "find-armour",
        AmuletThing => "find-amulet",
        TorchesThing => "find-torches",
        FoodThing => "find-food",
        MoonstoneThing => "find-rock",
        BodyThing => "find-body",
        CorpseThing => "find-corpse",
        _ => "find-nothing"
    });

    /// <summary>A corpse holds food or gold once in eight times. Else it falls to pieces, and may bring the plague (routine c172).</summary>
    private void SearchCorpse(int member, int index)
    {
        var body = State.Object(index);
        if (Random.Next(7) == 0)
        {
            var kind = Random.Next(3) == 0 ? FoodThing : GoldThing;
            PrintText(kind == FoodThing ? "body-food" : "body-gold");
            (body.Shown, body.Tile) = (kind, kind);
            body.Quality = (byte)Random.Next(3, 1);
            MarkSight();
            Redraw();
            return;
        }
        SetObject(index, 0, 0, 0, 0, 0, 0);
        const int plague = 0x13;
        if (Random.Next(0x1F) == plague)
        {
            PrintText("body-plague");
            Noise(500, 3000, 40);
            State.Character(member).Status = Ultima5Character.Poisoned;
            PartyChanged = true;
        }
        else
            PrintText($"body-{Random.Next(Random.Next(3))}");
    }

    /// <summary>
    /// What a member makes of a chest's lock (routine c26a). A clever one is right more often; whoever is wrong sees a
    /// trap where none is, or none where one is.
    /// </summary>
    private void JudgeChest(int member, int index)
    {
        var quality = State.Object(index).Quality;
        int intelligence = State.Character(member).Intelligence, difficulty = quality & 0x7F;
        var isTrapped = quality >= Trapped;
        var limit = (ushort)(isTrapped ? difficulty - intelligence + 30 : 30 - intelligence) >> 1;
        var isRight = Random.Next(30, 1) >= limit;
        const int simple = 10, complex = 20;
        PrintText(isRight != isTrapped ? "trap-none" :
            isRight && difficulty < simple ? "trap-simple" : isRight && difficulty > complex ? "trap-complex" : "trap-some");
    }

    /// <summary>A buried moonstone comes to light, unless it lies there already (routine c328).</summary>
    internal bool DigUpMoonstone(int floor, int y, int x)
    {
        for (var stone = Moonstones - 1; stone >= 0; stone--)
        {
            if (StoneX(stone) != x || StoneY(stone) != y || StoneFloor(stone) != floor || StoneLocation(stone) != State.Location)
                continue;
            // The program looks at the first object of the cell only.
            if (rules.PlaysAsProgram ? FindObject(x, y, floor) == MoonstoneThing && State.Object(State.StepX).Quality == stone : IsUncovered(stone))
                continue;
            SetObject(FindFreeObject(), MoonstoneThing, MoonstoneThing, (byte)x, (byte)y, (byte)floor, (byte)stone);
            PrintText("search-rock");
            MarkSight();
            return true;
        }
        return false;

        bool IsUncovered(int stone)
        {
            for (var index = 0; index < Ultima5Object.Count; index++)
                if (State.Object(index) is { Tile: MoonstoneThing } thing && thing.Quality == stone && thing.X == (byte)x && thing.Y == (byte)y && thing.Floor == (byte)floor)
                    return true;
            return false;
        }
    }

    /// <summary>Mandrake and nightshade grow in three places, in the hour of midnight, once a day (routine c3da).</summary>
    private bool PickHerbs(int y, int x)
    {
        for (var place = 0; place < rules.HerbX.Length; place++)
        {
            if (rules.HerbX[place] != x || rules.HerbY[place] != y || State.Hour != 0 || State.HerbDay(place) == State.Day)
                continue;
            State.HerbDay(place) = State.Day;
            ref var owned = ref State.Reagents(rules.HerbKinds[place]);
            var sprigs = Random.Next(15, 2);
            owned = (byte)(owned + sprigs);
            if (owned > Ultima5State.MostOfAThing)
                owned = Ultima5State.MostOfAThing;
            PrintNumber(sprigs, sprigs < 10 ? 1 : 2);
            PrintText("search-sprigs");
            Print(text["herb", place]);
            PrintText("search-end");
            return true;
        }
        return false;
    }

    /// <summary>
    /// Things hidden in 113 places (routine c494). Each is found once, but for skull keys, once a day, and two that come back
    /// while the party has none: the odd keys and the glass swords.
    /// </summary>
    private void SearchHidden(int y, int x)
    {
        const int keys = 13, skullKeys = 14, swords = 15, glassSword = 39;
        for (var place = 0; place < rules.HiddenKinds.Length; place++)
        {
            if (rules.HiddenLocations[place] != State.Location || rules.HiddenFloors[place] != State.Floor || rules.HiddenX[place] != x || rules.HiddenY[place] != y)
                continue;
            var returns = place switch
            {
                keys => State.Keys == 0 && FindObject(x, y, State.Floor) == 0,
                skullKeys => State.Day != State.SkullKeyDay,
                swords => State.Arms(glassSword) == 0 && FindObject(x, y, State.Floor) == 0,
                _ => false
            };
            if (!returns)
            {
                ref var found = ref State.At(0x585C + (place >> 3));
                var bit = (byte)(1 << (place & 7));
                if ((found & bit) != 0 || place is keys or skullKeys or swords)
                    continue;
                found |= bit;
            }
            if (place == skullKeys)
                State.SkullKeyDay = State.Day;
            var kind = rules.HiddenKinds[place];
            SetObject(FindFreeObject(), kind, kind, (byte)x, (byte)y, rules.HiddenFloors[place], rules.HiddenQualities[place]);
            MarkSight();
            ShowFound(kind);
            return;
        }
        PrintText("search-nothing");
    }

    /// <summary>The first chest in a cell, or the number of records if there is none.</summary>
    private int FindChest(int y, int x)
    {
        for (var index = 1; index < Ultima5Object.Count; index++)
            if (State.Object(index).Tile == ChestThing && IsAt(State.Object(index), x, y, State.Floor))
                return index;
        return Ultima5Object.Count;
    }

    /// <summary>Search above the ground and in fights (routine c8dc).</summary>
    internal async Task Search()
    {
        if (State.IsInDungeon)
        {
            await SearchInDungeon();
            return;
        }
        if (!await ChooseDirection())
            return;
        int x = State.X + State.StepX, y = State.Y + State.StepY;
        var member = await ChooseActor();
        if (member == NoMember)
            return;
        var tile = State.Cell(y, x);
        if (FindChest(y, x) is < Ultima5Object.Count and var chest)
        {
            PrintText("search-finds-chest");
            JudgeChest(member, chest);
            return;
        }
        if (FindObjectBackwards(x, y, State.Floor) == CorpseThing)
        {
            PrintText("search-finds-body");
            SearchCorpse(member, State.StepX);
            return;
        }
        PrintText(tile switch
        {
            0x2B => "search-stump",
            0x4F => "search-wall",
            0x5A => "search-shelf",
            0x5C or 0x5D => "search-bookshelf",
            WellTile => "search-well",
            0xA5 => "search-desk",
            0xA6 => "search-barrel",
            0xA8 => "search-vanity",
            0xAB or 0xAC => "search-bed",
            0xAD => "search-dresser",
            TrunkTile => "search-trunk",
            0xB2 => "search-brazier",
            0xBC => "search-fireplace",
            _ => "search-place"
        });
        PrintText("search-finds");
        if (tile == SecretDoorTile)
        {
            PrintText("search-door");
            State.Cell(y, x) = State.IsUnderground ? DoorTile : LockedDoorTile;
            MarkSight();
        }
        else if ((tile == GateTile || !DigUpMoonstone(State.Floor, y, x)) && !PickHerbs(y, x))
            SearchHidden(y, x);
    }

    private const byte WellTile = 0xA1, TrunkTile = 0xAF;

    /// <summary>The number that a throw of 30 must pass for a deed in a dungeon: a deep floor is hard, a nimble member is good.</summary>
    private int DungeonDifficulty(int member) => (ushort)(State.Floor * 2 - State.Character(member).Dexterity + 30) >> 1;

    /// <summary>Search in a dungeon's corridor (routine c5c6).</summary>
    private async Task SearchInDungeon()
    {
        const byte ladderAbove = 8;
        var member = await ChooseActor();
        if (member == NoMember)
            return;
        if (State.TorchLight == 0 && State.SpellLight == 0)
        {
            PrintText("dig-darkness");
            return;
        }
        if (await ChooseDungeonDirection(Facing) == 0)
            return;
        int x = State.StepX, y = State.StepY, floor = State.Floor;
        var cell = DungeonCell(floor, y, x);
        var difficulty = DungeonDifficulty(member);
        PrintText("dig-find");
        switch (cell & 0xF0)
        {
            case 0x00: PrintText("dig-nothing"); break;
            case 0x10 or 0x20 or 0x30: PrintText("dig-ladder"); break;
            case 0x40:
                int trap;
                if (Random.Next(30, 1) <= difficulty)
                    trap = Random.Next(8, 1);
                else if (cell == 0x40)
                {
                    PrintText("dig-no-trap");
                    break;
                }
                else
                    trap = floor;
                PrintText(trap < 4 ? "dig-simple" : trap < 7 ? "dig-some" : "dig-complex");
                break;
            case 0x50: PrintText("dig-fountain"); break;
            case 0x60 when cell == 0x60: PrintText("dig-pit-hidden"); break;
            case 0x60 when cell == 0x61:
                const int lowest = 7;
                PrintText("dig-pit");
                DungeonCell(floor, y, x) = 0x60;
                if (floor < lowest)
                    DungeonCell(floor + 1, y, x) |= ladderAbove;
                ShowChangedCorridor();
                break;
            case 0x60 when cell == 0x62:
                if (Random.Next(30, 1) <= difficulty)
                {
                    PrintText("dig-pit-nothing");
                    break;
                }
                PrintText("dig-bomb");
                DungeonCell(floor, y, x) &= ladderAbove;
                break;
            case 0x70: PrintText("dig-treasure"); break;
            case 0x80: PrintText($"dig-field-{Math.Min(cell & 15, 4)}"); break;
            case 0x90: PrintText("dig-impossible"); break;
            case 0xA0: PrintText("dig-room"); break;
            case 0xB0: PrintText("dig-wall"); break;
            case 0xC0 when (DungeonLooks & 15) == 1: PrintText("dig-stalactite"); break;
            case 0xC0 when (DungeonLooks & 15) == 2: PrintText("dig-cave-in"); break;
            case 0xC0:
                PrintText("dig-skeleton");
                PrintText("dig-crumbles");
                DungeonCell(floor, y, x) = (byte)(cell & ladderAbove | 0xB0);
                ShowChangedCorridor();
                break;
            case 0xD0:
                PrintText("dig-hidden-door");
                DungeonCell(floor, y, x) = (byte)(cell & ladderAbove | 0xE0);
                ShowChangedCorridor();
                break;
            case 0xE0 or 0xF0: PrintText("dig-door"); break;
        }

        void ShowChangedCorridor()
        {
            DrawCorridor(true);
            DissolveView();
        }
    }

    private const int ViewLeft = 8, ViewTop = 8, ViewRight = 0xB7, ViewBottom = 0xB7;

    /// <summary>The view of the hidden page appears bit by bit (routine 0f46).</summary>
    internal void DissolveView() => Draw(Ultima5Drawing.Dissolve, ViewLeft, ViewTop, ViewRight, ViewBottom, 0);
}
