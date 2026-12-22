namespace OpenSosaria.Client;

/// <summary>
/// The YM2203's two timers, in chip clocks. A timer that overflows while its flag is disabled sets nothing, which
/// is how the sound BIOS loses ticks (pc98-audio.md, interrupts).
/// </summary>
internal sealed class OpnTimers
{
    internal const int FlagA = 1;
    internal const int FlagB = 2;
    private const int LoadA = 1, LoadB = 2, EnableA = 4, EnableB = 8, ResetA = 16, ResetB = 32;
    private const int ClocksA = 72;
    private const int PrescalerB = 16;
    private const int ClocksB = ClocksA * PrescalerB;
    private const long Stopped = long.MaxValue;

    private int reloadA;
    private int reloadB;
    private int control;
    private long nextA = Stopped;
    private long nextB = Stopped;

    /// <summary>Flags set so far, as the chip's status register shows them.</summary>
    internal int Flags { get; private set; }

    /// <summary>Tells the timers about a write to registers 24 to 27 at the given clock.</summary>
    internal void Write(long clock, int register, byte value)
    {
        Advance(clock);
        switch (register)
        {
            case 0x24:
                reloadA = value << 2 | reloadA & 3;
                break;
            case 0x25:
                reloadA = reloadA & ~3 | value & 3;
                break;
            case 0x26:
                reloadB = value;
                break;
            case 0x27:
                control = value;
                nextA = (value & LoadA) == 0 ? Stopped : nextA == Stopped ? clock + PeriodA : nextA;
                nextB = (value & LoadB) == 0 ? Stopped : nextB == Stopped ? clock + PeriodB - Prescaled(clock) : nextB;
                Flags &= ~((value & ResetA) != 0 ? FlagA : 0) & ~((value & ResetB) != 0 ? FlagB : 0);
                break;
        }
    }

    /// <summary>Counts every overflow up to and including the given clock.</summary>
    internal void Advance(long clock)
    {
        for (; nextA <= clock; nextA += PeriodA)
            Flags |= (control & EnableA) != 0 ? FlagA : 0;
        for (; nextB <= clock; nextB += PeriodB)
            Flags |= (control & EnableB) != 0 ? FlagB : 0;
    }

    /// <summary>The clock of the next overflow that will set a flag, if nothing is written before it.</summary>
    internal long NextFlag => Math.Min((control & EnableA) != 0 ? nextA : Stopped, (control & EnableB) != 0 ? nextB : Stopped);

    private long PeriodA => (1024 - reloadA) * ClocksA;
    private long PeriodB => (256 - reloadB) * ClocksB;

    /// <summary>
    /// How much of timer B's current step has passed. Its divider by 16 never stops, so a timer B that is started
    /// overflows up to 15 samples early the first time.
    /// </summary>
    private static long Prescaled(long clock) => (clock / ClocksA & PrescalerB - 1) * ClocksA;
}
