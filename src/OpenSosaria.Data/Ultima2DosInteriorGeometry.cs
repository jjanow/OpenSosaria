namespace OpenSosaria.Data;

public enum Ultima2InteriorFeature
{
    Frame, FrontDoor, LeftWall, RightWall, LeftOpening, RightOpening, LeftDoor, RightDoor,
    UpLadder, DownLadder, LadderRails, Chest
}

public readonly record struct Ultima2WireLine(byte X1, byte Y1, byte X2, byte Y2);

/// <summary>Line segments and packed monster block colours imported from the DOS presentation tables.</summary>
public sealed record Ultima2DosInteriorGeometry(Dictionary<Ultima2InteriorFeature, Ultima2WireLine[]>[] Depths,
    byte[] MonsterPatterns)
{
    public const int DepthCount = 7;
    public const int Width = 256;
    public const int Height = 128;

    internal void Validate()
    {
        if (Depths is null || Depths.Length != DepthCount || MonsterPatterns is null || MonsterPatterns.Length != 8 ||
            Depths.Any(depth => depth is null || Enum.GetValues<Ultima2InteriorFeature>().Any(feature =>
                !depth.TryGetValue(feature, out var lines) || lines is null || lines.Length == 0 ||
                lines.Any(line => line.Y1 >= Height || line.Y2 >= Height))))
            throw new InvalidDataException("Invalid Ultima II DOS interior geometry.");
    }
}
