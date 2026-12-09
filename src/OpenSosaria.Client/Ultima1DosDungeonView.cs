using OpenSosaria.Core;
using OpenSosaria.Data;
using static OpenSosaria.Core.Ultima1DungeonFloor;

namespace OpenSosaria.Client;

/// <summary>
/// Composes the DOS dungeon view as EGA colour indices, following <c>docs/re/ultima1/dos-dungeon-view.md</c>.
/// </summary>
internal sealed class Ultima1DosDungeonView
{
    internal const int Width = 304;
    internal const int Height = 144;
    internal const byte LineColour = 15;
    internal const byte FieldColour = 12;
    private const byte Background = 0;

    // Screen coordinates of the view's top-left corner and of the picture centre line.
    private const int Left = 8;
    private const int Top = 8;
    private const int PictureCentre = 160;
    private const int NearLeft = 16;
    private const int NearRight = 303;
    private const int NearBottom = 151;
    private const int NearInset = 8;
    private const int MaximumSight = 5;
    private const int CreatureReach = 4;
    private const int DoorwayReach = 4;
    private const int FarthestPictureRow = 4;
    private const int FarthestPictureShift = 5;

    private const int GelatinousCube = 9;
    private const int Mimic = 11;
    private const int InvisibleSeeker = 20;
    private const int CoffinPicture = 25;
    private const int ChestPicture = 11;
    private const int CeilingHatch = 26;
    private const int FloorHatch = 27;
    private const int LadderFaceOn = 28;
    private const int LadderEdgeOn = 29;

    private readonly Ultima1DosDungeonArt art;
    private readonly byte[] pixels = new byte[Width * Height];
    private readonly List<int> names = [];
    private Func<(int X, int Y), Ultima1DungeonCell> read = _ => default;
    private (int X, int Y) penPosition;
    private bool facingNorthSouth;

    internal Ultima1DosDungeonView(Ultima1DosDungeonArt art) => this.art = art;

    /// <summary>The composed view, one EGA colour index per pixel, row first.</summary>
    internal ReadOnlySpan<byte> Pixels => pixels;

    /// <summary>
    /// The names the original prints while drawing, far to near: creature types, or -1 for "Coffin" and
    /// -2 for "Chest".
    /// </summary>
    internal IReadOnlyList<int> Names => names;

    internal const int CoffinName = -1;
    internal const int ChestName = -2;

    internal void Compose(Func<(int X, int Y), Ultima1DungeonCell> cells, (int X, int Y) position, OverworldAction facing)
    {
        read = cells;
        names.Clear();
        Array.Fill(pixels, Background);
        var (dx, dy) = facing switch
        {
            OverworldAction.North => (0, -1),
            OverworldAction.South => (0, 1),
            OverworldAction.West => (-1, 0),
            _ => (1, 0)
        };
        facingNorthSouth = dx == 0;
        var (leftX, leftY) = (dy, -dx);
        var (rightX, rightY) = (-dy, dx);
        (int X, int Y) At(int distance, int sideX = 0, int sideY = 0) =>
            (position.X + distance * dx + sideX, position.Y + distance * dy + sideY);

        var own = read(position).Geometry;
        if (own is Wall or ConcealedDoor)
        {
            FrontWall(0);
            return;
        }

        var inDoorway = own == Doorway;
        var sight = 1;
        while (!StopsSight(read(At(sight))))
            sight++;
        sight = Math.Min(sight, MaximumSight);

        if (inDoorway && read(At(1)).Geometry is Wall or ConcealedDoor or Doorway)
        {
            FrontWall(0);
            DoorwayFixture();
            return;
        }
        if (inDoorway)
            DrawDoorway(0);

        bool? farLeftSolid = null, farRightSolid = null, previousLeft = null, previousRight = null;
        for (var k = sight; k >= 1; k--)
        {
            if (!inDoorway || k > 1)
            {
                var left = read(At(k - 1, leftX, leftY)).Geometry;
                var right = read(At(k - 1, rightX, rightY)).Geometry;
                Side(k, left, mirror: false);
                Side(k, right, mirror: true);
                var leftSolid = IsSolid(left);
                var rightSolid = IsSolid(right);
                if (k == sight)
                {
                    farLeftSolid = leftSolid;
                    farRightSolid = rightSolid;
                }
                else
                {
                    if (previousLeft != leftSolid)
                        Upright(k, mirror: false);
                    if (previousRight != rightSolid)
                        Upright(k, mirror: true);
                }
                previousLeft = leftSolid;
                previousRight = rightSolid;
            }
            Contents(k, read(At(k)));
        }
        if (!inDoorway)
            Contents(0, read(position));

        var far = read(At(sight));
        if (!IsVisibleCreature(far.CreatureIndex) || far.Geometry == Doorway || sight > CreatureReach)
        {
            if (farLeftSolid == true)
                Upright(sight, mirror: false);
            if (farRightSolid == true)
                Upright(sight, mirror: true);
        }
        else
        {
            var left = read(At(sight, leftX, leftY)).Geometry;
            var right = read(At(sight, rightX, rightY)).Geometry;
            Side(sight + 1, left, mirror: false);
            Side(sight + 1, right, mirror: true);
            if (!IsSolid(left))
                Upright(sight, mirror: false);
            if (!IsSolid(right))
                Upright(sight, mirror: true);
        }
        if (inDoorway)
            DoorwayFixture();

        void DoorwayFixture() => Fixture(1, read(position).Fixture);
    }

    private static bool IsVisibleCreature(short creature) =>
        creature != NoCreature && creature is not (GelatinousCube or Mimic or InvisibleSeeker);

    private static bool StopsSight(Ultima1DungeonCell cell) =>
        cell.Geometry is Wall or ConcealedDoor or Doorway || IsVisibleCreature(cell.CreatureIndex);

    private static bool IsSolid(ushort geometry) => geometry is not (Open or DownLadder or UpLadder or ForceField);

    private void Contents(int distance, Ultima1DungeonCell cell)
    {
        if (cell.CreatureIndex == NoCreature)
        {
            switch (cell.Geometry)
            {
                case Wall or ConcealedDoor:
                    FrontWall(distance);
                    break;
                case Doorway:
                    DrawDoorway(distance);
                    break;
                // An empty ladder cell five steps away is left out; a ladder under a creature is not.
                case DownLadder or UpLadder when distance + 1 <= MaximumSight:
                    Picture(cell.Geometry == DownLadder ? FloorHatch : CeilingHatch, distance + 1);
                    Picture(facingNorthSouth ? LadderFaceOn : LadderEdgeOn, distance + 1);
                    break;
                case ForceField:
                    DrawForceField(distance);
                    break;
            }
        }
        else
        {
            if (cell.Geometry is Wall or ConcealedDoor or Doorway)
                FrontWall(distance);
            if (cell.Geometry == DownLadder)
                Picture(FloorHatch, distance + 1);
            if (cell.Geometry == UpLadder)
                Picture(CeilingHatch, distance + 1);
            if (distance <= CreatureReach)
            {
                names.Add(cell.CreatureIndex);
                if (cell.CreatureIndex == GelatinousCube)
                {
                    FrontWall(distance);
                    Upright(distance, mirror: false);
                    Upright(distance, mirror: true);
                }
                else
                    Picture(cell.CreatureIndex, distance);
            }
        }
        Fixture(distance + 1, cell.Fixture);
    }

    private void Fixture(int distance, ushort fixture)
    {
        if (fixture == Coffin)
        {
            names.Add(CoffinName);
            Picture(CoffinPicture, distance);
        }
        else if (fixture == Chest)
        {
            names.Add(ChestName);
            Picture(ChestPicture, distance);
        }
    }

    private int L(int depth) => NearLeft + art.ColumnInsets[depth];
    private int R(int depth) => NearRight - art.ColumnInsets[depth];
    private int T(int depth) => Top + art.RowInsets[depth];
    private int B(int depth) => NearBottom - art.RowInsets[depth];

    // Mirrors a left-hand x onto the right-hand side.
    private static int Mirror(int x, bool mirror) => mirror ? NearLeft + NearRight - x : x;

    private void FrontWall(int depth)
    {
        if (depth > MaximumSight)
            return;
        var inset = depth == 0 ? NearInset : 0;
        Line(L(depth) + inset, T(depth) + inset, R(depth) - inset, T(depth) + inset);
        Line(L(depth) + inset, B(depth) - inset, R(depth) - inset, B(depth) - inset);
    }

    private void Upright(int depth, bool mirror)
    {
        if (depth > MaximumSight)
            return;
        var x = mirror ? R(depth) : L(depth);
        Line(x, T(depth), x, B(depth));
    }

    private void Side(int depth, ushort geometry, bool mirror)
    {
        if (depth > MaximumSight)
            return;
        if (geometry is Wall or ConcealedDoor or Doorway)
        {
            Line(Mirror(L(depth - 1), mirror), T(depth - 1), Mirror(L(depth), mirror), T(depth));
            Line(Mirror(L(depth - 1), mirror), B(depth - 1), Mirror(L(depth), mirror), B(depth));
            if (geometry == Doorway)
                SideDoor(depth, mirror);
        }
        else
        {
            Line(Mirror(L(depth - 1), mirror), T(depth), Mirror(L(depth), mirror), T(depth));
            Line(Mirror(L(depth - 1), mirror), B(depth), Mirror(L(depth), mirror), B(depth));
        }
    }

    private void SideDoor(int depth, bool mirror)
    {
        var near = art.ColumnInsets[depth - 1];
        var width = Math.Abs((near - art.ColumnInsets[depth]) / 9);
        var height = Math.Abs((art.RowInsets[depth - 1] - art.RowInsets[depth]) / 5);
        var hinge = Mirror(NearLeft + near + 2 * width, mirror);
        var edge = Mirror(NearLeft + near + 6 * width, mirror);
        Line(hinge, NearBottom - 1 - art.RowInsets[depth - 1] - height, hinge, T(depth) - height);
        LineTo(edge, T(depth) + height);
        LineTo(edge, B(depth) + 2 * height - (depth == 1 ? 2 : 0));
    }

    private void DrawDoorway(int depth)
    {
        if (depth > DoorwayReach)
            return;
        FrontWall(depth);
        var inset = depth == 0 ? NearInset : 0;
        var floor = B(depth) - inset;
        Line(R(depth + 1), floor, L(depth + 1), floor, depth == 0 ? Background : LineColour);
        LineTo(L(depth + 1), T(depth + 1));
        LineTo(R(depth + 1), T(depth + 1));
        LineTo(R(depth + 1), floor);
    }

    private void DrawForceField(int depth)
    {
        if (depth > MaximumSight)
            return;
        var spacing = Math.Abs((T(depth) - B(depth)) / 4);
        for (var j = 1; j <= 3; j++)
        {
            var y = T(depth) + j * spacing + depth / 2;
            Line(L(depth), y, R(depth), y, FieldColour);
        }
    }

    private void Picture(int index, int distance)
    {
        var row = (uint)(distance - 1) > FarthestPictureRow ? FarthestPictureRow : distance - 1;
        var shift = row == FarthestPictureRow ? FarthestPictureShift : row;
        var baseline = art.Baselines[row];
        foreach (var stroke in art.Pictures[index])
        {
            var x = PictureCentre + (stroke.X >> shift);
            var y = baseline + (stroke.Y >> shift);
            if (stroke.Move)
            {
                penPosition = (x, y);
                Plot(x, y, LineColour);
            }
            else
                LineTo(x, y);
        }
    }

    private void LineTo(int x, int y) => Line(penPosition.X, penPosition.Y, x, y);

    private void Line(int x1, int y1, int x2, int y2, byte colour = LineColour)
    {
        penPosition = (x2, y2);
        var stepX = x2 < x1 ? -1 : 1;
        var stepY = y2 < y1 ? -1 : 1;
        var lengthX = Math.Abs(x2 - x1);
        var lengthY = Math.Abs(y2 - y1);
        var xMajor = lengthX >= lengthY;
        var major = xMajor ? lengthX : lengthY;
        var minor = xMajor ? lengthY : lengthX;
        var error = 2 * minor - major;
        int x = x1, y = y1;
        for (var count = major + 1; count > 0; count--)
        {
            Plot(x, y, colour);
            if (error < 0)
            {
                if (xMajor)
                    x += stepX;
                else
                    y += stepY;
                error += 2 * minor;
            }
            else
            {
                x += stepX;
                y += stepY;
                error += 2 * minor - 2 * major;
            }
        }
    }

    private void Plot(int x, int y, byte colour)
    {
        x -= Left;
        y -= Top;
        if ((uint)x < Width && (uint)y < Height)
            pixels[y * Width + x] = colour;
    }
}
