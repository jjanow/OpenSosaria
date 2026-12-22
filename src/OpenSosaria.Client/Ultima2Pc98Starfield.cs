namespace OpenSosaria.Client;

/// <summary>
/// The PC-9801 space view: 64 stars leaving a cross-shaped reticle, on a grid of two by two pixel points. It is only a
/// picture. The DOS rules keep their own starfield, whose random numbers decide where a warp ends.
/// </summary>
internal sealed class Ultima2Pc98Starfield
{
    internal const int Width = 320;
    internal const int Height = 160;
    internal const int LaunchTrailPolls = 128;
    internal const int LaunchSweepPolls = 192;
    internal const int WarpPreparationPolls = 128;
    private const int StarCount = 64;
    private const int Edge = 10;
    private const int Right = 309;
    private const int Bottom = 149;
    private const int ReticleRadius = 6;
    private const ushort Seed = 0x7B0;
    private const ushort RandomStep = 0x9248;
    private readonly (int X, int Y)[] stars = new (int, int)[StarCount];
    private readonly bool[] lit = new bool[Width * Height];
    private ushort random;

    internal static (int X, int Y) Ahead => (160, 80);
    internal (int X, int Y) Center { get; private set; } = Ahead;
    internal bool this[int x, int y] => lit[y * Width + x];

    internal Ultima2Pc98Starfield()
    {
        Reseed();
        for (var index = 0; index < StarCount; index++)
            stars[index] = NewStar();
    }

    /// <summary>Restarts the random numbers. The stars stay where they are.</summary>
    internal void Reseed() => random = Seed;

    internal void Steer((int X, int Y) center)
    {
        Reticle(false);
        Center = center;
    }

    /// <summary>Moves every star outward once. A poll that does not erase leaves the hyperwarp trails.
    /// Returns when each departing star left, as a share of the poll.</summary>
    internal IReadOnlyList<double> Poll(bool erase)
    {
        List<double> departures = [];
        Reticle(true);
        for (var index = 0; index < StarCount; index++)
        {
            var star = stars[index];
            var x = Outward(star.X, Center.X);
            var y = Outward(star.Y, Center.Y);
            if (erase)
                lit[star.Y * Width + star.X] = false;
            if (x is < Edge or > Right || y is < Edge or > Bottom)
            {
                stars[index] = NewStar(); // It appears on the next poll.
                departures.Add((double)index / StarCount);
            }
            else
            {
                lit[y * Width + x] = true;
                stars[index] = (x, y);
            }
        }
        return departures;
    }

    private void Reticle(bool on)
    {
        for (var offset = -ReticleRadius; offset <= ReticleRadius; offset++)
        {
            lit[(Center.Y + offset) * Width + Center.X] = on;
            lit[Center.Y * Width + Center.X + offset] = on;
        }
    }

    private static int Outward(int position, int center) => position >= center
        ? position + (position - center) / 16 + 1
        : position - (center - position) / 16 - 1;

    private (int X, int Y) NewStar()
    {
        var x = NextRandom(300) + Edge;
        return (x, NextRandom(140) + Edge);
    }

    private int NextRandom(int count)
    {
        random = ushort.RotateRight((ushort)(random + RandomStep), 3);
        return (random & 0x3FF) % count;
    }
}
