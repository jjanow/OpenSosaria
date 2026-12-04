using System.Text.Json;

namespace OpenSosaria.Data.Tests;

public sealed class Ultima1OverworldMapTests
{
    [Fact]
    public void KeepsStoredCellIdsAndUsesRowMajorCoordinates()
    {
        using var document = JsonDocument.Parse("""{"width":3,"height":2,"count":1,"tiles":[0,5,8,2,15,4]}""");

        var map = Ultima1Startup.ReadOverworldMap(document.RootElement);

        Assert.Equal((3, 2), (map.Width, map.Height));
        Assert.True(map.TryGetTerrain((2, 0), out var topRight));
        Assert.Equal(8, topRight);
        Assert.True(map.TryGetTerrain((1, 1), out var bottomMiddle));
        Assert.Equal(15, bottomMiddle);
        Assert.False(map.TryGetTerrain((0, 2), out _));
    }

    [Theory]
    [InlineData("""{"width":0,"height":1,"count":1,"tiles":[]}""", "'width' must be a positive integer")]
    [InlineData("""{"width":1,"height":1,"count":2,"tiles":[1,2]}""", "must contain one grid")]
    [InlineData("""{"width":2,"height":1,"count":1,"tiles":[2]}""", "must match the grid dimensions")]
    [InlineData("""{"width":2147483647,"height":2147483647,"count":1,"tiles":[2]}""", "must match the grid dimensions")]
    [InlineData("""{"width":1,"height":1,"count":1,"tiles":[16]}""", "tile 0 must be an integer")]
    [InlineData("""{"width":1,"height":1,"count":1,"tiles":["1"]}""", "tile 0 must be an integer")]
    public void RejectsInvalidGridData(string json, string diagnostic)
    {
        using var document = JsonDocument.Parse(json);

        var error = Assert.Throws<InvalidDataException>(() => Ultima1Startup.ReadOverworldMap(document.RootElement));

        Assert.Contains(diagnostic, error.Message);
    }
}
