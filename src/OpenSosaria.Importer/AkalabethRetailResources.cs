using System.Globalization;
using static OpenSosaria.Importer.ApplesoftProgram;

namespace OpenSosaria.Importer;

internal sealed class AkalabethRetailResources
{
    internal const string Character = "rule-table/base/character-creation";
    internal const string Shop = "rule-table/base/opening-shop";

    public Dictionary<string, object> Documents { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, List<Field>> Fields { get; } = new(StringComparer.Ordinal);

    public AkalabethRetailResources(AkalabethRetailDisk disk)
    {
        _ = new ApplesoftProgram(disk.Files["bootstrap"].Bytes);
        var welcome = new ApplesoftProgram(disk.Files["welcome"].Bytes);
        var game = new ApplesoftProgram(disk.Files["game"].Bytes);
        const string welcomeFile = "welcome";
        const string gameFile = "game";

        var startup = Table("startup");
        foreach (var line in new[] { 1, 2, 3, 4, 8020 })
        {
            var literals = welcome.Literals(line);
            for (var index = 0; index < literals.Count; index++)
                startup.Add($"welcome-{Id(line)}-{Id(index)}", welcomeFile, welcome, line, index, literals[index]);
        }

        AddLiterals(startup, 60000, (0, "lucky-number"));
        AddLiterals(startup, 60005, (0, "difficulty"));
        AddLiterals(startup, 60060, (0, "accept-roll"));
        AddLiterals(startup, 60061, (0, "choose-class"));

        var attributes = AddSlots(Table("attributes"), 60020, 0, 6);
        var items = AddSlots(Table("items"), 60070, 0, 6);
        var creatures = AddSlots(Table("creatures"), 60042, 1, 10);
        for (var slot = 0; slot < items.Length; slot++)
            Documents.Add(Item(slot), new { name = items[slot] });
        for (var slot = 1; slot <= creatures.Length; slot++)
            Documents.Add(Creature(slot), new { name = creatures[slot - 1] });

        var minimum = Number(60006, [(byte)'L', (byte)'P', LessThan], Character, "/difficulty/min");
        var maximum = Number(60006, [(byte)'L', (byte)'P', GreaterThan], Character, "/difficulty/max");
        var scale = Number(60050, [Times], Character, "/roll/scale");
        var rollOffset = Number(60050, [Plus], Character, "/roll/offset");
        Documents.Add(Character, new
        {
            attributeLabels = attributes,
            difficulty = new { min = minimum, max = maximum },
            roll = new { scale, offset = rollOffset }
        });

        var shopText = Table("shop");
        AddLiterals(shopText, 60080, (0, "heading"), (1, "inventory-prefix"));
        AddLiterals(shopText, 60081, (0, "quit-label"));
        AddLiterals(shopText, 60090, (0, "price-column"), (1, "damage-column"), (2, "item-column"));
        for (var slot = 0; slot < items.Length; slot++)
        {
            var displayLine = slot < 3 ? 60110 : 60120;
            var index = slot % 3 * 2;
            AddLiterals(shopText, displayLine, (index, $"price-{Id(slot)}"), (index + 1, $"damage-{Id(slot)}"));
            AddLiterals(shopText, 60220 + slot, (1, $"chosen-{Id(slot)}"));
        }
        AddLiterals(shopText, 60200, (0, "greeting"));
        AddLiterals(shopText, 60210, (0, "buy-prompt"), (2, "farewell"));
        AddLiterals(shopText, 60226, (0, "unknown-item"));
        AddLiterals(shopText, 60227, (2, "class-restricted-1-0"), (3, "class-restricted-1-1"));
        AddLiterals(shopText, 60228, (2, "class-restricted-4-0"), (3, "class-restricted-4-1"));
        AddLiterals(shopText, 60230, (0, "insufficient-gold"));

        var extraFood = Number(60235, [Plus], Shop, "/offers", RetailCodecs.ExtraFoodQuantity);
        var commonQuantity = Number(60236, [Plus], Shop, "/offers", RetailCodecs.CommonQuantity);
        var offers = new Offer[items.Length];
        for (var slot = 0; slot < offers.Length; slot++)
        {
            var line = 60220 + slot;
            var sourceSlot = game.IntegerAfter(line, [(byte)':', (byte)'Z', Equal]).Value;
            if (sourceSlot != slot)
                throw new InvalidDataException($"Unexpected shop item slot at Applesoft line {line}.");
            var price = Number(line, [(byte)':', (byte)'P', Equal], Shop, $"/offers/{Id(slot)}/price");
            offers[slot] = new(Item(slot), price, commonQuantity + (slot == 0 ? extraFood : 0));
        }
        Documents.Add(Shop, new { offers });

        TextTable Table(string id)
        {
            var table = new TextTable($"string-table/base/{id}", this);
            Documents.Add(table.Key, new { locale = "en", entries = table.Entries });
            return table;
        }

        void AddLiterals(TextTable table, int line, params (int Index, string Entry)[] selection)
        {
            var literals = game.Literals(line);
            foreach (var (index, entry) in selection)
            {
                if (index >= literals.Count)
                    throw new InvalidDataException($"Missing Applesoft literal {index} at line {line}.");
                table.Add(entry, gameFile, game, line, index, literals[index]);
            }
        }

        Label[] AddSlots(TextTable table, int line, int firstSlot, int count) => game.Data(line, count)
            .Select((range, index) => table.Add(Id(firstSlot + index), gameFile, game, line, index, range)).ToArray();

        int Number(int line, ReadOnlySpan<byte> prefix, string resource, string pointer,
            string codec = RetailCodecs.Integer)
        {
            var (value, range) = game.IntegerAfter(line, prefix);
            AddField(gameFile, new(range, resource, codec, new(pointer, line, "operand", null)));
            return value;
        }
    }

    private void AddField(string file, Field field)
    {
        if (!Fields.TryGetValue(file, out var fields))
            Fields.Add(file, fields = []);
        fields.Add(field);
    }

    internal static string Item(int slot) => $"item/base/{Id(slot)}";
    internal static string Creature(int slot) => $"creature/base/{Id(slot)}";
    private static string Id(int number) => number.ToString(CultureInfo.InvariantCulture);

    private sealed class TextTable(string key, AkalabethRetailResources resources)
    {
        public string Key { get; } = key;
        public Dictionary<string, object> Entries { get; } = new(StringComparer.Ordinal);

        public Label Add(string entry, string file, ApplesoftProgram program, int line, int index, ByteRange range)
        {
            Entries.Add(entry, RetailCodecs.DecodeText(program.Read(range)));
            resources.AddField(file, new(range, Key, RetailCodecs.Text, new($"/entries/{entry}", line, "literal", index)));
            return new(Key, entry);
        }
    }

    internal sealed record Label(string Table, string Entry);
    internal sealed record Offer(string Item, int Price, int Quantity);
    internal sealed record Field(ByteRange Range, string Resource, string Codec, EncodingLocation Location);
    internal sealed record EncodingLocation(string Pointer, int Line, string Kind, int? Index = null);
}
