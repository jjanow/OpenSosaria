namespace OpenSosaria.Data;

/// <summary>The Vitesse startup plates, in the order the startup cycle shows them.</summary>
public enum Ultima1IigsPlate
{
    Publisher,
    Association,
    Title,
    Credits
}

/// <summary>
/// The Vitesse startup plate cycle (iigs-presentation.md, startup plates). Times are 60 Hz heartbeat ticks.
/// </summary>
public static class Ultima1IigsStartup
{
    public const int PublisherTicks = 180;
    public const int AssociationTicks = 180;
    public const int TitleTicks = 420;
    public const int CreditsTicks = 600;

    /// <summary>How long a plate stays up before the next one.</summary>
    public static int Duration(Ultima1IigsPlate plate) => plate switch
    {
        Ultima1IigsPlate.Publisher => PublisherTicks,
        Ultima1IigsPlate.Association => AssociationTicks,
        Ultima1IigsPlate.Title => TitleTicks,
        _ => CreditsTicks
    };

    /// <summary>
    /// The plate on screen <paramref name="tick"/> ticks after the cycle started. A pack without the
    /// association plate skips that stage.
    /// </summary>
    public static Ultima1IigsPlate PlateAt(long tick, bool hasAssociation = true)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        Ultima1IigsPlate[] order = hasAssociation
            ? [Ultima1IigsPlate.Publisher, Ultima1IigsPlate.Association, Ultima1IigsPlate.Title, Ultima1IigsPlate.Credits]
            : [Ultima1IigsPlate.Publisher, Ultima1IigsPlate.Title, Ultima1IigsPlate.Credits];
        var remaining = tick % order.Sum(Duration);
        foreach (var plate in order)
        {
            if (remaining < Duration(plate))
                return plate;
            remaining -= Duration(plate);
        }
        throw new InvalidOperationException("Unreachable plate cycle position.");
    }
}

/// <summary>The Vitesse ending picture's palette fade (iigs-presentation.md, death and ending pictures).</summary>
public static class Ultima1IigsEnding
{
    /// <summary>Ticks the picture holds its first palette before the fade starts.</summary>
    public const int HoldTicks = 180;
    public const int FadeSteps = 16;
    public const int FadeStepTicks = 10;

    /// <summary>Ticks after the picture appears at which the last fade step shows the text palette.</summary>
    public const int FadeEndTicks = HoldTicks + FadeSteps * FadeStepTicks;

    /// <summary>The fade step on screen <paramref name="tick"/> ticks after the picture appeared (0 = first palette).</summary>
    public static int StepAt(long tick) =>
        tick < HoldTicks ? 0 : (int)Math.Min(FadeSteps, (tick - HoldTicks) / FadeStepTicks);

    /// <summary>
    /// One fade step between two palettes, each a 24-bit RGB colour whose components repeat a 4-bit value.
    /// Each 4-bit component becomes from + floor((to - from) * step / 16).
    /// </summary>
    public static uint[] Blend(IReadOnlyList<uint> from, IReadOnlyList<uint> to, int step)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(step);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(step, FadeSteps);
        if (from.Count != to.Count)
            throw new ArgumentException("The two palettes differ in length.", nameof(to));
        var colors = new uint[from.Count];
        for (var i = 0; i < colors.Length; i++)
        {
            uint color = 0;
            for (var shift = 16; shift >= 0; shift -= 8)
            {
                var start = (int)(from[i] >> shift & 0xff) / 17;
                var end = (int)(to[i] >> shift & 0xff) / 17;
                // The arithmetic shift rounds a negative difference down, as the original does.
                var value = (start + ((end - start) * step >> 4)) & 0xf;
                color |= (uint)(value * 17) << shift;
            }
            colors[i] = color;
        }
        return colors;
    }
}

/// <summary>The Vitesse top-view animations (iigs-presentation.md, flight art). Times are heartbeat ticks.</summary>
public static class Ultima1IigsFlightAnimation
{
    public const int FirstStarPulse = 35;
    public const int StarPulseFrames = 6;
    public const int StarPulseTicks = 10;
    public const int StationLights = 41;
    public const int StationBlinkTicks = 20;

    /// <summary>Flame redraws added by each thrust command.</summary>
    public const int FlameRedrawsPerThrust = 8;

    /// <summary>The top view redraws the player's ship once per this many ticks.</summary>
    public const int ShipRedrawTicks = 6;

    /// <summary>
    /// The tick at which the player's flame goes out after a thrust at <paramref name="tick"/>. A thrust restarts
    /// the ship's redraw timer, so the redraws still owed by an earlier thrust run on from it.
    /// </summary>
    public static long FlameEnd(long tick, long previousEnd)
    {
        var owed = previousEnd > tick ? (previousEnd - tick + ShipRedrawTicks - 1) / ShipRedrawTicks : 0;
        return tick + (owed + FlameRedrawsPerThrust) * ShipRedrawTicks;
    }

    /// <summary>The star's pulse state <paramref name="tick"/> ticks after the sector was drawn (0 = plain sprite).</summary>
    public static int StarPhase(long tick) => (int)(tick / StarPulseTicks % StarPulseFrames);

    /// <summary>Whether the station shows its lit frame <paramref name="tick"/> ticks after the sector was drawn.</summary>
    public static bool StationLit(long tick) => tick / StationBlinkTicks % 2 == 1;

    /// <summary>
    /// Builds the frames the screen shows when difference sprites are drawn over a base sprite by
    /// exclusive-or without erasing: frame 0 is the base, frame n adds the first n differences.
    /// All sprites are cells of the sheet, aligned at their top-left corners.
    /// </summary>
    public static Ultima1IndexedArt Accumulate(Ultima1IigsSpriteSheet sheet, int baseSprite, int firstDifference, int count)
    {
        var cells = sheet.Cells;
        var cellSize = cells.Width * cells.Height;
        if (baseSprite < 0 || baseSprite >= cells.Frames || firstDifference < 0 || count < 0 ||
            firstDifference + count > cells.Frames)
            throw new ArgumentOutOfRangeException(nameof(firstDifference), "Sprite outside the flight sheet.");
        var source = cells.Pixels.Span;
        var pixels = new byte[cellSize * (count + 1)];
        source.Slice(baseSprite * cellSize, cellSize).CopyTo(pixels);
        for (var frame = 1; frame <= count; frame++)
        {
            var difference = source.Slice((firstDifference + frame - 1) * cellSize, cellSize);
            for (var i = 0; i < cellSize; i++)
                pixels[frame * cellSize + i] = (byte)(pixels[(frame - 1) * cellSize + i] ^ difference[i]);
        }
        return new Ultima1IndexedArt(cells.Width, cells.Height, count + 1, pixels) { Palette = cells.Palette };
    }
}
