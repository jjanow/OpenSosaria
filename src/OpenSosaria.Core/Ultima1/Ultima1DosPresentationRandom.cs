namespace OpenSosaria.Core;

/// <summary>
/// The DOS programs' random generator, for presentation rolls: the title's castle pennants, which ULTIMA.EXE rolls
/// from state 0 in a fixed sequence, and the outdoor creature flicker, which OUT rolls on the game's generator
/// during real-time idle polls (not reproducible, so the same generator and range rule keep its distribution).
/// Separate from the session's generator, so idle polls never change game rolls.
/// </summary>
public sealed class Ultima1DosPresentationRandom(ushort seed)
{
    /// <summary>The title pennants' frame divisor: a roll from 1 to 239 divided by 80 gives frame 0, 1 or 2.</summary>
    private const int PennantRollMaximum = 239;
    private const int PennantFrameSpan = 80;
    private const int FlickerRollMaximum = 100;

    private readonly Ultima1Random random = new(seed);

    public Ultima1DosPresentationRandom()
        : this(unchecked((ushort)Environment.TickCount))
    {
    }

    /// <summary>A pennant frame, 0 to 2, as the title's castle panel picks it for each pennant.</summary>
    public int PennantFrame() => random.Roll(1, PennantRollMaximum) / PennantFrameSpan;

    /// <summary>Whether a creature shows its second frame on this poll: a roll from 1 to 100 that is odd.</summary>
    public bool CreatureFlicker() => random.Roll(1, FlickerRollMaximum) % 2 == 1;
}
