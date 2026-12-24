namespace OpenSosaria.Core;

/// <summary>Battlefields of corridors, camps and rooms in dungeons (overlay DNGLOOK). See docs/re/ultima5/dungeons.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>What <see cref="BuildField"/> sets up: a camp, its foes alone, a corridor's fight or a room.</summary>
    private const int FieldOfCamp = 0, FieldOfNight = 1, FieldOfCorridor = 2, FieldOfRoom = 3;
    /// <summary>
    /// Beside the 11 by 11 cells of a battlefield lie the places of those who come in: the party's columns and rows for each side in rows 1 to
    /// 4, and what 16 others are, their columns and their rows in rows 5 to 7.
    /// </summary>
    private const int PlacesColumn = 11, PartyRowsColumn = 17, FoesRow = 5, FoeColumnsRow = 6, FoeRowsRow = 7, FieldSide = 11;

    private Span<byte> FieldRow(int row, int column, int length) => State.Field.Slice(row * Ultima5State.MapSide + column, length);
    private ref byte FieldCellAt(int row, int column) => ref State.Field[row * Ultima5State.MapSide + column];

    /// <summary>
    /// Sets the party and its foes on a field (routine b40e). The party stands on the side that it came from. A room's foes come only
    /// while it is not finished. Some of them are left to chance, one kind for each of four signs.
    /// </summary>
    internal void BuildField(int kind, int cell)
    {
        const int choices = 4;
        if (kind != FieldOfNight)
            PlacePartyInField();
        if (kind == FieldOfCamp || kind == FieldOfRoom && cell < RoomCell)
            return;
        Span<byte> chosen = stackalloc byte[choices];
        foreach (ref var foe in chosen)
            foe = rules.RoomFoes[Random.Next(7)];
        for (var entry = 0; entry < Ultima5State.FoeEntries; entry++)
        {
            const byte openSpace = 0xB4, thingKind = 0xE8, byChance = 0xEC;
            var tile = FieldCellAt(FoesRow, PlacesColumn + entry);
            if (tile == 0)
                continue;
            int x = FieldCellAt(FoeColumnsRow, PlacesColumn + entry), y = FieldCellAt(FoeRowsRow, PlacesColumn + entry);
            var group = tile & 0xFC;
            if (tile < Ultima5Foe.FirstTile || group is openSpace or thingKind)
                PlaceRoomThing(tile, x, y);
            else
                PlaceFoe(group == byChance ? chosen[tile & 3] : tile - Ultima5Foe.FirstTile >> 2, x, y);
        }
    }

    private void PlacePartyInField()
    {
        var row = Facing switch { 0 => 3, 1 => 2, 3 => 1, _ => 4 };
        PlaceParty();
        for (var index = 0; index < State.PartyCount; index++)
        {
            var (actor, thing) = (Actor(index), State.Object(index));
            thing.X = actor.X = FieldCellAt(row, PlacesColumn + index);
            thing.Y = actor.Y = FieldCellAt(row, PartyRowsColumn + index);
        }
    }

    /// <summary>A thing of a room. Chests and gold are better on deep floors.</summary>
    private void PlaceRoomThing(byte tile, int x, int y)
    {
        const int firstKind = 3, kinds = 16;
        var index = PlaceThing(tile, x, y);
        switch (tile)
        {
            case ChestThing:
                State.Object(index).Quality = (byte)(State.Floor * 3 + 7);
                break;
            case GoldThing:
                State.Object(index).Quality = (byte)Random.Next(State.Floor * 10 + 10, 1);
                break;
            case >= firstKind and < kinds:
                State.Object(index).Quality = (byte)(Random.Next(rules.RoomSpreads[tile - firstKind] - 1) + rules.RoomQualities[tile - firstKind]);
                break;
        }
    }

    /// <summary>
    /// The battlefield of a corridor or a camp (routine afce): its walls, the places of the party for each side, those of its foes in a mixed
    /// order, and who the foes are.
    /// </summary>
    internal void BuildCorridorField()
    {
        const byte campfire = 0xB3;
        var isCamp = (FightKind & CampFight) != 0;
        for (var row = 0; row < FieldSide; row++)
            FieldRow(row, 0, FieldSide).Fill(State.ArenaGround);
        if (isCamp)
            FieldCellAt(FieldMiddle, FieldMiddle) = campfire;
        BuildCorridorWalls();
        // The plates of rooms, of which a corridor has none.
        FieldRow(8, PlacesColumn, 16).Fill(None);
        for (var side = 0; side < 4; side++)
        {
            // From the west, the east, the north and the south: each side's columns are another one's rows.
            var (columns, rows) = side switch { 0 => (1, 3), 1 => (2, 0), 2 => (3, 1), _ => (0, 2) };
            (isCamp ? rules.CampColumns : rules.PartyPlaces(columns)).CopyTo(FieldRow(side + 1, PlacesColumn, Ultima5State.PartySize));
            (isCamp ? rules.CampRows : rules.PartyPlaces(rows)).CopyTo(FieldRow(side + 1, PartyRowsColumn, Ultima5State.PartySize));
        }
        const int entries = Ultima5State.FoeEntries;
        var foes = Facing switch { 2 => 3, 3 => 2, _ => Facing };
        (isCamp ? rules.CampFoeColumns : rules.FoePlaces(foes)).CopyTo(FieldRow(FoeColumnsRow, PlacesColumn, entries));
        (isCamp ? rules.CampFoeRows : rules.FoePlaces(foes ^ 2)).CopyTo(FieldRow(FoeRowsRow, PlacesColumn, entries));

        var order = new int[entries];
        for (var i = 0; i < entries; i++)
            order[i] = i;
        for (var i = 0; i < entries; i++)
        {
            var other = Random.Next(entries - 1);
            (order[i], order[other]) = (order[other], order[i]);
            FieldCellAt(FoesRow, PlacesColumn + i) = 0;
        }
        var foe = isCamp ? rules.WandererKinds[Random.Next(7)] : Wanderer.Quality;
        var group = rules.Foe(foe).Group;
        var number = Random.Next(group, 1);
        if (group is 8 or 16)
            number = group;
        for (var i = 0; i < number; i++)
            FieldCellAt(FoesRow, PlacesColumn + order[i]) = Ultima5Foe.TileOf(foe);
    }

    /// <summary>
    /// The walls of a corridor's battlefield (routine aefc) with the ways to the four cells around, and in the middle what stands in the party's
    /// cell: a ladder, a chest or a fountain.
    /// </summary>
    internal void BuildCorridorWalls()
    {
        const int near = 1, far = 9, last = FieldSide - 1;
        FieldRow(near, 0, FieldSide).Fill(State.ArenaWall);
        FieldRow(far, 0, FieldSide).Fill(State.ArenaWall);
        for (var row = 0; row < FieldSide; row++)
            FieldCellAt(row, near) = FieldCellAt(row, far) = State.ArenaWall;
        FieldCellAt(0, 0) = FieldCellAt(0, last) = FieldCellAt(last, 0) = FieldCellAt(last, last) = None;
        var kind = OwnKind;
        if (kind is > Corridor and < FieldCell)
        {
            if (rules.LadderTiles[kind >> 4] is not 0 and var tile)
                FieldCellAt(FieldMiddle, FieldMiddle) = tile;
            State.HasDoubleLadder = (byte)(kind == TwoWayLadder ? 1 : 0);
            if (kind == TwoWayLadder)
                Draw(Ultima5Drawing.Effect, 0);
        }
        for (var side = 0; side < 4; side++)
            BuildSide(side, kind);
    }

    /// <summary>One side of the field, by the cell that lies there (routine ae2e): open, a door's width, or closed.</summary>
    private void BuildSide(int side, int ownKind)
    {
        const int wide = 7, narrow = 5;
        var step = StepTo(side);
        var kind = DungeonCell(State.Floor, State.Y + step.Y, State.X + step.X) & 0xF0;
        if (kind is WallCell or OddWall or HiddenDoor)
        {
            CloseSide(side, ownKind == DoorwayCell);
            return;
        }
        var width = kind < OpenRoom ? wide : narrow;
        for (var i = -width / 2; i <= width / 2; i++)
            FieldCellAt(FieldMiddle + step.Y * 4 + step.X * i, FieldMiddle + step.X * 4 + step.Y * i) = State.ArenaGround;
    }

    /// <summary>Behind a wall there is nothing (routine ac0e). A doorway is narrower: a wall at its side brings its two posts. The program knows
    /// only walls to the north and west.</summary>
    private void CloseSide(int side, bool isDoorway)
    {
        const int north = 0, east = 1, south = 2, west = 3, post = 3;
        var step = StepTo(side);
        for (var i = -FieldMiddle; i <= FieldMiddle; i++)
            FieldCellAt(FieldMiddle + step.Y * FieldMiddle + step.X * i, FieldMiddle + step.X * FieldMiddle + step.Y * i) = None;
        if (!isDoorway)
            return;
        if (side == north || side == south && !rules.PlaysAsProgram)
            FieldCellAt(FieldMiddle - post, FieldMiddle) = FieldCellAt(FieldMiddle + post, FieldMiddle) = State.ArenaWall;
        else if (side == west || side == east && !rules.PlaysAsProgram)
            FieldCellAt(FieldMiddle, FieldMiddle - post) = FieldCellAt(FieldMiddle, FieldMiddle + post) = State.ArenaWall;
    }
}
