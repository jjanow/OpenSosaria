using OpenSosaria.Core;
using SkiaSharp;

namespace OpenSosaria.Client;

internal static class DungeonView
{
    internal enum Terrain { Floor, Wall, Trap, Passage, Door, Chest, DownLadder = 7, UpLadder, Hole }

    internal static Terrain TerrainAtPlayer(AkalabethDungeon dungeon)
    {
        var (x, y) = dungeon.Position;
        var tile = dungeon[x, y];
        return tile < 10 ? (Terrain)tile : Terrain.Floor;
    }

    internal static void Draw(SKCanvas canvas, SKRect bounds, AkalabethDungeon dungeon, SKPaint fill, SKPaint stroke)
    {
        var (x, y) = dungeon.Position;
        var (dx, dy) = dungeon.Facing;
        short Tile(int distance, int side)
        {
            var tileX = x + distance * dx - side * dy;
            var tileY = y + distance * dy + side * dx;
            return (uint)tileX < AkalabethDungeon.Size && (uint)tileY < AkalabethDungeon.Size
                ? dungeon[tileX, tileY] : (short)Terrain.Wall;
        }

        var end = 1;
        while (!IsWall((Terrain)(Tile(end, 0) % 10)))
            end++;

        var horizon = bounds.MidY - 13;
        SKPoint Project(float side, float height, float depth)
        {
            var scale = 155f / depth;
            return new(bounds.MidX + side * scale, horizon - height * scale);
        }

        canvas.Save();
        canvas.ClipRect(bounds);
        fill.Color = new(27, 40, 52);
        canvas.DrawRect(bounds, fill);
        fill.Color = new(38, 49, 61);
        canvas.DrawRect(bounds.Left, horizon, bounds.Width, bounds.Bottom - horizon, fill);

        for (var distance = end - 1; distance >= 0; distance--)
        {
            var near = distance + 0.65f;
            var far = near + 1;
            var nearLeft = Project(-0.5f, 0.5f, near);
            var farLeft = Project(-0.5f, 0.5f, far);
            var nearRight = Project(0.5f, 0.5f, near);
            var farRight = Project(0.5f, 0.5f, far);
            var floorNearLeft = Project(-0.5f, -0.5f, near);
            var floorFarLeft = Project(-0.5f, -0.5f, far);
            var floorNearRight = Project(0.5f, -0.5f, near);
            var floorFarRight = Project(0.5f, -0.5f, far);

            if (distance == end - 1)
            {
                fill.Color = new(69, 90, 106);
                canvas.DrawRect(new SKRect(farLeft.X, farLeft.Y, floorFarRight.X, floorFarRight.Y), fill);
                if (Tile(end, 0) % 10 == (int)Terrain.Door)
                {
                    var doorTop = Project(-0.28f, 0.31f, far);
                    var doorBottom = Project(0.28f, -0.5f, far);
                    fill.Color = new(140, 107, 69);
                    canvas.DrawRect(new SKRect(doorTop.X, doorTop.Y, doorBottom.X, doorBottom.Y), fill);
                }
            }

            DrawSide(-1, nearLeft, farLeft, floorFarLeft, floorNearLeft, new(49, 71, 88));
            DrawSide(1, nearRight, farRight, floorFarRight, floorNearRight, new(57, 80, 97));

            void DrawSide(int side, SKPoint a, SKPoint b, SKPoint c, SKPoint d, SKColor color)
            {
                var terrain = (Terrain)(Tile(distance, side) % 10);
                if (!IsWall(terrain))
                    return;

                DrawQuad(canvas, fill, a, b, c, d, color);
                if (terrain == Terrain.Door)
                {
                    var edge = side * 0.5f;
                    DrawQuad(canvas, fill, Project(edge, 0.31f, near + 0.22f), Project(edge, 0.31f, far - 0.22f),
                        Project(edge, -0.5f, far - 0.22f), Project(edge, -0.5f, near + 0.22f), new(140, 107, 69));
                }
            }

            stroke.Color = new(105, 130, 148);
            canvas.DrawLine(floorFarLeft, floorFarRight, stroke);
            var tile = Tile(distance, 0);
            var center = near + 0.38f;
            var marker = Project(0, -0.37f, center);
            var radius = 21 / center;
            switch ((Terrain)(tile % 10))
            {
                case Terrain.UpLadder:
                case Terrain.DownLadder:
                    stroke.Color = new(120, 211, 203);
                    var direction = tile % 10 == (int)Terrain.UpLadder ? -1 : 1;
                    var point = marker.Y + direction * radius * 0.55f;
                    var baseY = marker.Y - direction * radius * 0.55f;
                    canvas.DrawLine(marker.X - radius, baseY, marker.X, point, stroke);
                    canvas.DrawLine(marker.X, point, marker.X + radius, baseY, stroke);
                    break;
                case Terrain.Hole:
                    fill.Color = new(10, 15, 24);
                    canvas.DrawOval(marker.X, marker.Y, radius, radius / 2, fill);
                    break;
                case Terrain.Chest:
                    fill.Color = new(227, 177, 99);
                    canvas.DrawRect(marker.X - radius, marker.Y - radius / 2, radius * 2, radius, fill);
                    break;
            }

            if (tile >= 10)
            {
                var occupant = Project(0, 0, center);
                DrawQuad(canvas, fill, new(occupant.X, occupant.Y - radius), new(occupant.X + radius, occupant.Y),
                    new(occupant.X, occupant.Y + radius), new(occupant.X - radius, occupant.Y), new(231, 126, 116));
            }
        }

        canvas.Restore();
    }

    private static bool IsWall(Terrain tile) => tile is Terrain.Wall or Terrain.Passage or Terrain.Door;

    private static void DrawQuad(SKCanvas canvas, SKPaint fill, SKPoint a, SKPoint b, SKPoint c, SKPoint d, SKColor color)
    {
        using var path = new SKPath();
        path.AddPoly([a, b, c, d]);
        fill.Color = color;
        canvas.DrawPath(path, fill);
    }
}
