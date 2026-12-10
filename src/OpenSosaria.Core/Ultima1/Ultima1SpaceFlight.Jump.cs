namespace OpenSosaria.Core;

/// <summary>The stages of the jump to light speed's picture (docs/re/ultima1/space-flight.md, "The jump's picture").</summary>
public enum Ultima1JumpStage
{
    /// <summary>Front-view steps with the alien ship's jump rules, speeding up to 8.</summary>
    SpeedUp,
    /// <summary>The stars' last pixels erased before "Lightspeed!"; no star frame.</summary>
    Clearing,
    /// <summary>Star frames that never erase, so each star draws a streak; the reticle's cross is erased.</summary>
    Streaks,
    /// <summary>The same star paths again, erasing behind each star; the reticle's cross is erased.</summary>
    Warp,
    /// <summary>Star frames and retrace waits slowing from 8 to the starting speed, without the alien ship.</summary>
    SlowDown
}

/// <summary>One pixel a jump frame plots (lit) or erases, in view coordinates, in drawing order.</summary>
public readonly record struct Ultima1JumpPixel(int X, int Y, bool Lit);

/// <summary>One frame of the jump: its stage, the speed it runs at, the alien ship after it and its pixel writes.</summary>
public sealed record Ultima1JumpFrame(Ultima1JumpStage Stage, int Speed, Ultima1SpaceTarget? Target,
    IReadOnlyList<Ultima1JumpPixel> Pixels);

/// <summary>
/// The picture of the last jump to light speed, frame by frame, for presentations that draw it as the DOS program
/// does: the view keeps its pixels and each frame only plots and erases. <see cref="Fuel"/> is the fuel the counter
/// shows until the jump ends (the program spends the jump's fuel after the last frame).
/// </summary>
public sealed record Ultima1JumpFilm((int X, int Y) Reticle, IReadOnlyList<(int X, int Y)> StartStars,
    IReadOnlyList<Ultima1JumpFrame> Frames, int Fuel, (int X, int Y) Sector)
{
    /// <summary>The pixels of the reticle's cross (1be9): two five-pixel lines through the reticle.</summary>
    public IEnumerable<(int X, int Y)> ReticleCross()
    {
        for (var d = -2; d <= 2; d++)
            yield return (Reticle.X + d, Reticle.Y);
        for (var d = -2; d <= 2; d++)
        {
            if (d != 0)
                yield return (Reticle.X, Reticle.Y + d);
        }
    }
}

public sealed partial class Ultima1SpaceFlight
{
    private const int StreakFrames = 201;
    private const int WarpFrames = 200;
    private const int SlowPhaseLimit = 4;
    private const int SlowPhaseFrames = 11;
    private const int FastPhaseFrames = 16;
    private const int JumpSeedBits = 0xbbbb;

    // Each star's last pixel (DS:5eba, 5f0a) and whether it was plotted there.
    private readonly (int X, int Y)[] starPixels = new (int X, int Y)[40];
    private readonly bool[] starShown = new bool[40];
    private List<Ultima1JumpFrame>? jumpFrames;
    private List<Ultima1JumpPixel>? framePixels;

    /// <summary>The picture of the jump the last key made, or null.</summary>
    public Ultima1JumpFilm? LastJump { get; private set; }

    private static bool InView((int X, int Y) pixel) => pixel.X is > 20 and < 300 && pixel.Y is > 20 and < 140;

    private void BeginJumpFrame() => framePixels = jumpFrames is null ? null : [];

    private void EndJumpFrame(Ultima1JumpStage stage) =>
        jumpFrames?.Add(new(stage, Speed, Target, framePixels!.ToArray()));

    private void WritePixel((int X, int Y) pixel, bool lit) => framePixels?.Add(new(pixel.X, pixel.Y, lit));

    private void AnimateJump()
    {
        var seed = (ushort)(Ultima1DosSave.ClockSeed(clock.GetLocalNow()) | JumpSeedBits);
        var startingSpeed = Speed;
        var phaseLength = startingSpeed < SlowPhaseLimit ? SlowPhaseFrames : FastPhaseFrames;
        var startStars = Enumerable.Range(0, stars.Length).Where(i => starShown[i]).Select(i => starPixels[i]).ToArray();
        jumpFrames = [];
        reticleStep = default;
        enemyTimer = 20;
        for (; Speed < 9; Speed++)
        {
            for (var tick = 0; tick < phaseLength; tick++)
            {
                BeginJumpFrame();
                StepCombat(jumping: true);
                EndJumpFrame(Ultima1JumpStage.SpeedUp);
            }
        }

        Speed = 0;
        BeginJumpFrame();
        for (var i = 0; i < stars.Length; i++)
        {
            if (InView(starPixels[i]))
                WritePixel(starPixels[i], lit: false);
        }
        EndJumpFrame(Ultima1JumpStage.Clearing);
        RunWarp(seed, Ultima1JumpStage.Streaks, StreakFrames);
        RunWarp(seed, Ultima1JumpStage.Warp, WarpFrames);
        for (Speed = 8; Speed > startingSpeed; Speed--)
        {
            for (var tick = 0; tick < phaseLength; tick++)
            {
                BeginJumpFrame();
                AdvanceStars();
                EndJumpFrame(Ultima1JumpStage.SlowDown);
            }
        }
        Speed = startingSpeed;
        LastJump = new(Reticle, startStars, jumpFrames, player.Fuel + JumpFuel, SectorPosition);
        jumpFrames = null;
        framePixels = null;
    }

    private void RunWarp(ushort seed, Ultima1JumpStage stage, int frames)
    {
        random.SetEncounterState(seed);
        SeedStars();
        for (var tick = 0; tick < frames; tick++)
        {
            BeginJumpFrame();
            AdvanceStars(erase: stage != Ultima1JumpStage.Streaks);
            EndJumpFrame(stage);
        }
    }
}
