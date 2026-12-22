using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>The steps between Minax's death and the last credits page (docs/re/ultima2/pc98-ending.md).</summary>
internal enum Ultima2Pc98EndingStep { Tremor, Message, MapRestore, Collapse, Loading, Startup, Reveal, Pages }

/// <summary>
/// The PC-9801 ending's order and pace. Disk and drawing times are those of a PC-9801RS running from the original
/// floppy disk, measured in MAME's emulated time. Everything is silent from the end of the collapse until
/// <see cref="Ultima2Pc98EndingStep.Startup"/>, where song 7 starts and then loops for good.
/// </summary>
internal sealed class Ultima2Pc98EndingSequence
{
    internal const int Columns = 19;
    internal const int Rows = 9;
    internal const int Cells = Columns * Rows;
    internal const int PictureRows = 400;
    internal const int PageCount = 11;
    internal const int TremorCues = 10;
    internal static readonly TimeSpan TremorTime = TimeSpan.FromSeconds(1.745);
    // With sound off, waits of three and of one timer count take the effects' place.
    internal static readonly TimeSpan MutedTremorTime = TremorTime +
        Ultima2Pc98Effects.Duration(Ultima2Pc98SoundEvent.MinaxDefeated, muted: true) -
        Ultima2Pc98Effects.Duration(Ultima2Pc98SoundEvent.MinaxDefeated);
    internal static readonly TimeSpan MapRestoreTime = TimeSpan.FromSeconds(0.071);
    internal static readonly TimeSpan CellTime = TimeSpan.FromSeconds(0.015123);
    internal static readonly TimeSpan MutedCellTime = CellTime +
        Ultima2Pc98Effects.Duration(Ultima2Pc98SoundEvent.CastleTileCollapses, muted: true) -
        Ultima2Pc98Effects.Duration(Ultima2Pc98SoundEvent.CastleTileCollapses);
    internal static readonly TimeSpan LoadTime = TimeSpan.FromSeconds(1.615);
    internal static readonly TimeSpan StartupTime = TimeSpan.FromSeconds(2.040);

    // One page's hold is 200 waits of four timer periods at divisor 0xD649, plus the wait routine's own overhead and
    // the time to print the captions. The fifth picture prints none.
    private const double Hold = 22.04;
    private const double HoldWithoutText = 21.99;

    // The next picture is read into the hidden page while the present one stays up, then both change at once.
    private static readonly TimeSpan[] PageTimes = new[]
        { Hold + 1.584, Hold + 1.504, Hold + 1.550, Hold + 1.250, HoldWithoutText, Hold, Hold, Hold, Hold, Hold }
        .Select(TimeSpan.FromSeconds).ToArray();

    // Time since the first blue row against the rows drawn in the blue, red and green planes together. The flat
    // stretches are disk reads.
    private static readonly (double Time, int Rows)[] RevealPoints =
    [
        (0, 0), (0.087, 240), (0.366, 250), (0.415, 400), (0.469, 580), (0.739, 590), (0.818, 800), (0.837, 880),
        (1.110, 890), (1.194, 1080), (1.329, 1090), (1.364, 1200)
    ];

    private readonly int[] order;
    private readonly TimeSpan tremorTime;
    private readonly TimeSpan cellTime;
    private TimeSpan elapsed;
    private int drawnRows;

    internal Ultima2Pc98EndingSequence(Random random, bool muted = false)
    {
        tremorTime = muted ? MutedTremorTime : TremorTime;
        cellTime = muted ? MutedCellTime : CellTime;
        // The original swaps each cell in turn with one drawn from the whole list.
        order = Enumerable.Range(0, Cells).ToArray();
        for (var index = 0; index < Cells; index++)
        {
            var other = random.Next(Cells);
            (order[index], order[other]) = (order[other], order[index]);
        }
    }

    internal Ultima2Pc98EndingStep Step { get; private set; }

    /// <summary>The map squares already black, as row times 19 plus column, in the order they went.</summary>
    internal ReadOnlySpan<int> BlackCells => order.AsSpan(0, blackCount);
    private int blackCount;

    /// <summary>The page on the screen once <see cref="Step"/> is <see cref="Ultima2Pc98EndingStep.Pages"/>.</summary>
    internal int Page { get; private set; }

    /// <summary>Rows of the first picture visible in one colour plane: blue 0, red 1, green 2.</summary>
    internal int RevealedRows(int plane) => Step switch
    {
        Ultima2Pc98EndingStep.Pages => PictureRows,
        Ultima2Pc98EndingStep.Reveal => Math.Clamp(drawnRows - plane * PictureRows, 0, PictureRows),
        _ => 0
    };

    /// <summary>Moves on by <paramref name="time"/> and returns whether the picture changed.</summary>
    internal bool Advance(TimeSpan time)
    {
        elapsed += time;
        var changed = false;
        while (StepOnce())
            changed = true;
        if (Step == Ultima2Pc98EndingStep.Collapse)
        {
            var count = Math.Min(Cells, (int)(elapsed / cellTime) + 1);
            changed |= count != blackCount;
            blackCount = count;
        }
        else if (Step == Ultima2Pc98EndingStep.Reveal)
        {
            var rows = RowsAt(elapsed.TotalSeconds);
            changed |= rows != drawnRows;
            drawnRows = rows;
        }
        return changed;
    }

    /// <summary>Return or Space closes the message window. No other step reads the keyboard.</summary>
    internal bool Acknowledge()
    {
        if (Step != Ultima2Pc98EndingStep.Message)
            return false;
        Enter(Ultima2Pc98EndingStep.MapRestore);
        elapsed = TimeSpan.Zero;
        return true;
    }

    private bool StepOnce()
    {
        TimeSpan? length = Step switch
        {
            Ultima2Pc98EndingStep.Tremor => tremorTime,
            Ultima2Pc98EndingStep.MapRestore => MapRestoreTime,
            Ultima2Pc98EndingStep.Collapse => cellTime * Cells,
            Ultima2Pc98EndingStep.Loading => LoadTime,
            Ultima2Pc98EndingStep.Startup => StartupTime,
            Ultima2Pc98EndingStep.Reveal => TimeSpan.FromSeconds(RevealPoints[^1].Time),
            Ultima2Pc98EndingStep.Pages when Page < PageTimes.Length => PageTimes[Page],
            _ => null
        };
        if (length is not { } end || elapsed < end)
            return false;
        elapsed -= end;
        if (Step == Ultima2Pc98EndingStep.Pages)
            Page++;
        else
            Enter(Step + 1);
        return true;
    }

    private void Enter(Ultima2Pc98EndingStep step)
    {
        Step = step;
        if (step > Ultima2Pc98EndingStep.Collapse)
            blackCount = Cells;
    }

    private static int RowsAt(double time)
    {
        var next = Array.FindIndex(RevealPoints, point => point.Time > time);
        if (next < 0)
            return RevealPoints[^1].Rows;
        var (startTime, startRows) = RevealPoints[next - 1];
        var (endTime, endRows) = RevealPoints[next];
        return startRows + (int)((time - startTime) / (endTime - startTime) * (endRows - startRows));
    }
}
