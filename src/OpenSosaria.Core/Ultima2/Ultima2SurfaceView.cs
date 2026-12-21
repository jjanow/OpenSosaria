using System.Collections;

namespace OpenSosaria.Core;

/// <summary>Display codes plus the underlying terrain, including a one-cell margin for adjacent terrain.</summary>
public sealed class Ultima2SurfaceView : IReadOnlyList<byte>
{
    private const int Width = Ultima2EndingFrame.ViewWidth;
    private const int Height = Ultima2EndingFrame.ViewHeight;
    private readonly byte[] codes;
    private readonly byte[] ground;

    internal Ultima2SurfaceView(byte[] codes, byte[] ground, int planet)
    {
        this.codes = codes;
        this.ground = ground;
        Planet = planet;
    }

    public int Planet { get; }
    public int Count => codes.Length;
    public byte this[int index] => codes[index];

    public byte GroundAt(int column, int row)
    {
        if (column < -1 || column > Width || row < -1 || row > Height)
            throw new ArgumentOutOfRangeException(nameof(column), "The terrain cell is outside the surface view.");
        return ground[(row + 1) * (Width + 2) + column + 1];
    }

    public IEnumerator<byte> GetEnumerator() => ((IEnumerable<byte>)codes).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
