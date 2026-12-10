using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima1IigsDungeon;

namespace OpenSosaria.Client;

/// <summary>What the Vitesse view sees in one dungeon cell: its cell code and creature type (-1 for none).</summary>
internal readonly record struct Ultima1IigsDungeonCell(int Code, int Creature);

/// <summary>
/// Draws the Vitesse dungeon view into a 320x200 buffer of palette indices, following the drawing rules in
/// docs/re/ultima1/iigs-presentation.md ("Dungeon view"): corridor lines near to far, then the creature, chest
/// or coffin pictures over them. Headless, so tests can check it pixel by pixel.
/// </summary>
internal sealed class Ultima1IigsDungeonView
{
    private const int NoCreature = -1;
    private const int MaximumDistance = 10;
    private const int LadderRungs = 4;
    private const int FieldBars = 3;

    private readonly byte[] screen;
    private readonly Func<int, int, Ultima1IigsDungeonCell> read;
    private readonly Ultima1IigsDungeonRows rows;
    private readonly IReadOnlyList<IReadOnlyList<Ultima1IigsDungeonFrame>>? pictures;
    private int penX, penY;
    private byte colour = LineColour;

    private Ultima1IigsDungeonView(byte[] screen, Func<int, int, Ultima1IigsDungeonCell> read,
        Ultima1IigsDungeonRows rows, IReadOnlyList<IReadOnlyList<Ultima1IigsDungeonFrame>>? pictures)
    {
        this.screen = screen;
        this.read = read;
        this.rows = rows;
        this.pictures = pictures;
    }

    /// <summary>The picture whose palette the screen shows afterwards, or -1 for the dungeon palette.</summary>
    internal int Palette { get; private set; } = -1;

    /// <summary>
    /// The side codes of the view's last step. The next turn's view uses them as the previous codes of its first
    /// step, as the original's do (iigs-presentation.md, "View order").
    /// </summary>
    internal (int Left, int Right) LastSides { get; private set; }

    /// <summary>
    /// Draws the view from <paramref name="x"/>, <paramref name="y"/> facing (<paramref name="dx"/>,
    /// <paramref name="dy"/>) into <paramref name="screen"/>, which the caller has cleared, using the
    /// imported feature <paramref name="rows"/>.
    /// </summary>
    internal static Ultima1IigsDungeonView Draw(byte[] screen, Func<int, int, Ultima1IigsDungeonCell> read,
        int x, int y, int dx, int dy, Ultima1IigsDungeonRows rows,
        IReadOnlyList<IReadOnlyList<Ultima1IigsDungeonFrame>>? pictures, (int Left, int Right) carried = default)
    {
        if (screen.Length != ScreenWidth * ScreenHeight)
            throw new ArgumentException("The view draws into a full 320x200 screen.", nameof(screen));
        var view = new Ultima1IigsDungeonView(screen, read, rows, pictures);
        view.LastSides = carried;
        view.DrawCorridor(x, y, dx, dy);
        return view;
    }

    private void DrawCorridor(int x, int y, int dx, int dy)
    {
        var (leftX, leftY, rightX, rightY) = (dy, -dx, -dy, dx);
        Ultima1IigsDungeonCell At(int distance, int sideX = 0, int sideY = 0) =>
            read(x + dx * distance + sideX, y + dy * distance + sideY);

        // Standing in a doorway that faces a wall shows only the ceiling and floor edges.
        if (IsWallFace(At(0).Code) && At(1).Code == Wall)
        {
            Move(0, ViewBottom);
            Line(ViewRight, ViewBottom);
            Move(0, 0);
            Line(ViewRight, 0);
            return;
        }

        // The first step's previous codes are the last step's codes of the previous turn's view (0580b, drawn
        // once per turn); they matter only for the frame of a doorway in the player's own cell.
        var (left, right) = LastSides;
        for (var d = 0; d <= MaximumDistance; d++)
        {
            var (previousLeft, previousRight) = (left, right);
            var cell = At(d);
            left = At(d, leftX, leftY).Code;
            right = At(d, rightX, rightY).Code;
            LastSides = (left, right);
            var code = cell.Code;
            var creature = cell.Creature;
            var hidden = creature is NoCreature or InvisibleSeeker;
            var seeThrough = hidden || creature == Mimic;

            if (IsWallFace(code))
                FrontWall(d, code, previousLeft, previousRight);

            var stop = false;
            if (code == Wall || (code == SecretDoor && d != 0))
                stop = true;
            else if (code is Door or SecretDoor)
            {
                if (seeThrough)
                    DoorFrame(d);
                stop = d != 0;
            }
            else
            {
                if (code == Coffin && hidden)
                    Picture(CoffinSprite, ContainerSize(d));
                if (code == ForceField)
                    Field(d);
                if (IsWallFace(left))
                    SideWall(d, WallLeft);
                if (IsWallFace(right))
                    SideWall(d, WallRight);
                if (left == Door)
                    SideDoor(d, rows.DoorNear, rows.DoorFar);
                if (right == Door)
                    SideDoor(d, rows.DoorNearRight, rows.DoorFarRight);
                if (!IsWallFace(left))
                    SideOpening(d, WallLeft, IsWallFace(At(d + 1).Code));
                if (!IsWallFace(right))
                    SideOpening(d, WallRight, IsWallFace(At(d + 1).Code));
                if (code is LadderDown or Hole)
                    FloorHole(d, y => y);
                if (code == LadderUp)
                    FloorHole(d, Flip);
                if (code is LadderDown or LadderUp && seeThrough)
                    Ladder(d, dy == 0);
                if (code == Chest && hidden)
                    Picture(ChestSprite, ContainerSize(d));
            }

            if (creature != NoCreature && creature != InvisibleSeeker)
            {
                Picture(creature, CreatureSize(d));
                if (creature != Mimic)
                    return;
            }
            if (stop)
                return;
        }
    }

    private void FrontWall(int d, int code, int previousLeft, int previousRight)
    {
        Move(WallLeft(d), WallTop(d));
        Line(WallRight(d), WallTop(d));
        Move(WallRight(d), WallBottom(d));
        Line(WallRight(d + 1), WallBottom(d));
        Move(WallLeft(d), WallBottom(d));
        Line(WallLeft(d + 1), WallBottom(d));
        if (code != Door || d != 0)
            Line(WallRight(d + 1), WallBottom(d));
        if (IsWallFace(previousLeft))
        {
            Move(WallLeft(d), WallBottom(d));
            Line(WallLeft(d), WallTop(d));
        }
        if (IsWallFace(previousRight))
        {
            Move(WallRight(d), WallTop(d));
            Line(WallRight(d), WallBottom(d));
        }
    }

    private void DoorFrame(int d)
    {
        Move(WallLeft(d + 1), WallBottom(d));
        Line(WallLeft(d + 1), WallTop(d + 1));
        Line(WallRight(d + 1), WallTop(d + 1));
        Line(WallRight(d + 1), WallBottom(d));
    }

    private void SideWall(int d, Func<int, int> side)
    {
        Move(side(d), WallTop(d));
        Line(side(d + 1), WallTop(d + 1));
        Move(side(d + 1), WallBottom(d + 1));
        Line(side(d), WallBottom(d));
    }

    private void SideOpening(int d, Func<int, int> side, bool wallAhead)
    {
        if (d != 0)
        {
            Move(side(d), WallTop(d));
            Line(side(d), WallBottom(d));
        }
        Move(side(d), WallTop(d + 1));
        Line(side(d + 1), WallTop(d + 1));
        if (!wallAhead)
            Line(side(d + 1), WallBottom(d + 1));
        Move(side(d + 1), WallBottom(d + 1));
        Line(side(d), WallBottom(d + 1));
    }

    private void SideDoor(int d, Func<int, int> near, Func<int, int> far)
    {
        Move(near(d), rows.NearFloor(d));
        Line(near(d), WallTop(d + 1));
        Line(far(d), rows.DoorTop(d));
        Line(far(d), rows.FarFloor(d));
    }

    private void FloorHole(int d, Func<int, int> level)
    {
        Move(rows.Inset(d), level(rows.NearFloor(d)));
        Line(rows.DoorFar(d + 1), level(rows.FarFloor(d)));
        Line(rows.DoorFarRight(d + 1), level(rows.FarFloor(d)));
        Line(rows.InsetRight(d), level(rows.NearFloor(d)));
        Line(rows.Inset(d), level(rows.NearFloor(d)));
    }

    // Facing east or west the ladder is seen edge on, as one upright at the centre.
    private void Ladder(int d, bool edgeOn)
    {
        if (edgeOn)
        {
            Move(ViewCentre, rows.NearFloor(d));
            Line(ViewCentre, Flip(rows.NearFloor(d)));
            return;
        }

        int left = rows.DoorFar(d + 2), right = rows.DoorFarRight(d + 2);
        Move(left, rows.NearFloor(d));
        Line(left, Flip(rows.NearFloor(d)));
        Move(right, rows.NearFloor(d));
        Line(right, Flip(rows.NearFloor(d)));
        var rung = (Step(d) >> 2) + WallTop(d);
        for (var i = 0; i < LadderRungs; i++)
        {
            rung += (Step(d) >> 1) + Step(d);
            Move(left, rung);
            Line(right, rung);
        }
    }

    private void Field(int d)
    {
        colour = ForceFieldColour;
        var bar = rows.DoorTop(d) - (Step(d) >> 2);
        for (var i = 0; i < FieldBars; i++)
        {
            bar += Step(d);
            Move(rows.DoorNear(d), bar);
            Line(rows.DoorNearRight(d), bar);
        }
        colour = LineColour;
    }

    private void Picture(int sprite, int size)
    {
        if (pictures is null)
            return;
        var frame = pictures[sprite][size];
        var pixels = frame.Pixels.Span;
        for (var row = 0; row < frame.Height; row++)
        for (var column = 0; column < frame.Width; column++)
        {
            var pixel = pixels[row * frame.Width + column];
            if (pixel != Untouched)
                screen[(frame.Y + row) * ScreenWidth + frame.X + column] = pixel;
        }
        Palette = sprite;
    }

    private void Move(int x, int y) => (penX, penY) = (x, y);

    // The original's stepping: plot the start, then walk the longer axis one pixel at a time, carrying a
    // remainder that starts at half the longer length and steps the shorter axis whenever it reaches that length.
    private void Line(int x, int y)
    {
        Plot(penX, penY);
        if (x == penX && y == penY)
            return;
        var stepX = x < penX ? -1 : 1;
        var stepY = y < penY ? -1 : 1;
        var spanX = Math.Abs(x - penX);
        var spanY = Math.Abs(y - penY);
        if (spanY >= spanX)
        {
            var remainder = spanY >> 1;
            for (var i = 0; i < spanY; i++)
            {
                remainder += spanX;
                if (remainder >= spanY)
                {
                    remainder -= spanY;
                    penX += stepX;
                }
                penY += stepY;
                Plot(penX, penY);
            }
        }
        else
        {
            var remainder = spanX >> 1;
            for (var i = 0; i < spanX; i++)
            {
                remainder += spanY;
                if (remainder >= spanX)
                {
                    remainder -= spanX;
                    penY += stepY;
                }
                penX += stepX;
                Plot(penX, penY);
            }
        }
    }

    private void Plot(int x, int y)
    {
        var (column, row) = (x + ViewLeft, y + ViewTop);
        if (column is >= 0 and < ScreenWidth && row is >= 0 and < ScreenHeight)
            screen[row * ScreenWidth + column] = colour;
    }
}
