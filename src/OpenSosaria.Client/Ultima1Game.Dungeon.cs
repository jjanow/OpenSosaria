using Microsoft.Xna.Framework;
using OpenSosaria.Core;
using SkiaSharp;
using static OpenSosaria.Client.Ultima1Canvas;
using static OpenSosaria.Client.Ultima1PreviewText;
using static OpenSosaria.Core.Ultima1DungeonFloor;

namespace OpenSosaria.Client;

internal sealed partial class Ultima1Game
{
    private const int DungeonSight = 4;

    private void DrawDungeon(Ultima1DungeonEntry dungeon, Ultima1Session session, Rectangle box)
    {
        if (DrawDosDungeon(dungeon, session, box))
            return;
        view.Frame(box, Panel);
        box.Inflate(-1, -1);
        view.Fill(box, new SKColor(15, 24, 26));
        var (dx, dy) = dungeon.Facing switch
        {
            OverworldAction.North => (0, -1), OverworldAction.South => (0, 1),
            OverworldAction.West => (-1, 0), _ => (1, 0)
        };
        var (x, y) = dungeon.Position;
        var seen = new List<(int Distance, Ultima1DungeonCell Cell)>();
        for (var depth = 0; depth <= DungeonSight; depth++)
        {
            var at = (X: x + dx * depth, Y: y + dy * depth);
            var near = DungeonSection(box, depth);
            var far = DungeonSection(box, depth + 1);
            var cell = Read(at);
            if (Opaque(cell.Geometry))
            {
                Outline(near, cell.Geometry == ForceField ? Brass : Muted);
                if (cell.Geometry == ForceField)
                    view.Text(Ui("ForceField"), near.Left + 8, near.Top + 20, Brass);
                break;
            }

            if (cell.Geometry == Doorway)
            {
                var frame = near;
                frame.Inflate(-frame.Width / 5, -frame.Height / 6);
                Outline(frame, Brass);
            }
            SideWall(near.Left, far.Left, Read((at.X + dy, at.Y - dx)).Geometry);
            SideWall(near.Right, far.Right, Read((at.X - dy, at.Y + dx)).Geometry);
            seen.Add((depth, cell));

            void SideWall(int side, int farSide, ushort geometry)
            {
                if (!Opaque(geometry) && geometry != Doorway)
                    return;
                var color = geometry is Doorway or ForceField ? Brass : Muted;
                view.Line(side, near.Top, farSide, far.Top, color);
                view.Line(side, near.Bottom, farSide, far.Bottom, color);
                view.Line(farSide, far.Top, farSide, far.Bottom, color);
            }
        }

        for (var i = seen.Count - 1; i >= 0; i--)
        {
            var (depth, cell) = seen[i];
            var near = DungeonSection(box, depth);
            var far = DungeonSection(box, depth + 1);
            var floorY = (near.Bottom + far.Bottom) / 2;
            var center = box.Center.X;
            var size = Math.Max(5, near.Width / 22);
            if (cell.Geometry is UpLadder or DownLadder)
                DrawLadder(center, cell.Geometry == UpLadder ? near.Top + size * 2 : floorY,
                    size, cell.Geometry == UpLadder);
            if (cell.Fixture is Chest or Coffin)
            {
                Outline(new(center - size, floorY - size, size * 2, size), Brass);
                view.Text(Ui(cell.Fixture == Chest ? "Chest" : "Coffin"), center + size + 5, floorY, Brass);
            }
            if (cell.CreatureIndex != NoCreature)
            {
                var markY = floorY - size * 2;
                var danger = new SKColor(228, 132, 114);
                view.Disc(new(center, markY), size / 2f, danger);
                view.Text(session.DungeonCreatureName(cell.CreatureIndex), center + size + 5, markY + 5, danger);
            }
        }

        var current = Read(dungeon.Position);
        var detail = Ui("DungeonDepth", dungeon.Depth, Ui(dungeon.Facing.ToString()));
        if (current.Geometry is UpLadder or DownLadder)
            detail += "  ·  " + Ui(current.Geometry == UpLadder ? "UpLadder" : "DownLadder");
        view.Fill(new(box.Left, box.Top, box.Width, 28), Panel);
        view.Text(detail, box.Left + 11, box.Top + 19, Brass);

        Ultima1DungeonCell Read((int X, int Y) position) =>
            dungeon.Floor.TryGetTerrain(position, out var cell) ? cell : new(Wall, NoCreature, NoFixture, 0);

        static bool Opaque(ushort geometry) => geometry is Wall or ConcealedDoor or ForceField;
    }

    private static Rectangle DungeonSection(Rectangle viewport, int depth)
    {
        var divisor = depth + 2;
        var halfWidth = viewport.Width * 3 / (5 * divisor);
        var halfHeight = (viewport.Height - 40) / divisor;
        return new(viewport.Center.X - halfWidth, viewport.Center.Y - halfHeight + 10, halfWidth * 2, halfHeight * 2);
    }

    private void DrawLadder(int x, int y, int size, bool up)
    {
        var other = y + (up ? -size : size);
        view.Line(x - size, y, x - size, other, Brass);
        view.Line(x + size, y, x + size, other, Brass);
        for (var rung = 0; rung <= 3; rung++)
        {
            var row = y + (other - y) * rung / 3;
            view.Line(x - size, row, x + size, row, Brass);
        }
    }

    private void Outline(Rectangle box, SKColor color)
    {
        view.Line(box.Left, box.Top, box.Right, box.Top, color);
        view.Line(box.Left, box.Bottom, box.Right, box.Bottom, color);
        view.Line(box.Left, box.Top, box.Left, box.Bottom, color);
        view.Line(box.Right, box.Top, box.Right, box.Bottom, color);
    }
}
