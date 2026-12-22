using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// Noise of the title: two-byte waves that follow one another while the picture is put together. An empty place is
/// passed over, but takes its time.
/// </summary>
internal sealed record Ultima3AmigaNoise((byte First, byte Second)[] Waves, int Period, double Seconds);

/// <summary>
/// The title of the Amiga edition. A key ends it, and the finished picture appears. The times are counted from the
/// program's memory accesses, not measured. See docs/re/ultima3/amiga-title.md.
/// </summary>
internal sealed class Ultima3AmigaTitle(Ultima3AmigaScreen screen, Ultima3AmigaArt art, Func<bool> keyPending) : IUltima3Title
{
    /// <summary>Clocks of the 7.16 MHz Amiga for a unit of the title's delay and a pass of each dissolve. [~]</summary>
    private const int WaitClocks = 15_672, ExodusPassClocks = 480_000, UltimaPassClocks = 238_000;
    private const double AmigaClockRate = 7_159_090;
    private const int BlastEffect = 0x14;
    private const byte SignatureColor = 1;
    private const int SignatureLeft = 0x17, SignatureBottom = 0xC3;
    private const int FirstShortPeriod = 0x7C, PeriodStep = 4;
    /// <summary>Pieces of the picture and where they go: the frame, the grass and the party at rest.</summary>
    private static readonly (Ultima3AmigaRectangle From, int Left, int Top)[] frame =
    [
        (new(0x130, 0xC0, 0x137, 0xC7), 0, 0xC0), (new(8, 0, 0x137, 7), 8, 0xC0), (new(0x138, 8, 0x13F, 0xBF), 0, 8),
        (new(0, 0, 0x13F, 7), 0, 0), (new(0x138, 8, 0x13F, 0xC7), 0x138, 8), (new(8, 0x83, 0x137, 0x97), 8, 0x9E),
        (new(0, 0xA3, 0x5A, 0xB3), 0x72, 0xAF)
    ];
    private static readonly Ultima3AmigaRectangle by = new(0, 0xC, 0x18, 0x15), credit = new(8, 0x4F, 0x137, 0x55),
        blankLine = new(8, 0x9E, 0x137, 0xA3);
    private const int ByLeft = 0x50, ByTop = 0x88, CreditTop = 0x97;
    /// <summary>The corners of four steps, the blow and what is left of the dragon's foes.</summary>
    private static readonly (int Left, int Top)[] figures = [(0, 0xA3), (0, 0xB7), (0x60, 0xA3), (0x60, 0xB7), (0xC0, 0xB7), (0xC0, 0xA3)];
    private const int FigureRight = 0x5A, FigureBottom = 0x10, FigureLeft = 0x72, FigureTop = 0xAF;
    private byte low = 0xE3, high = 0x9D;

    public IEnumerable<Ultima3TitleStep> Play()
    {
        (low, high) = (0xE3, 0x9D);
        screen.Clear();
        foreach (var (from, left, top) in frame)
            screen.CopyRectangle(art.Picture, from, left, top);
        screen.KeepPicture();
        foreach (var step in Scenes())
        {
            yield return step;
            if (keyPending())
                break;
        }
        Finish();
    }

    /// <summary>The finished picture, whose frame the party program and the game use.</summary>
    public void Finish()
    {
        screen.Clear();
        foreach (var (from, left, top) in frame.SkipLast(1))
            screen.CopyRectangle(art.Picture, from, left, top);
        Reveal(4, 0x0C, 33, 67, null, null);
        Reveal(7, 0x58, 26, 43, null, null);
        screen.CopyRectangle(art.Picture, by, ByLeft, ByTop);
        for (var at = 0; at < art.Signature.Length; at += 2)
            DrawPoint(at);
        screen.CopyRectangle(art.Picture, blankLine, 8, CreditTop);
        const int walked = 24;
        DrawFigures(figures.Length - 1, FigureLeft + walked);
        screen.KeepPicture();
    }

    private IEnumerable<Ultima3TitleStep> Scenes()
    {
        const int thresholds = 256;
        for (var threshold = 0; threshold < thresholds; threshold += 4)
            yield return Dissolve(4, 0x0C, 33, 67, threshold, ExodusPassClocks);
        Reveal(4, 0x0C, 33, 67, null, null);
        yield return Wait(9);
        for (var threshold = 0; threshold < thresholds; threshold += 2)
            yield return Dissolve(7, 0x58, 26, 43, threshold, UltimaPassClocks);
        Reveal(7, 0x58, 26, 43, null, null);
        yield return Wait(4);
        screen.CopyRectangle(art.Picture, by, ByLeft, ByTop);
        yield return Wait(0x31);
        for (var at = 0; at < art.Signature.Length; at += 2)
        {
            DrawPoint(at);
            yield return Wait(3);
        }
        yield return Wait(0x63);
        screen.CopyRectangle(art.Picture, credit, 8, CreditTop);
        var x = FigureLeft;
        foreach (var (steps, forward) in new[] { (8, true), (6, false), (11, true) })
            for (var step = 0; step < steps; step++)
            {
                for (var pose = 0; pose < 4; pose++)
                {
                    DrawFigures(forward ? pose : 3 - pose, x);
                    yield return Wait(0x19);
                }
                x += forward ? 2 : -2;
            }
        DrawFigures(0, x);
        yield return Wait(0xC8);
        x -= 2;
        DrawFigures(4, x);
        yield return Wait(0xC8) with { Effect = BlastEffect };
        DrawFigures(5, x);
        yield return Wait(0xC8);
        screen.CopyRectangle(art.Picture, blankLine, 8, CreditTop);
    }

    private static long Clocks(double amigaClocks) => (long)(amigaClocks / AmigaClockRate * Ultima1DosAudio.ClockRate);
    private static Ultima3TitleStep Wait(int units) => new(Clocks((units + 1) * (double)WaitClocks));

    private Ultima3TitleStep Dissolve(int column, int top, int columns, int rows, int threshold, int clocks)
    {
        var waves = new List<(byte, byte)>();
        Reveal(column, top, columns, rows, threshold, waves);
        return new(Clocks(clocks), Noise: new([.. waves], FirstShortPeriod + PeriodStep * threshold, clocks / AmigaClockRate));
    }

    /// <summary>
    /// Copies the places of eight pixels whose random number is up to the threshold and blacks out the others. An empty
    /// place takes no number. Without a threshold everything is copied.
    /// </summary>
    private void Reveal(int column, int top, int columns, int rows, int? threshold, List<(byte, byte)>? waves)
    {
        const int step = 0x1D, size = Ultima3Screen.CellSize;
        for (var row = top; row < top + rows; row++)
        for (var place = column; place < column + columns; place++)
        {
            var from = row * Ultima3Screen.Width + place * size;
            var pixels = art.Picture.AsSpan(from, size);
            var shown = true;
            if (threshold is { } limit && pixels.ContainsAnyExcept((byte)0))
            {
                low += step;
                (low, high) = ((byte)(low + high), low);
                waves?.Add((low, high));
                shown = low <= limit;
            }
            for (var x = 0; x < size; x++)
                screen.Set(place * size + x, row, shown ? pixels[x] : (byte)0);
        }
    }

    private void DrawPoint(int at)
    {
        var (x, y) = (SignatureLeft + art.Signature[at], SignatureBottom - art.Signature[at + 1]);
        screen.Set(x, y, SignatureColor);
        screen.Set(x + 1, y, SignatureColor);
    }

    private void DrawFigures(int pose, int left)
    {
        var (x, y) = figures[pose];
        screen.CopyRectangle(art.Picture, new(x, y, x + FigureRight, y + FigureBottom), left, FigureTop);
    }
}
