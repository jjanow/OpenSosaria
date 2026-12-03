using System.IO.Compression;
using OpenSosaria.Data;
using static OpenSosaria.Data.Apple2DungeonArt;

namespace OpenSosaria.Importer;

internal static class AkalabethDungeonMasks
{
    internal const string Slot = "dungeon-geometry";
    internal const string Key = "dungeon-geometry/base/wireframe";

    internal static byte[] Compress(byte[] masks)
    {
        using var encoded = new MemoryStream();
        using (var compressor = new BrotliStream(encoded, CompressionLevel.Optimal, leaveOpen: true))
            compressor.Write(masks);
        return encoded.ToArray();
    }

    internal static byte[] Extract(AkalabethRetailDisk disk)
    {
        var program = new ApplesoftProgram(disk.Files["game"].Bytes);
        var operands = new ApplesoftDrawingOperands(program);
        operands.Read(51);
        for (var depth = 1; depth <= Distances; depth++)
        {
            operands.Set("X", depth * 2);
            operands.Read(52);
            operands.Read(53);
        }
        operands.Read(54);
        for (var depth = 1; depth <= Distances; depth++)
        {
            operands.Set("X", depth);
            operands.Read(55);
        }
        for (var depth = 0; depth < Distances; depth++)
        {
            operands.Set("X", depth);
            for (var line = 56; line <= 62; line++)
                operands.Read(line, testEquality: line == 58);
        }

        var masks = new byte[Distances * LayerCount * LayerBytes];
        for (var distance = 0; distance < Distances; distance++)
        {
            operands.Set("DI", distance);
            operands.Read(204);
            Add(Layer.LeftWall, 216);
            Add(Layer.RightWall, 218);
            Add(Layer.LeftGap, distance == 0 ? [232] : [230, 232]);
            Add(Layer.RightGap, distance == 0 ? [238] : [236, 238]);
            Add(Layer.LeftDoor, 216, distance == 0 ? 222 : 220);
            Add(Layer.RightDoor, 218, distance == 0 ? 226 : 224);
            Add(Layer.Hole, 240);
            Add(Layer.UpLadder, 242, 244, 246);
            Add(Layer.DownLadder, 240, 244, 246);
            if (distance == 0)
                continue;

            Add(Layer.EndWall, 210);
            Add(Layer.EndDoor, 210, 214);
            Add(Layer.Chest, 248, 250, 252);
            operands.Read(265);
            for (var type = 1; type <= 10; type++)
            {
                var start = 290 + type * 10;
                var end = type == 10 ? 400 : start + 9;
                IEnumerable<int> lines = program.LineNumbers.Where(line => line >= start && line <= end).Order();
                if (type == 9)
                    lines = lines.Concat([3087, 3088, 3089]);
                Add(Layer.Creature1 + (type - 1), lines.ToArray());
            }

            void Add(Layer layer, params int[] lines)
            {
                var plotter = new Apple2WhitePlotter();
                foreach (var line in lines)
                    operands.Read(line, plotter);
                plotter.Mask.CopyTo(masks, (distance * LayerCount + (int)layer) * LayerBytes);
            }
        }
        return masks;
    }

    internal static void Verify(AkalabethRetailDisk disk, Apple2DungeonArt art)
    {
        var expected = Extract(disk);
        for (var distance = 0; distance < Distances; distance++)
        for (var layer = 0; layer < LayerCount; layer++)
        {
            var offset = (distance * LayerCount + layer) * LayerBytes;
            if (!art.GetLayer(distance, (Layer)layer).SequenceEqual(expected.AsSpan(offset, LayerBytes)))
                throw new InvalidDataException($"Apple II dungeon layer '{(Layer)layer}' differs at distance {distance}.");
        }
    }
}
