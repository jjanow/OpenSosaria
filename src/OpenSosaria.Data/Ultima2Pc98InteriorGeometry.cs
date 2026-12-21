namespace OpenSosaria.Data;

public readonly record struct Ultima2Pc98WireLine(int X1, int Y1, int X2, int Y2);

/// <summary>Native-resolution interior drawing coordinates, stored in half-pixel units.</summary>
public sealed record Ultima2Pc98InteriorGeometry(Dictionary<Ultima2InteriorFeature, Ultima2Pc98WireLine[]>[] Depths)
{
    public const int DepthCount = 5;

    internal void Validate()
    {
        if (Depths.Length != DepthCount || Depths.Any(depth => depth is null ||
            Enum.GetValues<Ultima2InteriorFeature>().Where(feature => feature != Ultima2InteriorFeature.Chest)
                .Any(feature => !depth.TryGetValue(feature, out var lines) || lines is null ||
                    lines.Any(line => line is { X1: < -32 or > 351 } or { X2: < -32 or > 351 } or
                        { Y1: < -32 or > 231 } or { Y2: < -32 or > 231 }))))
            throw new InvalidDataException("Invalid PC-9801 dungeon geometry.");
    }
}
