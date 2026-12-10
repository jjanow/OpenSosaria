using Microsoft.Xna.Framework;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>Shows the Vitesse dungeon view, drawn in palette indices, in the map area.</summary>
internal sealed partial class Ultima1Canvas
{
    // The Vitesse map area: 304 by 144 pixels from screen (8, 8), the same area the outdoor tiles fill.
    internal const int IigsMapLeft = 8;
    internal const int IigsMapTop = 8;
    internal const int IigsMapWidth = 304;
    internal const int IigsMapHeight = 144;

    private Ultima1IigsDungeonArt? iigsDungeon;
    private readonly byte[] iigsDungeonScreen = new byte[Ultima1IigsDungeon.ScreenWidth * Ultima1IigsDungeon.ScreenHeight];

    // The original draws the view once per turn and starts each view from the side codes the previous turn's
    // view ended on. The Client draws every frame, so it keeps those codes per turn: the codes the current
    // turn's view started from and the ones it ended on.
    private long iigsDungeonTurn = -1;
    private (int Left, int Right) iigsDungeonCarried, iigsDungeonEnded;

    internal bool HasIigsDungeon => iigsDungeon is not null;

    /// <summary>Draws the Vitesse dungeon view scaled to <paramref name="bounds"/>, or returns false without the art.</summary>
    internal bool IigsDungeon(Func<int, int, Ultima1IigsDungeonCell> read, (int X, int Y) position, (int X, int Y) facing,
        long turn, Rectangle bounds)
    {
        if (iigsDungeon is null)
            return false;
        if (turn != iigsDungeonTurn)
            (iigsDungeonTurn, iigsDungeonCarried) = (turn, iigsDungeonEnded);
        Array.Clear(iigsDungeonScreen);
        var drawn = Ultima1IigsDungeonView.Draw(iigsDungeonScreen, read, position.X, position.Y, facing.X, facing.Y,
            iigsDungeon.Rows, iigsDungeon.Frames, iigsDungeonCarried);
        iigsDungeonEnded = drawn.LastSides;
        var palette = (drawn.Palette < 0 ? iigsDungeon.Palette : iigsDungeon.SpritePalettes[drawn.Palette])
            .Select(colour => new SKColor(colour | 0xff00_0000)).ToArray();

        using var picture = new SKBitmap(IigsMapWidth, IigsMapHeight);
        var pixels = new SKColor[IigsMapWidth * IigsMapHeight];
        for (var y = 0; y < IigsMapHeight; y++)
        for (var x = 0; x < IigsMapWidth; x++)
            pixels[y * IigsMapWidth + x] =
                palette[iigsDungeonScreen[(IigsMapTop + y) * Ultima1IigsDungeon.ScreenWidth + IigsMapLeft + x]];
        picture.Pixels = pixels;
        using var image = SKImage.FromBitmap(picture);
        canvas.DrawImage(image, Bounds(bounds), new SKSamplingOptions(SKFilterMode.Nearest));
        return true;
    }
}
