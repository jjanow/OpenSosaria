namespace OpenSosaria.Core;

/// <summary>Rooms of dungeons and those who wander between them (overlays DUNGEON and DNGLOOK). See docs/re/ultima5/dungeons.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>
    /// Who wanders in the corridors of this floor: object 1. Its tile is the number of its picture, its quality the kind of foe or FF for
    /// nobody, its animation the way it moves in the view, and its last byte FF if it hangs from the ceiling.
    /// </summary>
    private Ultima5Object Wanderer => State.Object(1);
    /// <summary>Where the wanderer was before its last step, in the co-ordinates of object 2.</summary>
    private Ultima5Object WandererBefore => State.Object(2);

    private void ForgetWanderer()
    {
        var wanderer = Wanderer;
        (wanderer.Shown, wanderer.Tile, wanderer.X, wanderer.Y, wanderer.Quality) = (0, 0, None, None, None);
    }

    /// <summary>A new wanderer comes to the floor, one of eight kinds (routine 8304). Spiders and slime hang from the ceiling every other time.</summary>
    /// <param name="isNew">Otherwise the one that is there stays, and only its picture is loaded.</param>
    internal void PlaceWanderer(bool isNew)
    {
        const byte spider = 0x16, slime = 0x18;
        if (!isNew)
            return;
        var number = Random.Next(7);
        var (wanderer, before) = (Wanderer, WandererBefore);
        (wanderer.Shown, wanderer.Tile, wanderer.Extra) = ((byte)number, (byte)number, 0);
        (wanderer.Animation, wanderer.Quality, wanderer.Floor) = (rules.WandererLooks[number], rules.WandererKinds[number], State.Floor);
        if (FindWandererPlace() is not { } place)
        {
            (wanderer.X, wanderer.Y, before.X, before.Y) = (None, None, None, None);
            (wanderer.Shown, wanderer.Tile, wanderer.Quality) = (0, 0, None);
            return;
        }
        (wanderer.X, wanderer.Y) = (before.X, before.Y) = place;
        if (wanderer.Quality is spider or slime && Random.Next(99) > 48)
            wanderer.Extra = None;
    }

    /// <summary>
    /// A free cell in neither the party's row nor its column. After eight tries there is none (routine 8422). When a fight has led the party down into
    /// the Underworld, its floor FF is no floor of the dungeon: the program takes whatever lies there, which are texts.
    /// </summary>
    private (byte X, byte Y)? FindWandererPlace()
    {
        const int tries = 8;
        for (var i = 0; i < tries; i++)
        {
            var (y, x) = Math.DivRem(Random.Next(63), 8);
            var kind = (State.Floor == None ? rules.CellsOfNoFloor[y * 8 + x] : DungeonCell(State.Floor, y, x)) & 0xF0;
            if (kind is < PitCell or OpenChestCell && x != State.X && y != State.Y)
                return ((byte)x, (byte)y);
        }
        return null;
    }

    /// <summary>
    /// The wanderer takes a step in any direction (routine 89b2). It goes back to where it was only once in eight times. A reaper stands still.
    /// </summary>
    /// <returns>Whether it comes upon the party. Then it stays in the cell before.</returns>
    private bool MoveWanderer()
    {
        const byte reaper = 0x1B;
        const int tries = 8;
        var (wanderer, before) = (Wanderer, WandererBefore);
        if (wanderer.Quality == None)
            return false;
        for (var i = 0; i < tries && wanderer.Quality != reaper; i++)
        {
            var step = StepTo(Random.Next(3));
            int x = wanderer.X + step.X & 7, y = wanderer.Y + step.Y & 7;
            if ((DungeonCell(State.Floor, y, x) & 0xF0) is PitCell or FieldCell or >= OpenRoom || (x, y) == (before.X, before.Y) && Random.Next(7) != 1)
                continue;
            (before.X, before.Y) = (wanderer.X, wanderer.Y);
            (wanderer.X, wanderer.Y) = ((byte)x, (byte)y);
            break;
        }
        if (wanderer.X != State.X || wanderer.Y != State.Y)
            return false;
        (wanderer.X, wanderer.Y) = (before.X, before.Y);
        return true;
    }

    /// <summary>The wanderer attacks, and the party turns to it (routine 8d4e).</summary>
    private async Task SufferAttack()
    {
        PrintText("attacked-below");
        var before = WandererBefore;
        CameBy = (byte)((before.X - 1 & 7) == State.X ? 1 : (before.X + 1 & 7) == State.X ? 3 : (before.Y - 1 & 7) == State.Y ? 2 : 0);
        if (CameBy != Facing)
        {
            PrintText("attacked-from");
            PrintText($"attacked-{CameBy}");
            Facing = CameBy;
        }
        PrintText("attacked-end");
        ShowCorridor();
        Pause(2);
        EndDungeonView();
        (ExitUsed, FightKind) = (0, DungeonFight);
        BuildCorridorField();
        await RunFight(0, Wanderer.Quality, DungeonFight);
        TakeExit();
        BeginDungeonView(true);
        // Outside there is nowhere to wander, but the program still looks for a place.
        if (State.IsInDungeon || rules.PlaysAsProgram)
            PlaceWanderer(true);
        if (State.IsInDungeon)
            ShowCorridor();
    }

    /// <summary>
    /// Attack in a corridor: the wanderer in front of the party (routine 9f1a). The party goes on where it left the field, as after a fight
    /// that it did not begin. In the program only a ladder leads elsewhere, and whoever leaves by a side stays in this cell.
    /// </summary>
    /// <returns>Whether it takes a turn, which it never does in the program.</returns>
    internal async Task<int> AttackInDungeon()
    {
        PrintText("attack-ahead");
        var ahead = StepTo(Facing);
        if ((State.X + ahead.X & 7) != Wanderer.X || (State.Y + ahead.Y & 7) != Wanderer.Y)
        {
            PrintText("attack-nobody");
            return Refused;
        }
        FightKind = DungeonFight;
        EndDungeonView();
        BuildCorridorWalls();
        BuildCorridorField();
        await RunFight(0, Wanderer.Quality, DungeonFight);
        if (!rules.PlaysAsProgram)
            TakeExit();
        else if (ExitUsed is ExitUp or ExitDown)
        {
            if (State.Floor == (ExitUsed == ExitUp ? 0 : LowestFloor))
                LeaveDungeon();
            else
                State.Floor = (byte)(State.Floor + (ExitUsed == ExitUp ? -1 : 1));
        }
        BeginDungeonView(true);
        if (!State.IsOutdoors)
        {
            PlaceWanderer(true);
            ShowCorridor();
        }
        return Refused;
    }

    /// <summary>
    /// A room (routine 81d0). It is a battlefield of its own. When its foes are beaten and all have left, it is an empty room from then on.
    /// </summary>
    internal async Task EnterRoom(byte cell)
    {
        const int roomLength = 0x160, rooms = 16, noRooms = 0x22;
        PrintText("room-enter");
        // From below one comes in as from the south, from above as from the north.
        Facing = CameBy switch { < FromBelow => CameBy, FromBelow => 0, _ => 2 };
        var room = cell & 15;
        var active = State.ActivePlayer;
        State.ActivePlayer = State.Acting = None;
        // The second dungeon has no rooms and no place in the file.
        var file = (Math.Max(State.Location - noRooms, 0) * rooms + room) * roomLength;
        files.Read("DUNGEON.CBT").AsSpan(file, roomLength).CopyTo(State.Field);
        State.LocationBefore = State.Location;
        var (x, y) = (State.X, State.Y);
        var wanderers = State.Objects.Slice(Ultima5Object.Length, 2 * Ultima5Object.Length).ToArray();
        (State.Location, ExitUsed) = (None, 0);
        BuildField(FieldOfRoom, cell);
        Redraw();
        FightKind = RoomFight | DungeonFight;
        if (!await Fight())
        {
            if (ExitUsed == ExitMirror)
            {
                await EndGame();
                if (IsOver)
                    return;
            }
            State.Location = State.LocationBefore;
            FinishRoom(room);
            DungeonCell(State.Floor, y, x) &= 0xAF;
        }
        (State.X, State.Y, State.Location) = (x, y, State.LocationBefore);
        TakeExit();
        wanderers.CopyTo(State.Objects[Ultima5Object.Length..]);
        State.ActivePlayer = active;
    }

    /// <summary>The party goes on where it left a fight: into the next cell, or up or down (routine b26a).</summary>
    private void TakeExit()
    {
        const int west = 1, east = 2, north = 3, south = 4;
        switch (ExitUsed)
        {
            case west: Go(3); break;
            case east: Go(1); break;
            case north: Go(0); break;
            case south: Go(2); break;
            case ExitUp when State.Floor != 0:
                State.Floor--;
                CameBy = FromBelow;
                break;
            case ExitDown when State.Floor != LowestFloor:
                State.Floor++;
                CameBy = FromAbove;
                break;
            case ExitUp or ExitDown:
                LeaveDungeon();
                break;
        }

        void Go(byte direction)
        {
            var step = StepTo(direction);
            (State.X, State.Y) = ((byte)(State.X + step.X & 7), (byte)(State.Y + step.Y & 7));
            CameBy = Facing = direction;
        }
    }

    /// <summary>The bits of the finished rooms, 16 for each dungeon but the second, which has none (58e0).</summary>
    private ref byte FinishedRooms(int room, out byte bit)
    {
        const int noRooms = 0x22;
        var number = Math.Max(State.Location - noRooms, 0) * 16 + room;
        bit = (byte)(1 << (number & 7));
        return ref State.At(0x58E0 + (number >> 3));
    }

    /// <summary>The game remembers that a room is finished, but for six whose foes come back (routine aad4).</summary>
    private void FinishRoom(int room)
    {
        if (rules.RestlessRooms.Contains((byte)(State.Location << 4 | room)))
            return;
        ref var rooms = ref FinishedRooms(room, out var bit);
        rooms |= bit;
    }

    /// <summary>Finished rooms are empty ones when the party comes to the dungeon (routine abca).</summary>
    private void CloseFinishedRooms()
    {
        foreach (ref var cell in State.Dungeon)
            if ((cell & 0xF0) == RoomCell && (FinishedRooms(cell & 15, out var bit) & bit) != 0)
                cell &= 0xAF;
    }
}
