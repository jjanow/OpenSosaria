namespace OpenSosaria.Core;

/// <summary>The encounter and pursuit generators the session rules share.</summary>
internal sealed class Ultima1Random(ushort seed)
{
    internal ushort EncounterState { get; private set; } = seed;
    private int pursuitState = 1;

    internal void SetEncounterState(ushort state) => EncounterState = state;

    internal int Roll(int minimum, int maximum)
    {
        var value = NextValue();
        var span = Math.Min(maximum, 255) - minimum;
        if (span <= 0)
            return minimum;

        // DOS keeps the upper endpoint when the input is a nonzero multiple of the span.
        return minimum + (value == 0 ? 0 : 1 + (value - 1) % span);
    }

    internal double RollFraction() => NextValue() / 1024.0;

    internal int RollChamberDamage(int maximum)
    {
        // DOS subtracts the lower endpoint as an unsigned word and returns only the low byte.
        // At exactly two the span is zero, so use the lone endpoint without repeating the DOS loop.
        return maximum < 2 ? (NextValue() + 2) & 255 : Roll(2, maximum);
    }

    private int NextValue()
    {
        var next = unchecked((ushort)(EncounterState + 0x9248));
        EncounterState = (ushort)((next >> 3) | (next << 13));
        return EncounterState & 0x3ff;
    }

    internal bool TryVerticalFirst()
    {
        pursuitState = (pursuitState * 3677 + 3) & 0x7fff;
        return (pursuitState & 1) != 0;
    }
}
