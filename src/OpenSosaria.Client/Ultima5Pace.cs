using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// How long the program's drawing and searching take, in milliseconds. Measured by the processor's clock in the running original: docs/re/ultima5/sound.md,
/// "Measured pace". The program waits for whole ticks, so this decides how many ticks a turn of its loops lasts.
/// </summary>
/// <param name="sizeOf">The size of a picture's part.</param>
internal sealed class Ultima5Pace(Ultima5Adapter adapter, Func<Ultima5PictureFile, int, Ultima5Picture> sizeOf)
{
    /// <summary>What an operation takes for itself, for each row, and for each byte of the screen's memory in a row.</summary>
    private readonly record struct Cost(double Call, double Row, double Byte)
    {
        internal double Of(int rows, int bytes) => Call + rows * (Row + bytes * Byte);
    }

    /// <summary>The seconds that the title's drawing takes, and what appears dot by dot in play.</summary>
    /// <param name="Spin">A picture of the turning logo.</param>
    /// <param name="DotPair">Two dots of what appears with a noise.</param>
    /// <param name="SilentDotPair">The same without one.</param>
    /// <param name="Flames">The flames' next picture while words are burnt in, besides its wait.</param>
    internal readonly record struct TitlePace(double Spin, double DotPair, double SilentDotPair, double Flames);

    /// <summary>What a computer with one of the displays takes.</summary>
    /// <param name="PixelsInByte">How many pixels side by side share a byte's address.</param>
    /// <param name="Cell">A tile, with the program's part.</param>
    /// <param name="Tiles">The tiles that move, and the creatures' pictures.</param>
    /// <param name="Letter">A character, with the program's part.</param>
    /// <param name="Dot">A dot of a slanting line.</param>
    /// <param name="Page">A page copied whole.</param>
    /// <param name="HiddenFill">Filling on the hidden page.</param>
    /// <param name="Title">What the title's own drawing takes.</param>
    private sealed record Costs(TitlePace Title, int PixelsInByte, double Cell, double Tiles, double Letter, double Point, double Dot, double Page, Cost Fill, Cost HiddenFill, Cost Invert,
        Cost Copy, Cost Scroll, Cost Row, Cost Column, Cost Picture, Cost Mirrored, Cost Masked, Cost MirroredMasked);

    private static readonly Costs Ega = new(new(0.02546, 0.000276, 0.0001428, 0.0555), 8, 0.2976, 23.5, 0.407, 0.083, 0.038, 59.8, Fill: new(0.05, 0.0353, 0.00132), HiddenFill: new(0.1, 0.107, 0.00527),
        Invert: new(0, 0, 0.0118), Copy: new(0, 0.1307, 0.00483), Scroll: new(0, 0, 0.0123), Row: new(0.1, 0, 0.0045), Column: new(0.026, 0.0272, 0),
        Picture: new(0, 0.0431, 0.0048), Mirrored: new(0, 0.0405, 0.0394), Masked: new(0.066, 0.0281, 0.0364), MirroredMasked: new(0.06, 0.0493, 0.0771));
    private static readonly Costs Cga = new(new(0.0266, 0.0001907, 0.0000562, 0.0286), 4, 0.4179, 18.7, 0.2, 0.028, 0.0245, 13.7, Fill: new(0.034, 0.017, 0.00106), HiddenFill: new(0.02, 0.0169, 0.0005),
        Invert: new(0, 0.017, 0.0028), Copy: new(0, 0.0248, 0.0008), Scroll: new(0, 0, 0.00209), Row: new(0.05, 0, 0.00103), Column: new(0.014, 0.0155, 0),
        Picture: new(0, 0.0147, 0.0004), Mirrored: new(0, 0.0078, 0.0098), Masked: new(0.061, 0.0084, 0.0084), MirroredMasked: new(0.173, 0, 0.0268));
    private static readonly Costs Tandy = new(new(0.01833, 0.0001914, 0.0000567, 0.032), 2, 0.4692, 18.4, 0.31, 0.029, 0.026, 27.5, Fill: new(0.046, 0.0196, 0.00103), HiddenFill: new(0.07, 0.0168, 0.0005),
        Invert: new(0.02, 0.0168, 0.0028), Copy: new(0.01, 0.016, 0.00109), Scroll: new(0, 0, 0.00186), Row: new(0.048, 0, 0.001), Column: new(0.014, 0.0166, 0),
        Picture: new(0, 0.0161, 0.00042), Mirrored: new(0, 0.0079, 0.0076), Masked: new(0.0635, 0.0129, 0.0098), MirroredMasked: new(0.227, -0.0103, 0.0126));

    /// <summary>What the program does for each drawing operation besides the driver's part.</summary>
    private const double Calling = 0.02;
    /// <summary>Searches: a step from one cell to the next, a look at a cell, the view, the loaded map, a lamp, the creatures and things, what is heard, the party's numbers.</summary>
    private const double SearchStep = 0.0292, SearchCell = 0.0697, Sight = 0.92, Map = 50, Lamp = 0.8, Objects = 2, Surroundings = 5, Party = 4.5;

    private readonly Costs costs = adapter switch { Ultima5Adapter.Cga => Cga, Ultima5Adapter.Tandy => Tandy, _ => Ega };
    private int page;

    internal TitlePace Title => costs.Title;

    /// <summary>The seconds that an event keeps the program busy. The order of events matters: they choose the page that is drawn on.</summary>
    internal double SecondsOf(Ultima5Event value) => value switch
    {
        Ultima5ViewEvent view => view.Cells.Count(cell => cell != Ultima5ViewEvent.Hidden) * costs.Cell,
        Ultima5CharacterEvent => costs.Letter,
        Ultima5WorkEvent work => work.Work switch
        {
            Ultima5Work.Sight => Sight + work.Steps * SearchStep + work.Cells * SearchCell,
            Ultima5Work.Light => Map + work.Lamps * Lamp + work.Steps * SearchStep + work.Cells * SearchCell,
            Ultima5Work.Objects => Objects,
            Ultima5Work.Party => Party,
            _ => Surroundings
        },
        Ultima5DrawEvent drawing => Calling + Drawing(drawing.Operation, drawing.Numbers),
        _ => 0
    } / 1000;

    private double Drawing(Ultima5Drawing operation, int[] n)
    {
        switch (operation)
        {
            case Ultima5Drawing.Page:
                page = n[0];
                return 0;
            case Ultima5Drawing.Area when n[4] != 0: return Area(costs.Invert);
            case Ultima5Drawing.Area: return Area(page == 0 ? costs.Fill : costs.HiddenFill);
            case Ultima5Drawing.CopyArea: return Area(costs.Copy);
            case Ultima5Drawing.Scroll: return Area(costs.Scroll);
            case Ultima5Drawing.CopyPage: return costs.Page;
            case Ultima5Drawing.Row: return costs.Row.Of(1, Bytes(Math.Min(n[0], n[2]), Math.Max(n[0], n[2])));
            case Ultima5Drawing.Column: return costs.Column.Of(n[2] - n[1] + 1, 1);
            case Ultima5Drawing.Point: return costs.Point;
            case Ultima5Drawing.Line: return (Math.Max(Math.Abs(n[2] - n[0]), Math.Abs(n[3] - n[1])) + 1) * costs.Dot;
            case Ultima5Drawing.Tile: return costs.Cell;
            case Ultima5Drawing.Flow: return n.Length == 0 ? costs.Tiles : costs.Cell;
            case Ultima5Drawing.Sprite or Ultima5Drawing.Mirrored:
                var picture = sizeOf((Ultima5PictureFile)n[0], n[1]);
                var cost = (operation == Ultima5Drawing.Mirrored, picture.Mask is null) switch
                {
                    (false, true) => costs.Picture,
                    (true, true) => costs.Mirrored,
                    (false, false) => costs.Masked,
                    _ => costs.MirroredMasked
                };
                var rows = Math.Min(n[4] + picture.Height, Ultima5Screen.Height - 1) - Math.Max(n[4], 0);
                return cost.Of(Math.Max(rows, 0), Bytes(0, picture.Width - 1));
            default: return 0;
        }

        double Area(Cost cost) => cost.Of(n[3] - n[1] + 1, Bytes(n[0], n[2]));
        int Bytes(int left, int right) => right / costs.PixelsInByte - left / costs.PixelsInByte + 1;
    }
}
