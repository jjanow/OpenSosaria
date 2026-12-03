using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;
using Layer = OpenSosaria.Data.Apple2DungeonArt.Layer;

namespace OpenSosaria.Client;

internal static class DungeonView
{
    internal enum Terrain { Floor, Wall, Trap, Passage, Door, Chest, DownLadder = 7, UpLadder, Hole }
    internal readonly record struct Encounter(int? Creature);

    internal sealed class Scene(int depth, (int X, int Y) position, (int X, int Y) facing, ReadOnlySpan<short> source)
    {
        private readonly short[] tiles = source.ToArray();

        internal int Depth { get; } = depth;
        internal (int X, int Y) Position { get; } = position;
        internal (int X, int Y) Facing { get; } = facing;
        internal short this[int x, int y] => tiles[y * AkalabethDungeon.Size + x];

        internal short Tile(int distance, int side)
        {
            var (x, y) = Position;
            var (dx, dy) = Facing;
            var tileX = x + distance * dx - side * dy;
            var tileY = y + distance * dy + side * dx;
            return (uint)tileX < AkalabethDungeon.Size && (uint)tileY < AkalabethDungeon.Size
                ? this[tileX, tileY] : (short)Terrain.Wall;
        }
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
        { Step: AkalabethSurfaceStep.DungeonCommand, Dungeon: { } dungeon }
            => new(dungeon.Depth, dungeon.Position, dungeon.Facing, dungeon.Tiles),
        { Dungeon.Depth: > 0 } => previous,
        _ => null
    };

    internal static Terrain TerrainAtPlayer(AkalabethDungeon dungeon)
    {
        var (x, y) = dungeon.Position;
        var tile = dungeon[x, y];
        return tile < 10 ? (Terrain)tile : Terrain.Floor;
    }

    internal static Encounter? Compose(Apple2DungeonArt art, Scene? scene, Span<byte> rows)
    {
        rows.Clear();
        if (scene is null)
            return null;

        Encounter? nearest = null;
        for (var distance = 0; distance < Apple2DungeonArt.Distances; distance++)
        {
            var tile = scene.Tile(distance, 0);
            var terrain = (Terrain)(tile % 10);
            var creature = tile / 10;
            var endsView = distance > 0 && IsWall(terrain);
            Encounter? encounter = null;
            if (endsView)
            {
                Blend(rows, art.GetLayer(distance, terrain == Terrain.Door ? Layer.EndDoor : Layer.EndWall));
            }
            else
            {
                var left = (Terrain)(scene.Tile(distance, -1) % 10);
                var right = (Terrain)(scene.Tile(distance, 1) % 10);
                Blend(rows, art.GetLayer(distance, left switch
                {
                    Terrain.Door => Layer.LeftDoor,
                    Terrain.Wall or Terrain.Passage => Layer.LeftWall,
                    _ => Layer.LeftGap
                }));
                Blend(rows, art.GetLayer(distance, right switch
                {
                    Terrain.Door => Layer.RightDoor,
                    Terrain.Wall or Terrain.Passage => Layer.RightWall,
                    _ => Layer.RightGap
                }));

                var fixture = terrain switch
                {
                    Terrain.Hole => Layer.Hole,
                    Terrain.UpLadder => Layer.UpLadder,
                    Terrain.DownLadder => Layer.DownLadder,
                    Terrain.Chest when distance > 0 => Layer.Chest,
                    _ => (Layer?)null
                };
                if (fixture is { } layer)
                    Blend(rows, art.GetLayer(distance, layer));
                if (fixture == Layer.Chest)
                    encounter = new(null);
            }

            if (creature is >= 1 and <= 10)
            {
                if (distance > 0)
                    Blend(rows, art.GetLayer(distance, Layer.Creature1 + (creature - 1)));
                encounter = new(creature == Mimic ? null : creature);
            }
            nearest ??= encounter;
            if (endsView)
                break;
        }
        return nearest;
    }

    private static void Blend(Span<byte> target, ReadOnlySpan<byte> layer)
    {
        for (var i = 0; i < target.Length; i++)
            target[i] |= layer[i];
    }

    internal static Encounter? DrawLegacy(SKCanvas canvas, SKRect bounds, Scene? scene, SKPaint fill, SKPaint stroke)
    {
        fill.Color = Background;
        canvas.DrawRect(bounds, fill);
        if (scene is null)
            return null;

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
        while (!IsWall((Terrain)(scene.Tile(end, 0) % 10)))
            end++;

        Encounter? encounter = null;
        for (var distance = end; distance >= 0; distance--)
        {
            var tile = scene.Tile(distance, 0);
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
                DrawSide(-1, (Terrain)(scene.Tile(distance, -1) % 10), near, far);
                DrawSide(1, (Terrain)(scene.Tile(distance, 1) % 10), near, far);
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
