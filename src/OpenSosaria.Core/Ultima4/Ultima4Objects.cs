namespace OpenSosaria.Core;

/// <summary>
/// The 32 creatures, people and objects of the place the party is in: MONSTERS.SAV, OUTMONST.SAV or the end of a .ULT
/// file, 256 bytes at 8b42. Outdoors the first eight are creatures and the rest are objects such as ships.
/// </summary>
public sealed class Ultima4Objects
{
    public const int Length = 256, Count = 32, Creatures = 8;
    private readonly byte[] bytes;

    public Ultima4Objects(ReadOnlySpan<byte> file)
    {
        if (file.Length != Length)
            throw new InvalidDataException($"An object table has {Length} bytes; found {file.Length}.");
        bytes = file.ToArray();
    }

    /// <summary>The picture shown now, which animation changes (8b42).</summary>
    public Span<byte> Shown => bytes.AsSpan(0, Count);
    public Span<byte> X => bytes.AsSpan(32, Count);
    public Span<byte> Y => bytes.AsSpan(64, Count);
    /// <summary>What it is; zero for an empty place (8ba2).</summary>
    public Span<byte> Tile => bytes.AsSpan(96, Count);
    public Span<byte> PreviousX => bytes.AsSpan(128, Count);
    public Span<byte> PreviousY => bytes.AsSpan(160, Count);
    /// <summary>The seventh column (8c02): in a towne file, how each person behaves.</summary>
    public Span<byte> Behaviour => bytes.AsSpan(192, Count);
    /// <summary>The eighth column (8c22): in a towne file, which conversation each person has.</summary>
    public Span<byte> Talk => bytes.AsSpan(224, Count);

    /// <summary>A byte of the whole table. The memory after it is not kept.</summary>
    internal byte ByteAt(int index) => index < Length ? bytes[index] : (byte)0;

    public byte[] ToFile() => [.. bytes];
}
