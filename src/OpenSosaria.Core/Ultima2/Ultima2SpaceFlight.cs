namespace OpenSosaria.Core;

public readonly record struct Ultima2SpaceCoordinates(int Xeno, int Yako, int Zabo);

public enum Ultima2SpacePhase { Orbit, HyperspaceInput, Landing }

public sealed record Ultima2SpaceState(Ultima2SpacePhase Phase, Ultima2SpaceCoordinates Coordinates,
    int OrbitPlanet, int Fuel, int DigitsEntered, (int X, int Y) ViewCenter, bool OffCourse);

public sealed record Ultima2WarpFrame(IReadOnlyList<(int X, int Y)> Pixels, IReadOnlyList<int> SpeakerDivisors,
    int DelayCount, bool Sweep, bool Trails);

internal enum Ultima2SpaceMessage
{
    BoardRocket, BoardRefused, LaunchRefused, LaunchRocket, Exploded, HyperWhat, NoFuel,
    Xeno, Yako, Zabo, Warp, OffCourse, Sun, DeepSpace, Orbit, LandingRequested, LandingDenied,
    LandingApproach, Left, Right, Climb, Dive
}

public sealed record Ultima2SpaceRules(Ultima2SpaceCoordinates[] Planets, Dictionary<string, string> Messages,
    string[] PlanetNames)
{
    internal string? Message(Ultima2SpaceMessage message) => Messages.GetValueOrDefault(message.ToString());
}

/// <summary>The independent DOS starfield determines the navigation error after a warp.</summary>
internal sealed class Ultima2SpaceFlight
{
    internal const int DeepSpace = 10;
    private const int StarCount = 64;
    private const int Width = 256;
    private const int Height = 128;
    private const int ReticleRadius = 3;
    private readonly Func<byte> worldRandom;
    private readonly (int X, int Y)[] stars = new (int, int)[StarCount];
    private readonly HashSet<(int X, int Y)> litPixels = [];
    private readonly int[] speakerDivisors = new int[StarCount];
    private List<Ultima2WarpFrame> warpFrames = [];
    public IReadOnlyList<(int X, int Y)> Stars => Array.AsReadOnly(stars);
    public IReadOnlyList<(int X, int Y)> LitPixels => Array.AsReadOnly(litPixels.ToArray());
    public IReadOnlyList<int> SpeakerDivisors => Array.AsReadOnly(speakerDivisors);
    private int firstRandom;
    private int secondRandom;
    private bool tonePlaying;
    private int toneCountdown;
    private int toneDivisor;
    public Ultima2SpaceCoordinates Coordinates { get; private set; }
    public int OrbitPlanet { get; set; }
    public bool OffCourse { get; private set; }
    public Ultima2SpacePhase Phase { get; set; }
    public int DigitsEntered { get; private set; }
    public (int X, int Y) ViewCenter { get; private set; } = (Width / 2, Height / 2);

    public Ultima2SpaceFlight(Ultima2SpaceCoordinates origin, Func<byte> worldRandom)
    {
        this.worldRandom = worldRandom;
        Coordinates = origin;
        ResetRandom();
        for (var i = stars.Length - 1; i >= 0; i--)
            stars[i] = NewStar();
    }

    public void ResetHeading() => SetHeading((Width / 2, Height / 2));

    public void Steer(Ultima2SurfaceCommand command) => SetHeading(command switch
    {
        Ultima2SurfaceCommand.North => (Width / 2, 16),
        Ultima2SurfaceCommand.South => (Width / 2, 111),
        Ultima2SurfaceCommand.East => (223, Height / 2),
        Ultima2SurfaceCommand.West => (32, Height / 2),
        _ => (Width / 2, Height / 2)
    });

    private void SetHeading((int X, int Y) center)
    {
        Reticle(lit: false);
        ViewCenter = center;
    }

    public void BeginCoordinates()
    {
        ResetHeading();
        DigitsEntered = 0;
        Phase = Ultima2SpacePhase.HyperspaceInput;
    }

    public void EnterDigit(int digit)
    {
        Coordinates = DigitsEntered switch
        {
            0 => Coordinates with { Xeno = digit },
            1 => Coordinates with { Yako = digit },
            2 => Coordinates with { Zabo = digit },
            _ => throw new InvalidOperationException("All coordinates are entered.")
        };
        DigitsEntered++;
    }

    public void Warp(int fuel, bool initialLaunch)
    {
        warpFrames = [];
        ViewCenter = (Width / 2, Height / 2);
        if (!initialLaunch)
        {
            ResetRandom();
            Poll(126, frames: warpFrames, delayStart: 128, delayStep: -1);
            ResetRandom();
            Poll(64, frames: warpFrames, delayStart: 2);
        }
        ResetRandom();
        toneDivisor = 0x2200;
        tonePlaying = true;
        Poll(128, varyTone: false, eraseOld: false, frames: warpFrames, delayStart: 0, sweepStep: -1);
        ResetRandom();
        Poll(128, varyTone: false, frames: warpFrames, delayStart: 1, sweepStep: 1);
        tonePlaying = true;
        toneCountdown = 1;
        Poll(63, frames: warpFrames, delayStart: 2, delayStep: 2);

        // The chosen DOS rule tests the low two bits of its packed decimal fuel count.
        OffCourse = (fuel % 10 & 3) == 3;
        if (OffCourse)
            Coordinates = new(NextRandom() & 7, NextRandom() & 7, NextRandom() & 7);
        Phase = Ultima2SpacePhase.Orbit;
    }

    public IReadOnlyList<Ultima2WarpFrame> TakeWarpFrames()
    {
        var frames = warpFrames;
        warpFrames = [];
        return frames.AsReadOnly();
    }

    public void Poll(int count = 1, bool varyTone = true, bool eraseOld = true,
        List<Ultima2WarpFrame>? frames = null, int delayStart = 128, int delayStep = 0, int sweepStep = 0)
    {
        for (var frame = 0; frame < count; frame++)
        {
            Reticle(lit: true);
            for (var i = 0; i < stars.Length; i++)
            {
                if (eraseOld)
                    litPixels.Remove(stars[i]);
                var (x, y) = stars[i];
                x = MoveOutward(x, ViewCenter.X);
                y = MoveOutward(y, ViewCenter.Y);
                stars[i] = (uint)x < Width && (uint)y < Height ? (x, y) : NewStar();
                litPixels.Add(stars[i]);
                if (sweepStep != 0)
                    toneDivisor += sweepStep;
                else if (varyTone && --toneCountdown == 0)
                    ChangeTone();
                speakerDivisors[i] = tonePlaying ? toneDivisor : 0;
            }
            frames?.Add(new(LitPixels, Array.AsReadOnly((int[])speakerDivisors.Clone()),
                delayStart + frame * delayStep, sweepStep != 0, !eraseOld));
        }
    }

    private void Reticle(bool lit)
    {
        for (var offset = -ReticleRadius; offset <= ReticleRadius; offset++)
        {
            var horizontal = (ViewCenter.X + offset, ViewCenter.Y);
            var vertical = (ViewCenter.X, ViewCenter.Y + offset);
            if (lit)
            {
                litPixels.Add(horizontal);
                litPixels.Add(vertical);
            }
            else
            {
                litPixels.Remove(horizontal);
                litPixels.Remove(vertical);
            }
        }
    }

    // The DOS speaker's random note selection advances the game's general random stream,
    // even with sound muted. Keep those draws in sync with the starfield polls.
    private void ChangeTone()
    {
        tonePlaying = !tonePlaying;
        if (tonePlaying)
            toneDivisor = ((worldRandom() & 31) + 1) * 256;
        toneCountdown = tonePlaying ? 24 : 224;
    }

    private static int MoveOutward(int position, int center) => position >= center
        ? position + (position - center) / 16 + 1
        : position - (center - position - 1) / 16 - 1;

    private (int X, int Y) NewStar() => (NextRandom(), NextRandom() & (Height - 1));

    private void ResetRandom() => (firstRandom, secondRandom) = (59, 103);

    private int NextRandom()
    {
        var sum = firstRandom + 9;
        (firstRandom, secondRandom) = ((sum + secondRandom + (sum >> 8)) & 255, firstRandom);
        return firstRandom;
    }
}
