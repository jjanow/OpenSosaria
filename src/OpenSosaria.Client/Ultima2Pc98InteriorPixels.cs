using OpenSosaria.Core;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima2InteriorFeature;

namespace OpenSosaria.Client;

/// <summary>Builds the Pony Canyon wireframe and scaled creatures in the native viewing area.</summary>
internal static class Ultima2Pc98InteriorPixels
{
    internal const int Width = 608;
    internal const int Height = 288;
    private const int Margin = 16;
    private const byte Wall = 0x80;
    private const byte ChestBit = 0x40;
    private const byte Down = 0x20;
    private const byte Up = 0x10;
    private const byte MonsterMask = 7;
    private const int ChestPicture = 11;
    private const double PointMilliseconds = 0.02314;
    private static readonly double[] PictureMilliseconds = [0.85, 18.85, 29.50, 29.48];
    // DOS monsters 1-7 by name: orc, wraith, carrion creeper, viper, gremlin, minotaur, balron.
    private static readonly int[] Monsters = [0, 7, 18, 14, 6, 16, 13, 24];

    internal static byte[] Draw(Ultima2Pc98Art art, Ultima2DosMap map, (int X, int Y) position,
        Ultima2InteriorState interior) => Draw(art, map, position, interior, out _);

    internal static byte[] Draw(Ultima2Pc98Art art, Ultima2DosMap map, (int X, int Y) position,
        Ultima2InteriorState interior, out TimeSpan drawingInterval)
    {
        // Fit to PC-9801RS measurements in MAME: clearing and captions, wireframe points and scaled pictures.
        var milliseconds = 41.1;
        var pixels = new byte[Width * Height];
        if (interior.LightTurns == 0)
        {
            drawingInterval = TimeSpan.FromMilliseconds(milliseconds);
            return pixels;
        }
        var (dx, dy) = interior.Facing switch
        {
            Ultima2InteriorDirection.East => (1, 0),
            Ultima2InteriorDirection.South => (0, 1),
            Ultima2InteriorDirection.West => (-1, 0),
            _ => (0, -1)
        };
        var deepest = -1;
        for (var depth = 0; depth < Ultima2Pc98InteriorGeometry.DepthCount; depth++)
        {
            var centre = Cell(depth, 0);
            if ((centre & Wall) != 0)
            {
                Feature(depth, Frame);
                if (!IsDoor(centre))
                    break;
                Feature(depth, FrontDoor);
                continue;
            }
            deepest = depth;
            if ((centre & Down) != 0)
            {
                Feature(depth, DownLadder);
                Feature(depth, LadderRails);
            }
            if ((centre & Up) != 0)
            {
                Feature(depth, UpLadder);
                Feature(depth, LadderRails);
            }
            Side(depth, Cell(depth, -1), LeftWall, LeftOpening, LeftDoor);
            Side(depth, Cell(depth, 1), RightWall, RightOpening, RightDoor);
        }

        for (var depth = deepest; depth >= 0; depth--)
        {
            var centre = Cell(depth, 0);
            if ((centre & 0xF0) == ChestBit)
                Picture(ChestPicture, depth + 1);
            var monster = centre & MonsterMask;
            if (monster != 0)
                Picture(Monsters[monster], depth);
        }
        drawingInterval = TimeSpan.FromMilliseconds(milliseconds);
        return pixels;

        void Picture(int index, int distance)
        {
            var scale = 5 - Math.Clamp(distance, 1, 4);
            DrawPicture(pixels, art.DungeonPictures[index], scale);
            milliseconds += PictureMilliseconds[scale - 1];
        }

        byte Cell(int depth, int side)
        {
            var x = position.X + dx * depth - dy * side;
            var y = position.Y + dy * depth + dx * side;
            return (uint)x < map.Width && (uint)y < map.Height ? map.Cell(x, y, interior.Floor) : Wall;
        }

        void Feature(int depth, Ultima2InteriorFeature feature)
        {
            foreach (var line in art.InteriorGeometry.Depths[depth][feature])
            {
                Plot(pixels, line);
                milliseconds += PointMilliseconds *
                    (Math.Max(Math.Abs(line.X2 - line.X1), Math.Abs(line.Y2 - line.Y1)) + 1);
            }
        }

        void Side(int depth, byte cell, Ultima2InteriorFeature wall, Ultima2InteriorFeature opening,
            Ultima2InteriorFeature door)
        {
            Feature(depth, (cell & Wall) != 0 ? wall : opening);
            if (IsDoor(cell))
                Feature(depth, door);
        }
    }

    private static bool IsDoor(byte cell) => (cell & (Wall | ChestBit | Down)) == (Wall | ChestBit);

    internal static void Plot(byte[] pixels, Ultima2Pc98WireLine line)
    {
        var x = line.X1;
        var y = line.Y1;
        var dx = Math.Abs(line.X2 - x);
        var dy = Math.Abs(line.Y2 - y);
        var stepX = Math.Sign(line.X2 - x);
        var stepY = Math.Sign(line.Y2 - y);
        var horizontal = dx >= dy;
        var major = Math.Max(dx, dy);
        var minor = Math.Min(dx, dy);
        var error = 2 * minor - major;
        for (var step = 0; step <= major; step++)
        {
            var nativeX = x * 2 - Margin;
            var nativeY = y * 2 - Margin;
            if ((uint)nativeX < Width && (uint)nativeY < Height)
            {
                var index = nativeY * Width + nativeX;
                pixels[index] = pixels[index + 1] = pixels[index + Width] = pixels[index + Width + 1] = 7;
            }
            if (error >= 0)
            {
                x += stepX;
                y += stepY;
                error -= 2 * major;
            }
            else if (horizontal)
                x += stepX;
            else
                y += stepY;
            error += 2 * minor;
        }
    }

    private static void DrawPicture(byte[] pixels, byte[] picture, int scale)
    {
        var size = Ultima2Pc98Art.DungeonPictureSize * scale;
        var left = (Width - size) / 2;
        var top = (Height - size) / 2;
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
            pixels[(top + y) * Width + left + x] = picture[y / scale * Ultima2Pc98Art.DungeonPictureSize + x / scale];
    }
}
