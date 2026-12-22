namespace OpenSosaria.Core;

/// <summary>The Origin DOS edition's sixteen-byte additive generator.</summary>
internal sealed class Ultima3Random
{
    internal const int StateLength = 16;
    private readonly byte[] state;

    public Ultima3Random(ReadOnlySpan<byte> seed)
    {
        if (seed.Length != StateLength)
            throw new ArgumentException($"The generator needs {StateLength} bytes.", nameof(seed));
        state = seed.ToArray();
    }

    /// <summary>Advances the generator and returns a value below <paramref name="limit"/>.</summary>
    public byte Next(byte limit)
    {
        ArgumentOutOfRangeException.ThrowIfZero(limit);
        var carry = 0;
        for (var i = StateLength - 2; i >= 0; i--)
        {
            var sum = state[i + 1] + state[i] + carry;
            state[i] = (byte)sum;
            carry = sum >> 8;
        }
        for (var i = StateLength - 1; i >= 0 && ++state[i] == 0; i--) { }
        return (byte)(state[0] % limit);
    }

    internal byte[] Snapshot() => [.. state];
}
