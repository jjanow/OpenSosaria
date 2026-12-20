namespace OpenSosaria.Client.Tests;

public sealed class Ultima2SurfacePresentationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(12)]
    [InlineData(15)]
    [InlineData(16)]
    public void AnimatedTilesRotateWholeRowsWithoutChangingTheSource(int rows)
    {
        var source = Enumerable.Range(0, 256).Select(value => (byte)value).ToArray();
        var rotated = Ultima2Canvas.RotateTileRows(source, rows);
        var expected = source.Skip(rows * 16).Concat(source.Take(rows * 16));
        Assert.Equal(expected, rotated);
        Assert.Equal(Enumerable.Range(0, 256).Select(value => (byte)value), source);
    }
}
