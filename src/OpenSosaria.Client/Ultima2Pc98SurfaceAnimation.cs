using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>Pictures the PC-9801 edition draws over the target of an attack.</summary>
internal enum Ultima2Pc98Mark { None, Swing, Burst, TimeDoor, Ground }

/// <summary>When the PC-9801 edition rotates its water and fire and changes its figures' frames.</summary>
/// <remarks>See docs/re/ultima2/pc98-surface.md. The input loop calls the routine once per pass and every
/// second call animates. A redraw after a turn puts the figures back in their first frame.</remarks>
internal sealed class Ultima2Pc98SurfaceAnimation(Func<bool>? roll = null)
{
    internal const int Columns = 19;
    internal const int Rows = 9;
    internal const int TileRows = 32;
    // Timer divisor D649 hex at 1.9968 MHz, twice per count.
    internal static readonly TimeSpan TimerCount = TimeSpan.FromSeconds(2.0 * 0xD649 / 1_996_800);
    /// <summary>The input loop's three timer counts and its own work without a redraw (PC-9801RS).</summary>
    internal static readonly TimeSpan InputWait = TimerCount * 3 + TimeSpan.FromMilliseconds(0.5);
    // PC-9801RS milliseconds, fitted to live measurements.
    private const double PlainTile = 0.304;
    private const double MaskedTile = 0.987;
    private const double IdleScan = 1.84;
    private const double RedrawScan = 6.3;
    private readonly Func<bool> roll = roll ?? (() => Random.Shared.Next(2) != 0);
    private readonly bool[] secondFrames = new bool[Columns * Rows];
    private readonly Ultima2Pc98SurfaceCell?[] drawn = new Ultima2Pc98SurfaceCell?[Columns * Rows];
    private bool animateNext = true;
    private bool guardFrame;
    private int planet = -1;

    /// <summary>How many rows the water and fire have moved down.</summary>
    internal int Rotation { get; private set; }

    internal bool SecondFrame(int column, int row) => secondFrames[row * Columns + column];

    /// <summary>One pass of the input loop. Returns the time the drawing takes.</summary>
    internal TimeSpan Poll(IReadOnlyList<byte> view)
    {
        var animate = animateNext;
        animateNext = !animateNext;
        if (!animate)
            return TimeSpan.Zero;
        Rotation = (Rotation + 1) % TileRows;
        guardFrame = !guardFrame;
        var milliseconds = IdleScan;
        for (var row = 0; row < Rows; row++)
        for (var column = 0; column < Columns; column++)
        {
            var cell = Ultima2Pc98SurfaceTiles.At(view, column, row);
            if (cell.Ground is Ultima2Pc98SurfaceTiles.Water or Ultima2Pc98SurfaceTiles.Fire)
                milliseconds += TileTime(cell);
            if (!Ultima2Pc98SurfaceTiles.HasTwoFrames(cell))
                continue;
            secondFrames[row * Columns + column] = cell.Actor == Ultima2Pc98SurfaceTiles.Guard ? guardFrame : roll();
            milliseconds += MaskedTile;
        }
        return TimeSpan.FromMilliseconds(milliseconds);
    }

    /// <summary>The redraw of changed cells that ends a turn or a flight step. Returns the time it takes.</summary>
    internal TimeSpan Redraw(IReadOnlyList<byte> view)
    {
        // Travel between planets reads the terrain pictures from disk again.
        var next = (view as Ultima2SurfaceView)?.Planet ?? planet;
        if (next != planet)
            Rotation = 0;
        planet = next;
        var milliseconds = RedrawScan;
        for (var index = 0; index < drawn.Length; index++)
        {
            var cell = Ultima2Pc98SurfaceTiles.At(view, index % Columns, index / Columns);
            if (drawn[index] != cell || secondFrames[index])
                milliseconds += TileTime(cell);
            drawn[index] = cell;
        }
        Array.Clear(secondFrames);
        return TimeSpan.FromMilliseconds(milliseconds);
    }

    internal void Restart()
    {
        Array.Clear(secondFrames);
        Array.Clear(drawn);
        animateNext = true;
        guardFrame = false;
        Rotation = 0;
        planet = -1;
    }

    private static double TileTime(Ultima2Pc98SurfaceCell cell) =>
        cell.Coast != 0 || cell.Actor != 0 ? MaskedTile : PlainTile;
}
