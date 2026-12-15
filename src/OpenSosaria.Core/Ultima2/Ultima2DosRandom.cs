namespace OpenSosaria.Core;

internal sealed class Ultima2DosRandom(byte seed)
{
    private readonly byte[] state = [unchecked((byte)(seed + 1)), seed, seed, seed, seed];

    public byte Next()
    {
        var first = state[0] + state[3] + 1;
        var result = unchecked((byte)((first & 255) + state[4] + (first >> 8)));
        Array.Copy(state, 0, state, 1, state.Length - 1);
        state[0] = result;
        return result;
    }
}
