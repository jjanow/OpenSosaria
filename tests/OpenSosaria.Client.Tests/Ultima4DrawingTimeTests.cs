using OpenSosaria.Client;
using OpenSosaria.Core;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima4DrawingTimeTests
{
    /// <summary>Milliseconds measured for walls of the original: docs/re/ultima4/measuring.md.</summary>
    [Theory]
    [InlineData(25.1, 8, 40, 8, 183, 40, 151)]
    [InlineData(67.8, 40, 152, 40, 151, 40, 151)]
    [InlineData(14.5, 40, 72, 40, 151, 72, 119)]
    [InlineData(3.28, 119, 103, 72, 119, 88, 103)]
    [InlineData(165.2, 8, 184, 8, 183, 8, 183)]
    public void Walls_TakeTheTimeOfTheOriginal(double milliseconds, params int[] place)
    {
        var value = new Ultima4DungeonViewEvent([new(0x24, [.. place, 1, 0])]);
        Assert.InRange(1000 * Ultima4DrawingTime.Of(value, Ultima4Scene.Dungeon, 0.0375), milliseconds * 0.95, milliseconds * 1.05);
    }
}
