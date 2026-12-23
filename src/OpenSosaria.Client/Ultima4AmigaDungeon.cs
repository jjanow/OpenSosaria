using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The dungeon view of the Amiga edition: walls cut from a picture, and over them, at every pass, what stands or lies there.
/// See docs/re/ultima4/amiga-screen.md, "Dungeon".
/// </summary>
internal sealed class Ultima4AmigaDungeon(Ultima4AmigaScreen screen, Ultima4AmigaArt art, Func<byte> random)
{
    private const int Depths = 4, Middle = 100, CellSize = Ultima4AmigaScreen.CellSize, Width = Ultima4AmigaScreen.Width;
    private const int Field = 10, Doorway = 12, RoomDoor = 13, HiddenDoor = 14;
    private const byte White = Ultima4AmigaScreen.White;
    /// <summary>Columns of the table of coordinates, each with four depths.</summary>
    private const int CeilingNear = 0, CeilingFar = 4, FloorNear = 8, FloorFar = 12, HoleLeft = 16, HoleLeftFar = 20, HoleRight = 24,
        HoleRightFar = 28, RailLeft = 32, RailRight = 36, RungsUp = 40, RungsDown = 52, Rungs = 3;
    /// <summary>Lines are drawn from this corner of the view.</summary>
    private const int LinesLeft = 12, LinesTop = 4;
    private readonly byte[] pieces = art.Pictures["DNGP"].Pixels;
    private byte[] walls = [];
    private Ultima4DungeonSight sight = new(false, 0, [], [], []);
    /// <summary>The colour in use, which the last thing drawn leaves behind.</summary>
    private byte pen;

    /// <summary>Draws walls and things from new.</summary>
    internal void Draw(Ultima4DungeonSight seen)
    {
        sight = seen;
        screen.ClearView();
        if (!sight.Lit)
            return;
        DrawWalls();
        walls = screen.Snapshot();
        DrawThings();
    }

    /// <summary>Draws the things again over the same walls, which a pass does.</summary>
    internal void Redraw()
    {
        if (!sight.Lit)
            return;
        screen.Copy(walls, Ultima4AmigaScreen.ViewLeft, Ultima4AmigaScreen.ViewTop, Ultima4AmigaScreen.ViewPixels,
            Ultima4AmigaScreen.ViewPixels, Ultima4AmigaScreen.ViewLeft, Ultima4AmigaScreen.ViewTop);
        DrawThings();
    }

    // Routine 4932c
    private void DrawWalls()
    {
        for (var depth = 0; depth < Depths; depth++)
        {
            switch (sight.Ahead[depth] >> 4)
            {
                case Field: return;
                case Doorway:
                    DrawDoorAhead(depth);
                    if (depth > 0)
                        return;
                    continue;
                case RoomDoor:
                    DrawDoorAhead(depth);
                    return;
                case >= HiddenDoor:
                    DrawWallAhead(depth);
                    return;
            }
            DrawSide(sight.Left[depth] >> 4, "left", depth);
            DrawSide(sight.Right[depth] >> 4, "right", depth);
        }
    }

    private void DrawSide(int kind, string side, int depth)
    {
        if (kind is >= Doorway and < HiddenDoor)
            DrawDoor("door-" + side, depth, isMirrored: side == "right");
        else
            DrawWall((kind < Doorway ? "opening-" : "wall-") + side, depth, isMirrored: side == "left");
    }

    private void DrawWallAhead(int depth)
    {
        if (depth > 0)
            DrawWall("wall-ahead", depth - 1, isMirrored: false);
    }

    private void DrawDoorAhead(int depth)
    {
        if (depth == 0)
            return;
        DrawWallAhead(depth);
        DrawDoor("door-ahead-left", depth - 1, isMirrored: false);
        DrawDoor("door-ahead-right", depth - 1, isMirrored: true);
    }

    private ReadOnlySpan<int> Layout(string name, int line)
    {
        var words = Ultima4AmigaArt.LayoutNames[name].Words;
        return art.DungeonLayouts[name].AsSpan(line * words, words);
    }

    /// <summary>Rows of a piece, both up and down from the middle of the view (495d6, 496a4).</summary>
    private void DrawWall(string name, int line, bool isMirrored)
    {
        var at = Layout(name, line);
        for (var row = 0; row <= at[2]; row++)
        {
            CopyRow(at[3], at[4] / (Width / 2) - row, at[0], Middle + row, at[1] + 1, isMirrored);
            CopyRow(at[3], at[4] / (Width / 2) - row, at[0], Middle - row, at[1] + 1, isMirrored);
        }
    }

    /// <summary>Rows of a piece from the top down (498b4, 4992a).</summary>
    private void DrawDoor(string name, int line, bool isMirrored)
    {
        const int planeRow = Width / 8;
        var at = Layout(name, line);
        for (var row = 0; row <= at[2]; row++)
            CopyRow(at[3], at[4] / (Width / 2) + row, at[0] + at[5] % planeRow, Ultima4AmigaScreen.ViewTop + at[5] / planeRow + row, at[1] + 1,
                isMirrored);
    }

    /// <summary>Eight pixels at a time, from left to right, or from right to left when mirrored.</summary>
    private void CopyRow(int fromColumn, int fromRow, int column, int row, int columns, bool isMirrored)
    {
        for (var x = 0; x < columns * CellSize; x++)
            screen[column * CellSize + x, row] = pieces[fromRow * Width + (isMirrored ? (fromColumn + 1) * CellSize - 1 - x : fromColumn * CellSize + x)];
    }

    // Things

    /// <summary>Lists what is seen from near to far and then draws it from far to near (49ffe).</summary>
    private void DrawThings()
    {
        var things = new Stack<Action>();
        for (var depth = 0; depth < Depths; depth++)
        {
            var cell = sight.Ahead[depth];
            // The party's own cell hides nothing but behind a door that leads to a room, or a wall.
            var goesOn = cell == 0 || AddThings(things, cell, depth) || depth == 0 && cell >> 4 < RoomDoor;
            if (!goesOn)
                break;
        }
        while (things.TryPop(out var draw))
            draw();
    }

    /// <summary>False when nothing behind this cell is seen.</summary>
    private bool AddThings(Stack<Action> things, byte cell, int depth)
    {
        const int trapRarity = 0x3F, firstCeilingEnd = 8;
        const byte firstCreature = 0x8C, chest = 0x3C, orb = 0x4E, altar = 0x4A, fountain = 2;
        var (kind, creature) = (cell >> 4, cell & 15);
        if (creature != 0 && kind is not (8 or 9 or Field) && kind < RoomDoor)
        {
            var tile = firstCreature + creature * 4 | random() & 3;
            things.Push(() => DrawTile(tile, depth));
            if (kind is 1 or 2 or 3)
                AddLadders();
            return true;
        }
        switch (kind)
        {
            case 1 or 2 or 3: AddLadders(); break;
            case 4: things.Push(() => DrawTile(chest, depth)); break;
            case 7: things.Push(() => DrawTile(orb, depth)); break;
            case 8:
                // A trap shows itself now and then.
                if ((random() & trapRarity) == 0 && creature != 0)
                    things.Push(() => DrawHole(depth, ceiling: creature < firstCeilingEnd));
                break;
            case 9: things.Push(() => DrawTile(fountain, depth)); break;
            case Field:
                things.Push(() => DrawField(creature, depth));
                return false;
            case 11: things.Push(() => DrawTile(altar, depth)); break;
            case >= Doorway: return false;
        }
        return true;

        void AddLadders()
        {
            if ((kind & 1) != 0)
                things.Push(() => DrawLadder(depth, up: true));
            if ((kind & 2) != 0)
                things.Push(() => DrawLadder(depth, up: false));
        }
    }

    /// <summary>A tile's points as squares, larger the nearer it is. Its black leaves what is behind it (4a2a8 to 4a2e4).</summary>
    private void DrawTile(int tile, int depth)
    {
        const int size = Ultima4AmigaScreen.TileSize, pointX = 0x53, pointY = 0x62;
        if (depth == Depths - 1)
        {
            Point(pointX, pointY);
            return;
        }
        var (left, top, scale) = depth switch { 0 => (64, 120, 4), 1 => (80, 120, 2), _ => (88, 107, 1) };
        var points = screen.TilePixels(tile);
        for (var i = 0; i < points.Length; i++)
        {
            pen = points[i];
            if (pen == 0)
                continue;
            for (var y = 0; y < scale; y++)
                for (var x = 0; x < scale; x++)
                    screen[left + i % size * scale + x, top + i / size * scale + y] = pen;
        }
    }

    /// <summary>A field fills the way with bytes of the tiles, from a place that chance picks (49a14).</summary>
    private void DrawField(int kind, int depth)
    {
        const int firstByte = 0x80 - 0x20;
        ReadOnlySpan<(int Column, int Columns, int Top, int Rows)> places = [(1, 22, 12, 176), (3, 18, 28, 144), (7, 10, 60, 80), (10, 4, 84, 32)];
        var (column, columns, top, rows) = places[depth];
        var at = firstByte + random() * 2;
        Span<byte> points = stackalloc byte[CellSize];
        for (var row = 0; row < rows; row++)
            for (var i = 0; i < columns; i++)
            {
                Ultima4AmigaScreen.Noise(points, screen.TileByte(at++), Ultima4AmigaScreen.FieldColours[kind & 3]);
                for (var x = 0; x < CellSize; x++)
                    screen[(column + i) * CellSize + x, top + row] = points[x];
            }
    }

    private int At(int column, int depth) => art.DungeonLines[column + depth];

    /// <summary>A hole with a ladder, whose rungs are seen when looking east or west (49a9c, 49b6e).</summary>
    private void DrawLadder(int depth, bool up)
    {
        const int middle = 0x53, topEnd = 0x5E, bottomStart = 0x60;
        DrawHole(depth, up);
        var (from, to) = up ? (At(CeilingNear, depth), topEnd) : (bottomStart, At(FloorNear, depth));
        // The session counts from west, so that odd directions are north and south.
        if ((sight.Facing & 1) != 0)
        {
            Upright(middle, from, to);
            Upright(middle + 1, from, to);
            return;
        }
        var (left, right) = (At(RailLeft, depth), At(RailRight, depth));
        foreach (var x in (ReadOnlySpan<int>)[left, left + 1, right, right - 1])
            Upright(x, from, to);
        for (var rung = 0; rung < Rungs; rung++)
        {
            var y = At((up ? RungsUp : RungsDown) + rung * Depths, depth);
            Line(left, y, right, y);
        }
    }

    private void DrawHole(int depth, bool ceiling)
    {
        pen = White;
        var (near, far) = ceiling ? (At(CeilingNear, depth), At(CeilingFar, depth)) : (At(FloorNear, depth), At(FloorFar, depth));
        var (left, leftFar, right, rightFar) = (At(HoleLeft, depth), At(HoleLeftFar, depth), At(HoleRight, depth), At(HoleRightFar, depth));
        Line(left, near, leftFar, far);
        Line(left + 1, near, leftFar + 1, far);
        Line(rightFar, far, leftFar + 1, far);
        Line(rightFar, far, right, near);
        Line(rightFar - 1, far, right - 1, near);
        Line(left, near, right - 1, near);
    }

    private void Point(int x, int y) => screen[LinesLeft + x, LinesTop + y] = pen;

    private void Upright(int x, int from, int to)
    {
        Point(x, from);
        for (var y = from + 1; y <= to; y++)
            Point(x, y);
    }

    /// <summary>A line of points, both ends included (49e40).</summary>
    private void Line(int x, int y, int toX, int toY)
    {
        var (stepX, stepY) = (toX < x ? -1 : 1, toY < y ? -1 : 1);
        var (wide, high) = (Math.Abs(toX - x), Math.Abs(toY - y));
        var isWide = wide >= high;
        var (longer, shorter) = isWide ? (wide, high) : (high, wide);
        var rest = longer / 2;
        Point(x, y);
        for (var left = longer; left > 0; left--)
        {
            rest += shorter;
            var aside = rest >= longer;
            if (aside)
                rest -= longer;
            if (isWide || aside)
                x += stepX;
            if (!isWide || aside)
                y += stepY;
            Point(x, y);
        }
    }
}
