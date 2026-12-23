namespace OpenSosaria.Core;

/// <summary>Tables of searching, chests, lists, shops, signs, arrest and death.</summary>
public sealed partial class Ultima5Rules
{
    /// <summary>The three places where herbs grow (3e66, 3e6a) and what grows there, as a reagent (3e6e).</summary>
    internal ReadOnlySpan<byte> HerbX => Table("herb-x");
    internal ReadOnlySpan<byte> HerbY => Table("herb-y");
    internal ReadOnlySpan<byte> HerbKinds => Table("herb-kinds");
    /// <summary>The hidden things: kind, quality, location, floor, column and row (3e78 to 40b2).</summary>
    internal ReadOnlySpan<byte> HiddenKinds => Table("hidden-kinds");
    internal ReadOnlySpan<byte> HiddenQualities => Table("hidden-qualities");
    internal ReadOnlySpan<byte> HiddenLocations => Table("hidden-locations");
    internal ReadOnlySpan<byte> HiddenFloors => Table("hidden-floors");
    internal ReadOnlySpan<byte> HiddenX => Table("hidden-x");
    internal ReadOnlySpan<byte> HiddenY => Table("hidden-y");
    /// <summary>What chests hold: a kind, how rare it is and how much at most (4124 to 4134), and the same for arms (413c, 416c).</summary>
    internal ReadOnlySpan<byte> ChestKinds => Table("chest-kinds");
    internal ReadOnlySpan<byte> ChestValues => Table("chest-values");
    internal ReadOnlySpan<byte> ChestAmounts => Table("chest-amounts");
    internal ReadOnlySpan<byte> ChestArmsKinds => Table("chest-arms-kinds");
    internal ReadOnlySpan<byte> ChestArmsValues => Table("chest-arms-values");
    /// <summary>The same for the chests of dungeons (41bc to 41cc).</summary>
    internal ReadOnlySpan<byte> DungeonChestValues => Table("dungeon-chest-values");
    internal ReadOnlySpan<byte> DungeonChestAmounts => Table("dungeon-chest-amounts");
    internal ReadOnlySpan<byte> DungeonChestKinds => Table("dungeon-chest-kinds");
    /// <summary>Spaces before a profession's name in the middle of a page (1a58), and the tile that shows it (1ade).</summary>
    internal int ProfessionIndent(int profession) => profession * 2 < Table("profession-indents").Length ? Word("profession-indents", profession) : 0;
    internal ReadOnlySpan<byte> ProfessionTiles => Table("profession-tiles");
    /// <summary>Of each piece of arms: where it is worn (1a7e), the strength it takes (1aae) and its mark in the list (1ae8).</summary>
    internal ReadOnlySpan<byte> ArmsPlaces => Table("arms-places");
    internal ReadOnlySpan<byte> ArmsWeights => Table("arms-weights");
    internal ReadOnlySpan<byte> ArmsMarks => Table("arms-marks");

    /// <summary>The location of each shop, 16 of a kind (23ca).</summary>
    internal ReadOnlySpan<byte> ShopLocations => Table("shop-locations");
    /// <summary>Places in SHOPPE.DAT of the keepers' words, four for each kind of shop (3b2a, 3b6a, 3baa).</summary>
    internal int ShopGreeting(int number) => Word("shop-greetings", number);
    internal int ShopFarewell(int number) => Word("shop-farewells", number);
    internal int ShopThanks(int number) => Word("shop-thanks-texts", number);
    internal int GuildPrice(int shop, int tool) => Word("guild-prices", shop * 4 + tool);
    internal int GuildText(int tool) => Word("guild-texts", tool);
    /// <summary>What a herbalist asks for a reagent, 0 if there is none, and how much one gets (3a32, 3a5a).</summary>
    internal byte ReagentPrice(int shop, int reagent) => Table("reagent-prices")[shop * 8 + reagent];
    internal byte ReagentAmount(int shop, int reagent) => Table("reagent-amounts")[shop * 8 + reagent];
    internal int ReagentText(int reagent) => Word("reagent-texts", reagent);
    /// <summary>A horse's price (3c30) and the four cells beside the party where it may stand (3c38, 3c40).</summary>
    internal int HorsePrice(int shop) => Word("horse-prices", shop);
    internal int HorseX(int place) => (short)Word("horse-x", place);
    internal int HorseY(int place) => (short)Word("horse-y", place);
    /// <summary>A piece of arms: its price, 0 if none is sold (3a82), and its praise (3c48).</summary>
    internal int ArmsPrice(int arms) => Word("arms-prices", arms);
    internal int ArmsText(int arms) => Word("arms-texts", arms);
    /// <summary>What an armourer has, up to eight pieces (3ae2).</summary>
    internal ReadOnlySpan<byte> ArmsStock(int shop)
    {
        var stock = Table("arms-stock").Slice(shop * 8, 8);
        return stock.IndexOf((byte)0xFF) is >= 0 and var end ? stock[..end] : stock;
    }
    internal int SellText(int number) => Word("sell-texts", number);
    internal byte HealPrice(int shop) => Table("heal-prices")[shop];
    internal byte CurePrice(int shop) => Table("cure-prices")[shop];
    internal short RaisePrice(int shop) => (short)Word("raise-prices", shop);

    /// <summary>The kind of each tavern (4d4c) and the letters its goods go by (4c1e). A space is for what it has not.</summary>
    internal ReadOnlySpan<byte> TavernStyles => Table("tavern-styles");
    internal byte TavernLetter(TavernGoods goods, int style) => Table("tavern-letters")[(int)goods * 6 + style];
    internal string TavernLetters(int style, bool withRumours)
    {
        var letters = "";
        for (var goods = TavernGoods.Meals; goods <= (withRumours ? TavernGoods.Rumours : TavernGoods.Rations); goods++)
            letters += (char)TavernLetter(goods, style);
        return letters.Replace(" ", "");
    }
    internal int TavernText(int style) => Word("tavern-texts", style);
    internal int TavernMoreText(int style) => Word("tavern-more-texts", style);
    internal int MealPrice(int shop) => Word("meal-prices", shop);
    internal short WinePrice(int wine) => (short)Word("wine-prices", wine);
    internal int RationPrice(int shop) => Word("ration-prices", shop);
    internal int RationText(int number) => Word("ration-texts", number);
    internal ReadOnlySpan<byte> RumourPlaces => Table("rumour-places");
    internal short RumourPrice(int word) => (short)Word("rumour-prices", word);
    internal int RumourText(int number) => Word("rumour-texts", number);

    internal int FrigatePrice(int shop) => Word("frigate-prices", shop);
    internal int SkiffPrice(int shop) => Word("skiff-prices", shop);
    /// <summary>Where in Britannia each shipwright delivers (4d76, 4d7a).</summary>
    internal ReadOnlySpan<byte> ShipX => Table("ship-x");
    internal ReadOnlySpan<byte> ShipY => Table("ship-y");

    /// <summary>An inn's price a head and night (4d7e), its rooms (4dc4), its praise (4e6e) and the guest's bed (4e7a, 4e80).</summary>
    internal ReadOnlySpan<byte> InnPrices => Table("inn-prices");
    internal ReadOnlySpan<byte> InnRooms => Table("inn-rooms");
    internal int InnText(int shop) => Word("inn-texts", shop);
    internal ReadOnlySpan<byte> InnBedX => Table("inn-bed-x");
    internal ReadOnlySpan<byte> InnBedY => Table("inn-bed-y");

    /// <summary>Of eight planets: where on its orbit each began in 139 (3750), its row in the view (3758), and the columns that its orbit
    /// passes (3760).</summary>
    internal ReadOnlySpan<byte> PlanetStarts => Table("planet-starts");
    internal ReadOnlySpan<byte> PlanetRows => Table("planet-rows");
    internal bool IsOnOrbit(int planet, int column) => Table("planet-orbits")[planet * 22 + column] != 0;
    /// <summary>What a gem shows a tile as (1d1a), the ways out of a road's tile (3832), and which corners of a shore's tile are water (3822).</summary>
    internal ReadOnlySpan<byte> MapKinds => Table("map-kinds");
    internal ReadOnlySpan<byte> MapRoads => Table("map-roads");
    internal ReadOnlySpan<byte> MapShores => Table("map-shores");
    /// <summary>Where each of a number of prisoners is chained (1f12, 1f42, 1f48).</summary>
    internal ReadOnlySpan<byte> PrisonPlaces(int prisoners) => Table("prison-places").Slice((prisoners - 1) * 8, prisoners);
    internal ReadOnlySpan<byte> PrisonX => Table("prison-x");
    internal ReadOnlySpan<byte> PrisonY => Table("prison-y");
    /// <summary>What the guards and Blackthorn do in his dungeon, as scripts (369e to 371f).</summary>
    internal ReadOnlySpan<byte> SceneScript(string name) => Table("scene-" + name);
    /// <summary>The six sweeps before one is called back, as step, start, count and what is added (3720).</summary>
    internal (int Step, int Start, int Count, int Added) DeathChord(int number) => (Word("death-chords", 18 + number),
        Word("death-chords", 12 + number), Word("death-chords", 6 + number), Word("death-chords", number));
    /// <summary>Places in KARMA.DAT of the words for each fifth of the karma (1a74).</summary>
    internal int KarmaText(int fifth) => Word("karma-texts", fifth);
}
