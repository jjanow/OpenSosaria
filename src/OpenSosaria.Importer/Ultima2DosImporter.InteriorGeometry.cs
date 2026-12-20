using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima2InteriorFeature;

namespace OpenSosaria.Importer;

public static partial class Ultima2DosImporter
{
    private static Ultima2DosInteriorGeometry DecodeInteriorGeometry(byte[] program)
    {
        var left = Table(0x608D, 10);
        var right = Table(0x6097, 10);
        var top = Table(0x60A1);
        var bottom = Table(0x60A9);
        var doorLeftOuter = Table(0x60B1);
        var doorLeftInner = Table(0x60B9);
        var doorRightOuter = Table(0x60C1);
        var doorRightInner = Table(0x60C9);
        var doorBottomOuter = Table(0x60D1);
        var doorBottomInner = Table(0x60D9);
        var doorTopInner = Table(0x60E1);
        var upNear = Table(0x60E9);
        var upFar = Table(0x60F1);
        var downNear = Table(0x60F9);
        var downFar = Table(0x6101);
        var chestTop = Table(0x6109);
        var depths = new Dictionary<Ultima2InteriorFeature, Ultima2WireLine[]>[Ultima2DosInteriorGeometry.DepthCount];
        for (var depth = 0; depth < depths.Length; depth++)
        {
            var next = depth + 1;
            var nearLeft = left[depth];
            var nearRight = right[depth];
            var nearTop = top[depth];
            var nearBottom = bottom[depth];
            var farLeft = left[next];
            var farRight = right[next];
            var farTop = top[next];
            var farBottom = bottom[next];
            depths[depth] = new()
            {
                [Frame] = Path((nearLeft, nearTop), (nearRight, nearTop), (nearRight, nearBottom),
                    (nearLeft, nearBottom), (nearLeft, nearTop)),
                [FrontDoor] = Path((farLeft, nearBottom), (farLeft, farTop), (farRight, farTop), (farRight, nearBottom)),
                [LeftWall] = [new(nearLeft, nearTop, farLeft, farTop), new(farLeft, farBottom, nearLeft, nearBottom)],
                [RightWall] = [new(nearRight, nearTop, farRight, farTop), new(farRight, farBottom, nearRight, nearBottom)],
                [LeftOpening] = [new(nearLeft, nearTop, nearLeft, nearBottom),
                    .. Path((nearLeft, farTop), (farLeft, farTop), (farLeft, farBottom), (nearLeft, farBottom))],
                [RightOpening] = [new(nearRight, nearTop, nearRight, nearBottom),
                    .. Path((nearRight, farTop), (farRight, farTop), (farRight, farBottom), (nearRight, farBottom))],
                [LeftDoor] = Path((doorLeftOuter[depth], doorBottomOuter[depth]), (doorLeftOuter[depth], farTop),
                    (doorLeftInner[depth], doorTopInner[depth]), (doorLeftInner[depth], doorBottomInner[depth])),
                [RightDoor] = Path((doorRightOuter[depth], doorBottomOuter[depth]), (doorRightOuter[depth], farTop),
                    (doorRightInner[depth], doorTopInner[depth]), (doorRightInner[depth], doorBottomInner[depth])),
                [UpLadder] = Ladder(upNear[depth], upFar[depth], next),
                [DownLadder] = Ladder(downNear[depth], downFar[depth], next),
                [LadderRails] = [new(127, upNear[depth], 127, downNear[depth]),
                    new(128, upNear[depth], 128, downNear[depth])],
                [Chest] = [.. Path((left[depth + 2], chestTop[depth]), (right[depth + 3], chestTop[depth]),
                        (right[depth + 3], doorBottomOuter[depth]), (left[depth + 2], doorBottomOuter[depth]),
                        (left[depth + 2], chestTop[depth]), (left[depth + 3], doorBottomInner[depth]),
                        (right[depth + 2], doorBottomInner[depth]), (right[depth + 2], chestTop[depth]),
                        (right[depth + 3], doorBottomOuter[depth])),
                    new(right[depth + 3], chestTop[depth], right[depth + 2], doorBottomInner[depth])]
            };
        }
        var geometry = new Ultima2DosInteriorGeometry(depths, Table(0x4804));
        geometry.Validate();
        return geometry;

        byte[] Table(int address, int length = 8) => program.AsSpan(address - ComLoadOffset, length).ToArray();
        Ultima2WireLine[] Ladder(byte near, byte far, int depth) => Path((doorLeftOuter[depth], near),
            (doorLeftInner[depth], far), (doorRightInner[depth], far), (doorRightOuter[depth], near),
            (doorLeftOuter[depth], near));
        static Ultima2WireLine[] Path(params (byte X, byte Y)[] points) => points.Zip(points.Skip(1),
            (from, to) => new Ultima2WireLine(from.X, from.Y, to.X, to.Y)).ToArray();
    }
}
