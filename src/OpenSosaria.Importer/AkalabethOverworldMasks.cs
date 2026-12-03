using static OpenSosaria.Data.Apple2OverworldArt;

namespace OpenSosaria.Importer;

internal static class AkalabethOverworldMasks
{
    internal const string Key = Slot + "/base/terrain";

    internal static byte[] Extract(AkalabethRetailDisk disk)
    {
        var program = new ApplesoftProgram(disk.Files["game"].Bytes);
        var operands = new ApplesoftDrawingOperands(program);
        var masks = new byte[(1 + Positions * TerrainCount) * LayerBytes];
        operands.Set("TX", 1);
        operands.Set("TY", 1);
        var player = new Apple2WhitePlotter();
        operands.Read(105, player);
        player.Mask.CopyTo(masks, 0);

        for (var position = 0; position < Positions; position++)
        {
            var column = position % 3;
            var row = position / 3;
            operands.Set("X", column - 1);
            operands.Set("Y", row - 1);
            for (var tile = 1; tile <= TerrainCount; tile++)
            {
                operands.Set("TE%", tile, column, row);
                operands.Read(110);
                var plotter = new Apple2WhitePlotter();
                var line = tile == 1 ? 160 : 100 + tile * 10;
                operands.Read(line, plotter, testEquality: true);
                if (tile == 1)
                    operands.Read(170, plotter, testEquality: true);
                plotter.Mask.CopyTo(masks, (position * TerrainCount + tile) * LayerBytes);
            }
        }
        return masks;
    }
}
