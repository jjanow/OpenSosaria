using OpenSosaria.Core;
using SkiaSharp;

namespace OpenSosaria.Client;

internal static class DungeonView
{
    internal enum Terrain { Floor, Wall, Trap, Passage, Door, Chest, DownLadder = 7, UpLadder, Hole }
    internal readonly record struct Encounter(int? Creature);

    internal sealed class Scene(AkalabethDungeon dungeon)
    {
        private readonly short[] tiles = dungeon.Tiles.ToArray();

        internal int Depth { get; } = dungeon.Depth;
        internal (int X, int Y) Position { get; } = dungeon.Position;
        internal (int X, int Y) Facing { get; } = dungeon.Facing;
        internal short this[int x, int y] => tiles[y * AkalabethDungeon.Size + x];
    }

    private static readonly SKColor Structure = new(115, 168, 187);
    private static readonly SKColor Opening = new(73, 112, 131);
    private static readonly SKColor Fixture = new(129, 220, 205);
    private static readonly SKColor Treasure = new(240, 188, 108);
    private static readonly SKColor Occupant = new(240, 147, 134);
    private static readonly SKColor Background = new(18, 29, 39);
    private const int Mimic = 8;

    internal static Scene? AfterInput(AkalabethSurface? surface, Scene? previous) => surface switch
    {
        { Step: AkalabethSurfaceStep.DungeonCommand, Dungeon: { } dungeon } => new(dungeon),
        { Dungeon.Depth: > 0 } => previous,
        _ => null
    };

    internal static Terrain TerrainAtPlayer(AkalabethDungeon dungeon)
    {
        var (x, y) = dungeon.Position;
        var tile = dungeon[x, y];
        return tile < 10 ? (Terrain)tile : Terrain.Floor;
    }

    internal static Encounter? Draw(SKCanvas canvas, SKRect bounds, Scene? scene, SKPaint fill, SKPaint stroke)
    {
        fill.Color = Background;
        canvas.DrawRect(bounds, fill);
        if (scene is null)
            return null;

        var (x, y) = scene.Position;
        var (dx, dy) = scene.Facing;
        short Tile(int distance, int side)
        {
            var tileX = x + distance * dx - side * dy;
            var tileY = y + distance * dy + side * dx;
            return (uint)tileX < AkalabethDungeon.Size && (uint)tileY < AkalabethDungeon.Size
                ? scene[tileX, tileY] : (short)Terrain.Wall;
        }

        var horizon = bounds.MidY;
        SKPoint Project(float side, float height, float depth)
        {
            var scale = 0.62f / depth;
            return new(bounds.MidX + side * (bounds.Width - 12) * scale,
                horizon - height * (bounds.Height - 12) * scale);
        }

        canvas.Save();
        canvas.ClipRect(bounds);

        var end = 1;
        while (!IsWall((Terrain)(Tile(end, 0) % 10)))
            end++;

        Encounter? encounter = null;
        for (var distance = end; distance >= 0; distance--)
        {
            var tile = Tile(distance, 0);
            var terrain = (Terrain)(tile % 10);
            var creature = tile / 10;
            var near = distance + 0.65f;
            var far = near + 1;
            stroke.Color = Structure;
            if (distance == end)
            {
                Outline(Project(-0.5f, 0.5f, near), Project(0.5f, 0.5f, near),
                    Project(0.5f, -0.5f, near), Project(-0.5f, -0.5f, near));
                if (terrain == Terrain.Door)
                {
                    stroke.Color = Treasure;
                    DrawDoor(Project(-0.28f, -0.5f, near), Project(-0.28f, 0.31f, near),
                        Project(0.28f, 0.31f, near), Project(0.28f, -0.5f, near));
                }
            }
            else
            {
                DrawSide(-1, (Terrain)(Tile(distance, -1) % 10), near, far);
                DrawSide(1, (Terrain)(Tile(distance, 1) % 10), near, far);
            }

            var center = near + 0.38f;
            if (terrain is Terrain.UpLadder or Terrain.DownLadder or Terrain.Hole)
            {
                var openingHeight = terrain == Terrain.UpLadder ? 0.5f : -0.5f;
                stroke.Color = Fixture;
                Outline(Project(-0.31f, openingHeight, center), Project(0.31f, openingHeight, center),
                    Project(0.31f, openingHeight, far), Project(-0.31f, openingHeight, far));
                if (terrain != Terrain.Hole)
                    DrawLadder(openingHeight, center);
            }
            if (terrain == Terrain.Chest || creature == Mimic)
            {
                encounter = new(null);
                stroke.Color = Treasure;
                Outline(Project(-0.18f, -0.2f, center), Project(0.18f, -0.2f, center),
                    Project(0.18f, -0.47f, center), Project(-0.18f, -0.47f, center));
                canvas.DrawLine(Project(-0.18f, -0.31f, center), Project(0.18f, -0.31f, center), stroke);
            }
            if (creature > 0 && creature != Mimic)
            {
                encounter = new(creature);
                stroke.Color = Occupant;
                Outline(Project(0, 0.28f, center), Project(0.16f, 0.05f, center),
                    Project(0, -0.18f, center), Project(-0.16f, 0.05f, center));
            }
        }

        canvas.Restore();
        return encounter;

        void DrawSide(int side, Terrain terrain, float near, float far)
        {
            var edge = side * 0.5f;
            var topNear = Project(edge, 0.5f, near);
            var topFar = Project(edge, 0.5f, far);
            var bottomNear = Project(edge, -0.5f, near);
            var bottomFar = Project(edge, -0.5f, far);
            if (IsWall(terrain))
            {
                stroke.Color = Structure;
                canvas.DrawLine(topNear, topFar, stroke);
                canvas.DrawLine(bottomNear, bottomFar, stroke);
                if (terrain == Terrain.Door)
                {
                    stroke.Color = Treasure;
                    DrawDoor(Project(edge, -0.5f, near + 0.23f), Project(edge, 0.31f, near + 0.23f),
                        Project(edge, 0.31f, far - 0.23f), Project(edge, -0.5f, far - 0.23f));
                }
                return;
            }

            stroke.Color = Opening;
            Outline(topNear, topFar, bottomFar, bottomNear);
            canvas.DrawLine(topFar, Project(side, 0.5f, far), stroke);
            canvas.DrawLine(bottomFar, Project(side, -0.5f, far), stroke);
        }

        void DrawDoor(SKPoint a, SKPoint b, SKPoint c, SKPoint d)
        {
            canvas.DrawLine(a, b, stroke);
            canvas.DrawLine(b, c, stroke);
            canvas.DrawLine(c, d, stroke);
        }

        void DrawLadder(float openingHeight, float depth)
        {
            const float halfWidth = 0.22f;
            var endHeight = -openingHeight * 0.72f;
            canvas.DrawLine(Project(-halfWidth, openingHeight, depth), Project(-halfWidth, endHeight, depth), stroke);
            canvas.DrawLine(Project(halfWidth, openingHeight, depth), Project(halfWidth, endHeight, depth), stroke);
            for (var rung = 1; rung <= 4; rung++)
            {
                var height = openingHeight + (endHeight - openingHeight) * rung / 4;
                canvas.DrawLine(Project(-halfWidth, height, depth), Project(halfWidth, height, depth), stroke);
            }
        }

        void Outline(SKPoint a, SKPoint b, SKPoint c, SKPoint d)
        {
            canvas.DrawLine(a, b, stroke);
            canvas.DrawLine(b, c, stroke);
            canvas.DrawLine(c, d, stroke);
            canvas.DrawLine(d, a, stroke);
        }
    }

    private static bool IsWall(Terrain tile) => tile is Terrain.Wall or Terrain.Passage or Terrain.Door;
}
