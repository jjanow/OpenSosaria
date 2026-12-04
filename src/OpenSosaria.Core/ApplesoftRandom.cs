using System.Numerics;

namespace OpenSosaria.Core;

/// <summary>The Apple II Plus Applesoft RND generator.</summary>
public sealed class ApplesoftRandom
{
    private const ulong ColdStartState = 0x804fc752ff;
    private const int ExponentBias = 128;
    private const int FractionBits = 32;
    private const int GuardBits = 8;
    private const int ExtendedBits = FractionBits + GuardBits;
    private const uint LeadingBit = 1u << (FractionBits - 1);
    private const ulong ExtendedLeadingBit = 1ul << (ExtendedBits - 1);
    private const uint FractionMask = LeadingBit - 1;

    public ApplesoftRandom(ulong state = ColdStartState)
    {
        var exponent = state >> FractionBits;
        if ((state & LeadingBit) != 0 || exponent > ExponentBias + 1 ||
            (exponent == 0 && state != 0) ||
            (exponent == ExponentBias + 1 && (state & FractionMask) != 0))
        {
            throw new ArgumentOutOfRangeException(nameof(state), "Expected a packed nonnegative RND state at most 1.");
        }

        State = state;
    }

    /// <summary>The five RNDX bytes in address order, packed as an unsigned big-endian number.</summary>
    public ulong State { get; private set; }

    internal void ResetToColdStart() => State = ColdStartState;

    /// <summary>Advances for a positive argument, reads the state for zero, or reseeds for a negative argument.</summary>
    public double Rnd(double argument = 1)
    {
        var magnitude = Math.Abs(argument);
        if (!(magnitude < Math.ScaleB(1, ExponentBias - 1)))
        {
            throw new ArgumentOutOfRangeException(nameof(argument), "Expected a finite Applesoft number.");
        }

        if (magnitude >= Math.ScaleB(1, -ExponentBias))
        {
            if (argument > 0)
            {
                var (exponent, fraction) = Advance();
                StoreShuffled(exponent, fraction);
            }
            else
            {
                // The shuffle uses the leading fraction bits of the accumulator and discards its guard byte.
                var exponent = Math.ILogB(magnitude) + ExponentBias + 1;
                var fraction = (uint)Math.ScaleB(magnitude, ExponentBias + FractionBits - exponent);
                StoreShuffled(exponent, fraction);
            }
        }

        var storedExponent = (int)(State >> FractionBits);
        return storedExponent == 0 ? 0 : Math.ScaleB(StoredFraction, storedExponent - ExponentBias - FractionBits);
    }

    private uint StoredFraction => (uint)(State & FractionMask) | LeadingBit;

    private (int Exponent, uint Fraction) Advance()
    {
        const uint multiplierFraction = 0xb5447a68;
        const int multiplierExponent = 152;
        const ulong addend = 0xa8b14620ul << GuardBits;
        const int addendExponent = 104;

        var exponent = (int)(State >> FractionBits);
        if (exponent == 0)
        {
            return (addendExponent, (uint)(addend >> GuardBits));
        }

        // Keep the guard byte through the multiply and add, then replace it in the shuffle.
        var fraction = (ulong)StoredFraction * multiplierFraction >> (FractionBits - GuardBits);
        exponent += multiplierExponent - ExponentBias;
        if (fraction < ExtendedLeadingBit)
        {
            fraction <<= 1;
            exponent--;
        }

        if (exponent < addendExponent)
        {
            fraction = ShiftForAddition(fraction, addendExponent - exponent) + addend;
            exponent = addendExponent;
        }
        else
        {
            fraction += ShiftForAddition(addend, exponent - addendExponent);
        }

        if (fraction >= 1ul << ExtendedBits)
        {
            fraction >>= 1;
            exponent++;
        }

        return (exponent, (uint)(fraction >> GuardBits));
    }

    private static ulong ShiftForAddition(ulong fraction, int distance) =>
        distance >= ExtendedBits ? 0 : fraction >> distance;

    private void StoreShuffled(int exponent, uint fraction)
    {
        var swapped = (fraction << 24) | (fraction & 0x00ffff00) | (fraction >> 24);
        var extended = ((ulong)swapped << GuardBits) | (uint)exponent;
        var shift = BitOperations.LeadingZeroCount(extended) - (64 - ExtendedBits);
        var storedExponent = ExponentBias - shift;
        const ulong halfGuard = 1ul << (GuardBits - 1);
        var rounded = ((extended << shift) + halfGuard) >> GuardBits;

        if (rounded == 1ul << FractionBits)
        {
            rounded >>= 1;
            storedExponent++;
        }

        State = ((ulong)storedExponent << FractionBits) | (rounded & FractionMask);
    }
}
