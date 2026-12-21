using System.Buffers.Binary;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima2InteriorFeature;

namespace OpenSosaria.Importer;

internal static class Ultima2Pc98Geometry
{
    private const int DataOffset = 0xD9A0;
    private const int HorizontalInsets = 0x1326;
    private const int VerticalInsets = 0x1338;
    private const int LadderPointers = 0x2B67;
    private const int LadderBaselines = 0x2B6F;

    internal static Ultima2Pc98InteriorGeometry Decode(byte[] program)
    {
        if (program.Length != 83310 || program[0] != 'M' || program[1] != 'Z')
            throw new InvalidDataException("Unexpected Pony Canyon gameplay executable.");
        var depths = new Dictionary<Ultima2InteriorFeature, Ultima2Pc98WireLine[]>[Ultima2Pc98InteriorGeometry.DepthCount];
        for (var depth = 0; depth < depths.Length; depth++)
        {
            var near = Bounds(depth);
            var far = Bounds(depth + 1);
            var dx = (near.Left - far.Left) / 4;
            var dy = (near.Top - far.Top) / 4;
            var leftDoorX = near.Left + dx;
            var rightDoorX = near.Right - dx;
            var topDoorY = near.Top + dy;
            var bottomDoorY = near.Bottom - dy;
            depths[depth] = new()
            {
                [Frame] = Rectangle(near),
                [FrontDoor] = [new(far.Left, near.Bottom, far.Left, far.Top),
                    new(far.Left, far.Top, far.Right, far.Top), new(far.Right, near.Bottom, far.Right, far.Top)],
                [LeftWall] = [new(near.Left, near.Top, far.Left, far.Top), new(near.Left, near.Bottom, far.Left, far.Bottom)],
                [RightWall] = [new(near.Right, near.Top, far.Right, far.Top), new(near.Right, near.Bottom, far.Right, far.Bottom)],
                [LeftOpening] = [Vertical(near.Left, near.Top, near.Bottom), Vertical(far.Left, far.Top, far.Bottom),
                    new(near.Left, far.Top, far.Left, far.Top), new(near.Left, far.Bottom, far.Left, far.Bottom)],
                [RightOpening] = [Vertical(near.Right, near.Top, near.Bottom), Vertical(far.Right, far.Top, far.Bottom),
                    new(near.Right, far.Top, far.Right, far.Top), new(near.Right, far.Bottom, far.Right, far.Bottom)],
                [LeftDoor] = depth < 4 ? [Vertical(leftDoorX, bottomDoorY, topDoorY + 3 * dy),
                    new(leftDoorX, topDoorY + 3 * dy, far.Left - dx, far.Top + 2 * dy),
                    Vertical(far.Left - dx, far.Top + 2 * dy, far.Bottom - dy)] : [],
                [RightDoor] = depth < 4 ? [Vertical(rightDoorX, bottomDoorY, topDoorY + 3 * dy),
                    new(rightDoorX, topDoorY + 3 * dy, far.Right + dx, far.Top + 2 * dy),
                    Vertical(far.Right + dx, far.Top + 2 * dy, far.Bottom - dy)] : [],
                [UpLadder] = Ladder(0, depth),
                [DownLadder] = Ladder(1, depth),
                [LadderRails] = Ladder(2, depth)
            };
        }
        var geometry = new Ultima2Pc98InteriorGeometry(depths);
        geometry.Validate();
        return geometry;

        (int Left, int Top, int Right, int Bottom) Bounds(int depth)
        {
            var x = Word(HorizontalInsets + depth * 2);
            var y = Word(VerticalInsets + depth * 2);
            return (8 + x, 8 + y, 311 - x, 151 - y);
        }

        int Word(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(program.AsSpan(DataOffset + offset, 2));

        Ultima2Pc98WireLine[] Ladder(int shape, int depth)
        {
            var shift = Math.Min(depth, 3);
            var baseline = Word(LadderBaselines + shift * 2);
            var offset = DataOffset + Word(LadderPointers + shape * 2);
            var lines = new List<Ultima2Pc98WireLine>();
            var x = 0;
            var y = 0;
            for (var points = 0; points < 64; points++)
            {
                var value = program[offset++];
                if (value == 0x7F)
                    return lines.ToArray();
                var move = value == 0x7E;
                if (move)
                    value = program[offset++];
                var nextX = 160 + (unchecked((sbyte)value) >> shift);
                var nextY = baseline + (unchecked((sbyte)program[offset++]) >> shift);
                lines.Add(move ? new(nextX, nextY, nextX, nextY) : new(x, y, nextX, nextY));
                (x, y) = (nextX, nextY);
            }
            throw new InvalidDataException("Unterminated PC-9801 ladder shape.");
        }
    }

    private static Ultima2Pc98WireLine Vertical(int x, int top, int bottom) => new(x, top, x, bottom);

    private static Ultima2Pc98WireLine[] Rectangle((int Left, int Top, int Right, int Bottom) bounds) =>
        [new(bounds.Left, bounds.Top, bounds.Right, bounds.Top), Vertical(bounds.Right, bounds.Top, bounds.Bottom),
            new(bounds.Right, bounds.Bottom, bounds.Left, bounds.Bottom), Vertical(bounds.Left, bounds.Top, bounds.Bottom)];
}
