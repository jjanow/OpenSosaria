namespace OpenSosaria.Core;

internal sealed record Ultima1SpaceRules(
    (int X, int Y)[,] BerthOffsets,
    Ultima1SpaceAimBounds[] AimBounds,
    Ultima1SpaceShape Planet,
    Ultima1SpaceShape Star,
    Ultima1SpaceShape Station,
    byte[] ShipPixels)
{
    internal const int ShipWidth = 32;
    internal const int ShipHeight = 19;
    internal const int ShipVariants = 4;
    internal const int Directions = 4;

    internal ReadOnlySpan<byte> Mask(Ultima1SpaceShip ship, Ultima1SpaceHeading heading, int shift)
    {
        const int count = ShipWidth * ShipHeight;
        return ShipPixels.AsSpan(((int)ship * Directions + (int)heading) * ShipVariants * count + shift * count, count);
    }
}

internal readonly record struct Ultima1SpaceAimBounds(int Left, int Right, int Top, int Bottom)
{
    internal bool Contains(int x, int y) => x >= Left && x <= Right && y >= Top && y <= Bottom;
}

internal sealed record Ultima1SpaceShape(int Width, int Height, byte[] Pixels);
