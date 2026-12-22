using OpenSosaria.Core;
using OpenSosaria.Data;
using SkiaSharp;

namespace OpenSosaria.Client;

internal sealed partial class Ultima2Pc98Canvas
{
    private readonly Dictionary<(int Bank, Ultima2Pc98SurfaceCell Cell, int Rotation), SKImage> surfaceImages = new();

    internal Ultima2Pc98SurfaceAnimation SurfaceAnimation { get; } = new();

    internal void DrawSurface(SKCanvas canvas, IReadOnlyList<byte> codes, Ultima2Pc98SurfaceAnimation animation,
        Ultima2Pc98Mark mark = Ultima2Pc98Mark.None, (int X, int Y) markOffset = default)
    {
        Frame(canvas, commands: true);
        // U2TILE.BI1 holds the terrain of the first two planets and U2TILE.BI2 that of the others.
        var bank = (codes as Ultima2SurfaceView)?.Planet switch { 1 or 2 => 1, > 2 => 2, _ => 0 };
        for (var row = 0; row < Ultima2Pc98SurfaceAnimation.Rows; row++)
        for (var column = 0; column < Ultima2Pc98SurfaceAnimation.Columns; column++)
        {
            var cell = Ultima2Pc98SurfaceTiles.At(codes, column, row);
            if (mark != Ultima2Pc98Mark.None && column == Ultima2SurfaceView.CenterColumn + markOffset.X &&
                row == Ultima2SurfaceView.CenterRow - 1 + markOffset.Y)
                cell = mark switch
                {
                    Ultima2Pc98Mark.TimeDoor => new(Ultima2Pc98SurfaceTiles.TimeDoor, 0, 0),
                    Ultima2Pc98Mark.Ground => cell with { Actor = 0 },
                    Ultima2Pc98Mark.Swing => cell with { Actor = Ultima2Pc98SurfaceTiles.Swing },
                    _ => cell with { Actor = Ultima2Pc98SurfaceTiles.Burst }
                };
            else if (Ultima2Pc98SurfaceTiles.HasTwoFrames(cell) && animation.SecondFrame(column, row))
                cell = cell with { Actor = cell.Actor + 1 };
            var rotation = cell.Ground is Ultima2Pc98SurfaceTiles.Water or Ultima2Pc98SurfaceTiles.Fire ? animation.Rotation : 0;
            var key = (bank, cell, rotation);
            if (!surfaceImages.TryGetValue(key, out var image))
            {
                image = MakeTile(bank, cell, rotation);
                surfaceImages.Add(key, image);
            }
            canvas.DrawImage(image, Margin + column * Tile, Margin + row * Tile);
        }
    }

    private SKImage MakeTile(int bank, Ultima2Pc98SurfaceCell cell, int rotation)
    {
        var pixels = RotateRows(art.Tile(cell.Ground, bank).Pixels, rotation);
        if (cell.Coast != 0)
            Composite(pixels, art.Tile(cell.Coast));
        if (cell.Actor != 0)
            Composite(pixels, art.Tile(cell.Actor));
        return Image(pixels, Tile, Tile);
    }

    internal static byte[] RotateRows(ReadOnlySpan<byte> pixels, int rows)
    {
        var offset = rows * Tile;
        var result = new byte[pixels.Length];
        pixels[(pixels.Length - offset)..].CopyTo(result);
        pixels[..(pixels.Length - offset)].CopyTo(result.AsSpan(offset));
        return result;
    }

    internal static void Composite(Span<byte> destination, Ultima2Pc98Tile source)
    {
        for (var index = 0; index < destination.Length; index++)
            destination[index] = source.PreserveMask[index] == 0 ? source.Pixels[index] :
                (byte)(destination[index] | source.Pixels[index]);
    }

    private void DisposeSurface()
    {
        foreach (var image in surfaceImages.Values)
            image.Dispose();
    }
}
