using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

public sealed class AutomapTests
{
    private static readonly AutomapPlace land = new("land", 20, 10), cellar = new("cellar/2", 8, 8, Level: 2);

    private sealed class Store : IAutomapStore
    {
        internal byte[]? File { get; set; }
        public byte[]? Read() => File;
        public void Write(byte[] content) => File = content;
    }

    [Fact]
    public void The_file_gives_back_what_was_seen_to_its_owner_only()
    {
        var store = new Store();
        var map = new Automap("game", store);
        map.Load("1", ["Ann"]);
        map.SeeTile(land, 19, 9, 0);
        map.See(cellar, 3, 4, AutomapCell.Floor | AutomapCell.Chest);
        map.Save("1", ["Ann"], 50);
        map.Load("2", ["Bob"]);
        Assert.True(map.IsEmpty);
        map.SeeTile(land, 1, 1, 255);
        map.Save("2", ["Bob"], 5);

        var again = new Automap("game", store);
        again.Load("1", ["Cid", "Ann"], 50);
        Assert.Equal((0, null, (int)(AutomapCell.Floor | AutomapCell.Chest)), (again[land, 19, 9], again[land, 1, 1], again[cellar, 3, 4]));
        again.Load("2", ["Bob"], 5);
        Assert.Equal(255, again[land, 1, 1]);
        // Another character, a saved game from before the map, another game, and another size of the place.
        again.Load("1", ["Bob"], 50);
        Assert.True(again.IsEmpty);
        again.Load("1", ["Ann"], 49);
        Assert.True(again.IsEmpty);
        var other = new Automap("other", store);
        other.Load("1", ["Ann"], 50);
        Assert.True(other.IsEmpty);
        again.Load("1", ["Ann"], 50);
        Assert.Null(again[land with { Width = 21 }, 19, 9]);
        again.Begin("1", ["Ann"]);
        again.Load("1", ["Ann"], 50);
        Assert.True(again.IsEmpty);
    }

    [Fact]
    public void A_damaged_file_gives_an_empty_map()
    {
        var store = new Store();
        var map = new Automap("game", store);
        map.Load("", ["Ann"]);
        map.SeeTile(land, 1, 2, 3);
        map.Save("", ["Ann"]);
        var good = store.File!;
        foreach (var length in new[] { 0, 5, good.Length / 2, good.Length - 1 })
            Check(good[..length]);
        for (var at = 0; at < good.Length; at++)
        {
            var bad = (byte[])good.Clone();
            bad[at] ^= 0x10;
            Check(bad);
        }

        void Check(byte[] file)
        {
            store.File = file;
            map.Load("", ["Ann"]);
            Assert.True(map.IsEmpty);
        }
    }

    [Fact]
    public void An_opening_seen_from_the_side_keeps_what_is_known()
    {
        var map = new Automap("game");
        map.See(cellar, 1, 1, AutomapCell.Floor | AutomapCell.LadderUp);
        map.Glimpse(cellar, 1, 1);
        map.Stand(cellar, 1, 1);
        Assert.Equal((int)(AutomapCell.Floor | AutomapCell.LadderUp), map[cellar, 1, 1]);
        map.See(cellar, 2, 1, AutomapCell.Wall);
        map.Stand(cellar, 2, 1);
        Assert.Equal((int)AutomapCell.Wall, map[cellar, 2, 1]);
        map.Glimpse(cellar, 2, 1);
        Assert.Equal((int)AutomapCell.Floor, map[cellar, 2, 1]);
        map.See(cellar, 3, 1, AutomapCell.Floor | AutomapCell.Fountain);
        map.See(cellar, 3, 1, AutomapCell.Floor);
        Assert.Equal((int)(AutomapCell.Floor | AutomapCell.Fountain), map[cellar, 3, 1]);
        Assert.Null(map[cellar, 8, 0]);
        map.SeeTile(land, -1, 0, 1);
        map.SeeTile(land, 20, 0, 1);
    }
}
