namespace OpenSosaria.Core;

/// <summary>The DOS key words of the letters, scan code above character.</summary>
internal static class Ultima3Keys
{
    public const ushort A = 0x1E41, B = 0x3042, C = 0x2E43, D = 0x2044, E = 0x1245, F = 0x2146, G = 0x2247, H = 0x2348,
        I = 0x1749, J = 0x244A, K = 0x254B, L = 0x264C, M = 0x324D, N = 0x314E, O = 0x184F, P = 0x1950, Q = 0x1051,
        R = 0x1352, S = 0x1F53, T = 0x1454, U = 0x1655, V = 0x2F56, W = 0x1157, X = 0x2D58, Y = 0x1559, Z = 0x2C5A;
    public const ushort AltS = 0x1F00, AltV = 0x2F00;
    private static readonly ushort[] letters = [A, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z];

    public static bool IsLetter(ushort key) => letters.Contains(key);
}
