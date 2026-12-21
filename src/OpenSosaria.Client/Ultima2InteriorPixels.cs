using OpenSosaria.Core;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima2InteriorFeature;
using static OpenSosaria.Data.Ultima2DosInteriorGeometry;

namespace OpenSosaria.Client;

/// <summary>Builds the original CGA interior pixel field from the imported geometry and live map.</summary>
internal static class Ultima2InteriorPixels
{
    private const byte Wall = 0x80;
    private const byte ChestBit = 0x40;
    private const byte Down = 0x20;
    private const byte Up = 0x10;
    private const byte MonsterMask = 7;

    internal static byte[] Draw(Ultima2DosInteriorGeometry geometry, Ultima2DosMonsterArt monsters,
        Ultima2DosMap map, (int X, int Y) position, Ultima2InteriorState interior) =>
        Draw(geometry, monsters, map, position, interior, out _);

    internal static byte[] Draw(Ultima2DosInteriorGeometry geometry, Ultima2DosMonsterArt monsters,
        Ultima2DosMap map, (int X, int Y) position, Ultima2InteriorState interior, out TimeSpan drawingInterval)
    {
        var pixels = new byte[Width * Height];
        if (interior.LightTurns == 0)
        {
            drawingInterval = TimeSpan.FromMilliseconds(53.88);
            return pixels;
        }
        // Fit to the IBM 5150 measurements for the same wireframe segments and monster blocks.
        var milliseconds = 55.16;
        var (dx, dy) = interior.Facing switch
        {
            Ultima2InteriorDirection.East => (1, 0),
            Ultima2InteriorDirection.South => (0, 1),
            Ultima2InteriorDirection.West => (-1, 0),
            _ => (0, -1)
        };
        DrawFeature(0, Frame);
        var depth = 0;
        for (; depth < DepthCount; depth++)
        {
            milliseconds += 0.1314;
            var centre = Cell(depth, 0);
            if ((centre & Wall) != 0)
            {
                DrawFeature(depth, Frame);
                if (!IsDoor(centre))
                    break;
                DrawFeature(depth, FrontDoor);
                if (depth != 0)
                    break;
                continue;
            }
            if ((centre & Down) != 0)
            {
                DrawFeature(depth, DownLadder);
                DrawFeature(depth, LadderRails);
            }
            if ((centre & Up) != 0)
            {
                DrawFeature(depth, UpLadder);
                DrawFeature(depth, LadderRails);
            }
            else if ((centre & ChestBit) != 0)
                DrawFeature(depth, Chest);
            Side(depth, Cell(depth, -1), LeftWall, LeftOpening, LeftDoor);
            Side(depth, Cell(depth, 1), RightWall, RightOpening, RightDoor);
        }
        for (var distance = 1; distance <= depth; distance++)
        {
            var monster = Cell(distance, 0) & MonsterMask;
            if (monster == 0)
                continue;
            foreach (var point in monsters.Points(monster, distance))
            {
                milliseconds += 0.1449;
                var pattern = geometry.MonsterPatterns[point.ColorPattern];
                var x = point.X * 4;
                var y = point.Y * 4;
                for (var blockY = 0; blockY < 4; blockY++)
                for (var blockX = 0; blockX < 4; blockX++)
                    pixels[(y + blockY) * Width + x + blockX] = (byte)(pattern >> (6 - blockX * 2) & 3);
            }
            break;
        }
        drawingInterval = TimeSpan.FromMilliseconds(milliseconds);
        return pixels;

        byte Cell(int distance, int side)
        {
            var x = position.X + dx * distance - dy * side;
            var y = position.Y + dy * distance + dx * side;
            return (uint)x < map.Width && (uint)y < map.Height ? map.Cell(x, y, interior.Floor) : Wall;
        }

        void DrawFeature(int distance, Ultima2InteriorFeature feature)
        {
            foreach (var line in geometry.Depths[distance][feature])
            {
                var dx = Math.Abs(line.X2 - line.X1);
                var dy = Math.Abs(line.Y2 - line.Y1);
                var step = dy == 0 ? 0.07377 : dx == 0 ? 0.07364 : 0.07815;
                milliseconds += 0.07706 + Math.Max(dx, dy) * step;
                Plot(pixels, line);
            }
        }

        void Side(int distance, byte cell, Ultima2InteriorFeature wall, Ultima2InteriorFeature opening, Ultima2InteriorFeature door)
        {
            DrawFeature(distance, (cell & Wall) != 0 ? wall : opening);
            if (IsDoor(cell))
                DrawFeature(distance, door);
        }
    }

    private static bool IsDoor(byte cell) => (cell & (Wall | ChestBit | Down)) == (Wall | ChestBit);

    internal static void Plot(byte[] pixels, Ultima2WireLine line)
    {
        int x = line.X1, y = line.Y1;
        var dx = Math.Abs(line.X2 - x);
        var dy = Math.Abs(line.Y2 - y);
        var sx = Math.Sign(line.X2 - x);
        var sy = Math.Sign(line.Y2 - y);
        var horizontal = dx >= dy;
        var major = Math.Max(dx, dy);
        var minor = Math.Min(dx, dy);
        var error = major / 2;
        for (var step = 0; step < major; step++)
        {
            error += minor;
            if (error >= major)
            {
                error -= major;
                if (horizontal)
                    y += sy;
                else
                    x += sx;
            }
            if (horizontal)
                x += sx;
            else
                y += sy;
            pixels[y * Width + x] = 3;
        }
    }
}
