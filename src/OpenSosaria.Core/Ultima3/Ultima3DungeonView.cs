namespace OpenSosaria.Core;

/// <summary>The kinds of mark that make up a dungeon view.</summary>
public enum Ultima3DungeonShapeKind
{
    /// <summary>A column of pixels in colour 3, from the first row up to but not including the last.</summary>
    Column,
    /// <summary>The same column in colour 0, for a door the party stands in.</summary>
    Opening,
    /// <summary>A line in colour 3. The original leaves out its first pixel.</summary>
    Line
}

/// <summary>One mark of the view, in pixels of the 320 by 200 screen.</summary>
public readonly record struct Ultima3DungeonShape(Ultima3DungeonShapeKind Kind, int X1, int Y1, int X2, int Y2);

/// <summary>
/// What a lit party sees in a dungeon, as marks to be drawn in order over a black view. See
/// docs/re/ultima3/dungeon-view.md.
/// </summary>
public sealed record Ultima3DungeonView(IReadOnlyList<Ultima3DungeonShape> Shapes)
{
    /// <summary>Sets every pixel in the original's order: true for colour 3, false for colour 0.</summary>
    public void Paint(Action<int, int, bool> set)
    {
        foreach (var shape in Shapes)
        {
            if (shape.Kind == Ultima3DungeonShapeKind.Line)
                PaintLine(shape, set);
            else
                for (var y = shape.Y1; y < shape.Y2; y++)
                    set(shape.X1, y, shape.Kind == Ultima3DungeonShapeKind.Column);
        }
    }

    private static void PaintLine(Ultima3DungeonShape line, Action<int, int, bool> set)
    {
        var (across, down) = (Math.Abs(line.X2 - line.X1), Math.Abs(line.Y2 - line.Y1));
        var (stepX, stepY) = (Math.Sign(line.X2 - line.X1), Math.Sign(line.Y2 - line.Y1));
        var (longer, shorter) = across >= down ? (across, down) : (down, across);
        var (x, y, sum) = (line.X1, line.Y1, longer / 2);
        for (var i = 0; i < longer; i++)
        {
            sum += shorter;
            var both = sum >= longer;
            if (both)
                sum -= longer;
            if (across >= down || both)
                x += stepX;
            if (across < down || both)
                y += stepY;
            set(x, y, true);
        }
    }
}

/// <summary>The dungeon view is drawn again. The view is null in the dark, when only black is left.</summary>
public sealed record Ultima3DungeonViewEvent(Ultima3DungeonView? View) : Ultima3Event;
/// <summary>The level (0 to 7) and the facing (0 north, 1 east, 2 south, 3 west) are written in the frame.</summary>
public sealed record Ultima3DungeonHeaderEvent(int Level, int Facing) : Ultima3Event;
/// <summary>The geometry of the dungeon view, from the tables of DUNGEON.DAT.</summary>
internal sealed class Ultima3DungeonArt
{
    internal const int Length = 1866;
    /// <summary>Cells the view can show, nearest first. The last 11 have no ladders or chests.</summary>
    private const int CellCount = 32, FurnishedCells = 21;
    private const int RightStart = 7, AheadStart = RightStart + CellCount, LadderStart = AheadStart + CellCount,
        LadderLength = 8, ChestStart = 0xF3, ChestLength = 4, WallStart = ChestStart + FurnishedCells * ChestLength,
        WallLength = 8;
    /// <summary>The view's corner on the screen, and the row a ladder's rails end on.</summary>
    private const int Origin = 32, Horizon = 64, Bottom = 127;
    private const byte Wall = 0x80, Door = 0xC0, LadderUp = 0x10, LadderDown = 0x20, Chest = 0x40;
    /// <summary>A door's shape has its own entries after the walls. The first is the door the party stands in.</summary>
    private const int DoorShapes = CellCount;

    /// <summary>
    /// The rows of cells, each looked along until something blocks it. A party in a door sees no side passages, so
    /// the two groups to its sides are left out.
    /// </summary>
    private static readonly byte[][] sides = [[1, 3, 6, 10, 15, 21], [2, 5, 9, 14, 20, 27]];
    private static readonly byte[][] ahead =
    [
        [4], [7, 11, 16, 22], [8, 13, 19, 26],
        [12], [17, 23, 28], [18, 25, 31],
        [24], [29], [30]
    ];

    private readonly byte[] data;

    internal Ultima3DungeonArt(ReadOnlySpan<byte> file)
    {
        if (file.Length != Length)
            throw new ArgumentException($"The dungeon drawing file has {Length} bytes.", nameof(file));
        data = file.ToArray();
    }

    internal Ultima3DungeonView View(Ultima3Dungeon dungeon, int level, int x, int y, int facing)
    {
        var shapes = new List<Ultima3DungeonShape>();
        var here = Look(0);
        if (here == Sight.Blocked)
            return new(shapes);
        if (here == Sight.Open)
            foreach (var row in sides)
                LookAlong(row);
        // Straight ahead, a wall or a door hides all that is behind it.
        for (var i = 0; i < 9; i += 3)
        {
            if (Look(ahead[i][0]) != Sight.Open)
                break;
            if (i < 6)
            {
                LookAlong(ahead[i + 1]);
                LookAlong(ahead[i + 2]);
            }
            else
            {
                Look(ahead[i + 1][0]);
                Look(ahead[i + 2][0]);
            }
        }
        return new(shapes);

        void LookAlong(byte[] row)
        {
            foreach (var cell in row)
                if (Look(cell) != Sight.Open)
                    return;
        }

        Sight Look(int cell)
        {
            var (right, down) = ((int)(sbyte)data[RightStart + cell], (int)(sbyte)data[AheadStart + cell]);
            for (var turn = 0; turn < facing; turn++)
                (right, down) = (-down, right);
            var content = dungeon[level, x + right, y + down];
            if (content >= Wall)
            {
                AddWall(shapes, cell, facing);
                if (content < Door)
                    return Sight.Blocked;
                AddWall(shapes, cell + DoorShapes, facing);
                return cell == 0 ? Sight.InDoor : Sight.Blocked;
            }
            if (cell < FurnishedCells)
            {
                if ((content & LadderUp) != 0)
                    AddLadder(shapes, cell, down: false);
                if ((content & LadderDown) != 0)
                    AddLadder(shapes, cell, down: true);
                if ((content & Chest) != 0)
                    AddChest(shapes, cell);
            }
            return Sight.Open;
        }
    }

    private enum Sight { Open, Blocked, InDoor }

    /// <summary>
    /// A wall is a run of columns. Its top falls by one row each time the first counter runs out and its foot rises by
    /// one each time the second does, so that a side wall narrows with distance. A facing east or west starts one
    /// pixel further on, which makes the walls change as the party turns.
    /// </summary>
    private void AddWall(List<Ultima3DungeonShape> shapes, int entry, int facing)
    {
        var row = data.AsSpan(WallStart + entry * WallLength, WallLength);
        var x = row[0] + (facing & 1);
        int top = row[1], foot = row[2];
        var step = (sbyte)row[3];
        int topLeft = row[4], footLeft = row[5];
        var kind = entry == DoorShapes ? Ultima3DungeonShapeKind.Opening : Ultima3DungeonShapeKind.Column;
        for (var columns = (int)row[6]; ; )
        {
            shapes.Add(new(kind, Origin + x, Origin + top, Origin + x, Origin + foot));
            if (--columns == 0)
                return;
            x += step;
            for (var i = step == 1 ? 1 : 2; i > 0; i--)
            {
                if (--topLeft == 0)
                {
                    topLeft = row[4];
                    top++;
                }
                if (--footLeft == 0)
                {
                    footLeft = row[5];
                    foot--;
                }
            }
        }
    }

    /// <summary>A ladder down is the ladder up turned over. Each has two rails, drawn twice, and two rungs.</summary>
    private void AddLadder(List<Ultima3DungeonShape> shapes, int cell, bool down)
    {
        var row = data.AsSpan(LadderStart + cell * LadderLength, LadderLength);
        int left = row[0], right = row[1];
        if (left >= 0x80)
            return;
        AddRail(left, row[2], 1);
        AddRail(right, row[3], -1);
        AddLine(left, Turn(row[4]), right, Turn(row[4]));
        AddLine(left, Turn(row[5]), right, Turn(row[5]));

        void AddRail(int x, byte end, int inward)
        {
            if (end == 0)
                return;
            AddLine(x, Turn(end), x, Horizon);
            AddLine(x + inward, Turn(end), x + inward, Horizon);
        }
        int Turn(byte y) => down ? Bottom - y : y;
        void AddLine(int x1, int y1, int x2, int y2) => shapes.Add(new(Ultima3DungeonShapeKind.Line, Origin + x1,
            Origin + y1, Origin + x2, Origin + y2));
    }

    private void AddChest(List<Ultima3DungeonShape> shapes, int cell)
    {
        var row = data.AsSpan(ChestStart + cell * ChestLength, ChestLength);
        if (row[0] >= 0x80)
            return;
        for (int x = row[0]; x < row[1]; x++)
            shapes.Add(new(Ultima3DungeonShapeKind.Column, Origin + x, Origin + row[2], Origin + x, Origin + row[3]));
    }
}
