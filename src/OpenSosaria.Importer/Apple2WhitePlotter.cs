using OpenSosaria.Data;

namespace OpenSosaria.Importer;

internal sealed class Apple2WhitePlotter
{
    private int x;
    private int y;

    internal byte[] Mask { get; } = new byte[Apple2DungeonArt.LayerBytes];

    internal void Plot(int x, int y)
    {
        const int rowBytes = Apple2TitlePack.BytesPerRow;
        if ((uint)x >= rowBytes * 7 || (uint)y >= Apple2DungeonArt.Rows)
            throw new InvalidDataException($"Apple II dungeon drawing point ({x},{y}) is off screen.");

        this.x = x;
        this.y = y;
        Mask[y * rowBytes + x / 7] |= (byte)(1 << (x % 7));
    }

    internal void LineTo(int endX, int endY)
    {
        var width = Math.Abs(endX - x);
        var height = Math.Abs(endY - y);
        var stepX = Math.Sign(endX - x);
        var stepY = Math.Sign(endY - y);
        var error = width - height;
        // Apple II lines plot both steps at a corner, with horizontal winning a tie.
        while (x != endX || y != endY)
        {
            if (error >= 0 && x != endX)
            {
                Plot(x + stepX, y);
                error -= height;
            }
            else
            {
                Plot(x, y + stepY);
                error += width;
            }
        }
    }
}
