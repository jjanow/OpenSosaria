namespace OpenSosaria.Core;

/// <summary>
/// The parts of the dungeon view, as the calls of the display driver. See docs/re/ultima4/dungeons.md, "The view". The
/// walls are drawn only when they change; fields and things before the party are drawn over them each time.
/// </summary>
public sealed partial class Ultima4Session
{
    /// <summary>Driver calls: rows of a tile drawn larger, a block of tiles, clear the view, a point, a wall.</summary>
    private const int TileRowsCall = 0x02, TileBlockCall = 0x04, ClearCall = 0x14, PointCall = 0x1C, WallCall = 0x24;
    /// <summary>
    /// Columns of the table of coordinates (2d74). The first four have six depths and the others four. x is 8 to 183 from
    /// the left of the screen and y the same from the top.
    /// </summary>
    private const int LeftEdge = 0, RightEdge = 6, TopEdge = 12, BottomEdge = 18, LeftDoorNear = 24, LeftDoorFar = 28,
        RightDoorNear = 32, RightDoorFar = 36, DoorTopNear = 40, DoorTopFar = 44, DoorBottomNear = 48, DoorBottomFar = 52,
        CeilingNear = 56, CeilingFar = 60, FloorNear = 64, FloorFar = 68, HoleLeftNear = 72, HoleLeftFar = 76, HoleRightNear = 80,
        HoleRightFar = 84, RailLeft = 88, RailRight = 92, RungsUp = 96, RungsDown = 108;
    private const int RungSets = 4, FarthestDepth = 4, LadderColour = 3;

    private readonly List<Ultima4DungeonPart> parts = [];
    /// <summary>Set when something was drawn over the dungeon (9446).</summary>
    private bool redrawsDungeon;
    private (ushort Level, byte X, byte Y, ushort Facing, bool Dark, byte Under, byte Ahead, byte Second) lastDungeonView;
    private int depth, thingWait, trapWait, thingFrame;

    // Routine 3dc8, scene 3
    partial void RedrawDungeon()
    {
        PutDirection("dungeon-direction", Party.Facing);
        FlowTiles();
        DrawDungeon(withThings: true);
    }

    private void DrawDungeon(bool withThings)
    {
        DrawWallsIfChanged();
        if (withThings)
            DrawThings();
        ObserveDungeon();
        if (parts.Count == 0)
            return;
        Report(new Ultima4DungeonViewEvent([.. parts]) { Sight = LookAhead() });
        parts.Clear();
    }

    private Ultima4DungeonSight LookAhead()
    {
        return new(Party.Lit != 0, Party.Facing, Column(0), Column(-1), Column(1));

        byte[] Column(int side)
        {
            var cells = new byte[FarthestDepth];
            for (depth = 0; depth < FarthestDepth; depth++)
                cells[depth] = CellBeside(side);
            return cells;
        }
    }

    private void AddPart(int operation, params int[] arguments) => parts.Add(new(operation, arguments));

    // Routine b677
    private void DrawWallsIfChanged()
    {
        const int darkRest = 1, litRest = 13;
        drawingRest = Party.Lit == 0 ? darkRest : litRest;
        LookAround();
        var last = lastDungeonView;
        var changed = redrawsDungeon || (Party.Level, Party.X, Party.Y, Party.Facing, Party.Lit == 0, Under) !=
            (last.Level, last.X, last.Y, last.Facing, last.Dark, last.Under) ||
            // What is behind a field or a wall is not compared.
            (Under & 0xF0) is not DungeonField and < DungeonRoomDoor && (Ahead != last.Ahead ||
            (Ahead & 0xF0) is not DungeonField and < DungeonDoorway && SecondAhead != last.Second);
        if (!changed)
            return;
        lastDungeonView = (Party.Level, Party.X, Party.Y, Party.Facing, Party.Lit == 0, Under, Ahead, SecondAhead);
        redrawsDungeon = false;
        AddPart(ClearCall);
        if (Party.Lit != 0)
            DrawWalls();
    }

    // Routine b4df
    private void DrawWalls()
    {
        for (depth = 0; depth < FarthestDepth; depth++)
        {
            var cell = CellBeside(0);
            switch (cell & 0xF0)
            {
                case 0x10: DrawLadder(up: true); break;
                case DungeonLadderDown: DrawLadder(up: false); break;
                case 0x30: DrawLadder(up: false); DrawLadder(up: true); break;
                case 0x50: DrawHole(ceiling: true); break;
                case 0x60: DrawHole(ceiling: false); break;
                case DungeonField:
                    DrawField(cell);
                    return;
                case DungeonDoorway:
                    DrawWallAhead();
                    DrawDoorAhead();
                    if (depth != 0)
                        return;
                    // In a doorway the walls beside it are not seen.
                    continue;
                case DungeonRoomDoor:
                    DrawWallAhead();
                    DrawDoorAhead();
                    return;
                case DungeonHiddenDoor or DungeonWall:
                    DrawWallAhead();
                    return;
            }
            DrawSide(-1, LeftEdge, LeftDoorNear, LeftDoorFar);
            DrawSide(1, RightEdge, RightDoorNear, RightDoorFar);
        }
        if ((CellBeside(0) & 0xF0) is DungeonWall or DungeonHiddenDoor)
            DrawWallAhead();
    }

    /// <summary>The cell at the depth being drawn, or to its left (-1) or right (1) (routine af36).</summary>
    private byte CellBeside(int side)
    {
        var (x, y) = rules.DungeonStep(Party.Facing);
        return DungeonCell(Party.X + x * depth - y * side, Party.Y + y * depth + x * side);
    }

    private int At(int column, int further = 0) => rules.DungeonView(column, depth + further);
    /// <summary>Walls across the way have another colour than those along it, and it depends on the direction.</summary>
    private int ColourAhead => (Party.Facing & 1) + 1;
    private int ColourBeside => 2 - (Party.Facing & 1);

    /// <summary>A wall from one x to another, with its top and bottom at both ends, a colour and a second colour.</summary>
    private void AddWall(int left, int right, int topLeft, int bottomLeft, int topRight, int bottomRight, int colour, int second = 0) =>
        AddPart(WallCall, left, right, topLeft, bottomLeft, topRight, bottomRight, colour, second);

    // Routine b21d
    private void DrawWallAhead() => AddWall(At(LeftEdge), At(RightEdge) + 1, At(TopEdge), At(BottomEdge), At(TopEdge), At(BottomEdge),
        ColourAhead);

    // Routine b35c
    private void DrawDoorAhead() => AddWall(At(LeftEdge, 1), At(RightEdge, 1), At(TopEdge, 1), At(BottomEdge), At(TopEdge, 1),
        At(BottomEdge), depth == 0 ? 0 : LadderColour, depth == 0 ? LadderColour : 0);

    /// <summary>The wall beside the way, with a door in it, or the wall beyond an opening (routines b418, b47a).</summary>
    private void DrawSide(int side, int edge, int doorNear, int doorFar)
    {
        var kind = CellBeside(side) & 0xF0;
        if (kind < DungeonDoorway)
        {
            AddWall(At(edge), At(edge, 1), At(TopEdge, 1), At(BottomEdge, 1), At(TopEdge, 1), At(BottomEdge, 1), ColourAhead);
            return;
        }
        AddWall(At(edge), At(edge, 1), At(TopEdge), At(BottomEdge), At(TopEdge, 1), At(BottomEdge, 1), ColourBeside);
        if (kind < DungeonHiddenDoor)
            AddWall(At(doorNear), At(doorFar), At(DoorTopNear), At(DoorBottomNear), At(DoorTopFar), At(DoorBottomFar), LadderColour);
    }

    /// <summary>A hole in the ceiling or the floor (routines a94a, aa29). The sloping sides are two points wide.</summary>
    private void DrawHole(bool ceiling)
    {
        var (near, far) = ceiling ? (At(CeilingNear), At(CeilingFar)) : (At(FloorNear), At(FloorFar));
        var (left, leftFar, right, rightFar) = (At(HoleLeftNear), At(HoleLeftFar), At(HoleRightNear), At(HoleRightFar));
        AddLine(left, near, leftFar, far);
        AddLine(left + 1, near, leftFar + 1, far);
        AddLine(leftFar + 1, far, rightFar, far);
        AddLine(rightFar, far, right, near);
        AddLine(rightFar - 1, far, right - 1, near);
        AddLine(right - 1, near, left + 1, near);
    }

    /// <summary>A hole with a ladder, which is seen from its side when looking north or south (routines afb5, b0e9).</summary>
    private void DrawLadder(bool up)
    {
        const int middle = 0x5F, railEnd = 0x5E;
        DrawHole(ceiling: up);
        var (hole, rungs) = up ? (At(CeilingNear), RungsUp) : (At(FloorNear), RungsDown);
        if ((Party.Facing & 1) != 0)
        {
            AddLine(middle, hole, middle, middle);
            AddLine(middle + 1, hole, middle + 1, middle);
            return;
        }
        foreach (var rail in (ReadOnlySpan<int>)[At(RailLeft), At(RailLeft) + 1, At(RailRight), At(RailRight) - 1])
            if (up)
                AddLine(rail, hole, rail, railEnd);
            else
                AddLine(rail, middle, rail, hole);
        for (var rung = 0; rung < 3; rung++)
            AddLine(At(RailLeft), At(rungs + rung * RungSets), At(RailRight), At(rungs + rung * RungSets));
    }

    /// <summary>A line of points, both ends included (routines 215a, a842).</summary>
    private void AddLine(int x, int y, int toX, int toY)
    {
        var (stepX, stepY) = (Math.Sign(toX - x), Math.Sign(toY - y));
        var (wide, high) = (Math.Abs(toX - x), Math.Abs(toY - y));
        var (longer, shorter) = (Math.Max(wide, high), Math.Min(wide, high));
        var rest = longer / 2;
        for (var left = longer; ; left--)
        {
            AddPart(PointCall, y, x, LadderColour);
            if (left == 0)
                return;
            rest -= shorter;
            // A sloping line steps aside when nothing is left, a straight one never.
            var aside = shorter != 0 && rest <= 0;
            if (aside)
                rest += longer;
            if (aside || high >= wide)
                y += stepY;
            if (aside || high < wide)
                x += stepX;
        }
    }

    /// <summary>A field fills the way (routine a7f2).</summary>
    private void DrawField(byte cell)
    {
        const int tileSize = 16;
        AddPart(TileBlockCall, (At(BottomEdge) - At(TopEdge) + 1) / tileSize, (At(RightEdge) - At(LeftEdge) + 1) / tileSize,
            cell & 3 | Ultima4Tiles.PoisonField, At(TopEdge), At(LeftEdge) / 4);
    }

    // Things

    /// <summary>Draws what stands before the party, up to the first thing that hides the rest (routine adef).</summary>
    private void DrawThings()
    {
        if (Party.Lit == 0)
        {
            AddPart(ClearCall);
            return;
        }
        ReadOnlySpan<byte> cells = [Under, Ahead, SecondAhead, ThirdAhead];
        for (depth = 0; depth < cells.Length && DrawThing(cells[depth]); depth++) { }
    }

    /// <summary>Draws the creature or thing in a cell. False when nothing behind it can be seen (routine ad6a).</summary>
    private bool DrawThing(byte cell)
    {
        if (thingWait-- == 0)
        {
            thingWait = Speed - 1;
            thingFrame = Random.Next() & 3;
        }
        // Routine abe5
        var kind = cell & 0xF0;
        if ((cell & 0xF) != 0 && kind is not (DungeonTrap or DungeonFountain or DungeonField) && kind < DungeonRoomDoor)
        {
            DrawLarger((byte)((cell & 0xF) * 4 + thingFrame + Ultima4Creatures.Rat - 4));
            return false;
        }
        // Routine ab08
        if (trapWait-- == 0)
            trapWait = Speed - 1;
        switch (kind)
        {
            case DungeonChest: DrawLarger(Ultima4Tiles.Chest); return false;
            case DungeonOrb: DrawLarger(Ultima4Tiles.MagicBolt); return false;
            case DungeonFountain: DrawLarger(2); return false;
            case DungeonAltar: DrawLarger(Ultima4Tiles.Altar); return false;
            case DungeonField:
                DrawField(cell);
                drawingRest = depth switch { 0 => 0, 1 => 1, 2 => 6, _ => 10 };
                return false;
            case DungeonTrap:
                // Now and then a trap can be seen for a moment: rocks above, a pit below.
                if (trapWait == 1 && (Random.Next() & 0x3F) == 0 && (cell & 0xF) != 0)
                    DrawHole(ceiling: (cell & 0xF) < 8);
                return true;
            case >= DungeonDoorway:
                return depth == 0 && kind < DungeonRoomDoor;
            default:
                return true;
        }
    }

    /// <summary>A tile larger the nearer it is (routine ac23).</summary>
    private void DrawLarger(byte tile)
    {
        drawingRest = 0;
        switch (depth)
        {
            case 0:
                for (var row = 0; row < 48; row++)
                    AddPart(TileRowsCall, tile, row / 3, 0x70 + row, 0x14, 2);
                break;
            case 1:
                for (var row = 0; row < 32; row++)
                    AddPart(TileRowsCall, tile, row / 2, 0x68 + row, 0x14, 2);
                break;
            case 2:
                AddPart(TileBlockCall, 1, 1, tile, 0x60, 0x16);
                break;
            default:
                for (var row = 0; row < 8; row++)
                    AddPart(TileRowsCall, tile, row * 2, 0x60 + row, 0x16, 1);
                break;
        }
    }
}
