namespace OpenSosaria.Core;

/// <summary>
/// The Origin DOS edition's sixteen-byte generator. Rules and drawing share it: every look at the keyboard and every
/// animated creature uses up numbers.
/// </summary>
internal sealed class Ultima4Random
{
    internal const int StateLength = 16;
    private readonly byte[] state;

    public Ultima4Random(ReadOnlySpan<byte> seed)
    {
        if (seed.Length != StateLength)
            throw new ArgumentException($"The generator needs {StateLength} bytes.", nameof(seed));
        state = seed.ToArray();
    }

    /// <summary>The next number, 0 to 255 (routine 1771).</summary>
    public byte Next()
    {
        var carry = 0;
        for (var i = StateLength - 2; i >= 0; i--)
        {
            var sum = state[i + 1] + state[i] + carry;
            state[i] = (byte)sum;
            carry = sum >> 8;
        }
        for (var i = StateLength - 1; i >= 0 && ++state[i] == 0; i--) { }
        return state[0];
    }

    /// <summary>The quick generator of the animation (routine 17a2), which stirs the first four bytes.</summary>
    /// <param name="carry">The processor's carry flag as the caller left it.</param>
    public byte NextFlicker(bool carry)
    {
        var sum = state[3] + state[2] + (carry ? 1 : 0);
        state[2] = (byte)sum;
        state[1] ^= state[2];
        // The exclusive or clears the carry.
        sum = state[1] + state[0];
        // The rotation is within the byte, so the carry of the sum is lost.
        state[0] = state[3] = (byte)((byte)sum >> 1 | sum << 7);
        return state[0];
    }

    /// <summary>A byte of the state, which lies right before the map in the program's memory (8732).</summary>
    internal byte this[int index] { get => state[index]; set => state[index] = value; }

    internal byte[] Snapshot() => [.. state];
}
