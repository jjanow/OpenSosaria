using System.Globalization;

namespace OpenSosaria.Data;

public enum Ultima1Merchant { Armour, Food, Weapons, Spells, Tavern, Transport }

public enum Ultima1TradeStage { BuyOrSell, Item, FoodQuantity, TavernAdvice }

public enum Ultima1TradeOutcome { GuardsAlerted, NoCounter, Cancelled, Refused, CannotAfford, Purchased, Sold }

public sealed record Ultima1TradeOffer(char Key, string Name, int Price)
{
    public int ExperienceCost { get; init; }
}

public sealed record Ultima1TradePrompt(Ultima1Merchant Merchant, Ultima1TradeStage Stage,
    IReadOnlyList<string> Lines, IReadOnlyList<Ultima1TradeOffer> Offers, string QuantityInput = "");

public sealed record Ultima1TradeResult(Ultima1TradeOutcome Outcome, IReadOnlyList<string> Lines);

public sealed partial class Ultima1SurfaceSession
{
    private static readonly int[][][] MerchantHeadings =
    [
        [[0x5d1, 0x5e4], [0x5fe], [0x60c], [0x61a], [], [0x62f], [], [0x64d]],
        [[0x747], [0x766], [], [0x77f], [0x78d], [0x7a4], [0x7b6], [0x7d3]],
        [[0x660, 0x5e4], [0x673], [0x686], [0x697], [0x6ac], [0x6bd], [0x6cc], [0x697]],
        [[0x6dc], [0x6f4], [0x705], [0x714], [], [], [], [0x733]],
        [[0x7ec], [0x7f8], [0x80a], [0x819], [], [0x828], [0x836], [0x84a]],
        [[0x553, 0x569], [], [], [0x579], [], [0x590], [], [0x5ac, 0x5c5]]
    ];

    private int transportShopCount;
    private bool selling;
    private int[] allowedTradeItems = [];
    private string[]? nextTavernPage;
    private List<string>? tavernLines;

    public Ultima1TradePrompt? TradePrompt { get; private set; }
    public Ultima1TradeResult? LastTradeResult { get; private set; }

    /// <summary>Opens the town counter or castle audience at the character's current tile.</summary>
    public void StartTransact()
    {
        var local = settlement ?? throw new InvalidOperationException("Transactions require a settlement.");

        BeginSettlementCommand();
        if (local.CastleNumber is int castleNumber)
        {
            StartCastleAudience(local, castleNumber);
            return;
        }

        LastTradeResult = null;
        var text = RequireText();
        var title = text.Read(0x1269);
        if (local.GuardsAlerted)
        {
            FinishTrade(Ultima1TradeOutcome.GuardsAlerted, [title, text.Read(0x1272)]);
            return;
        }

        var merchant = local.CounterAt(areas.ActiveArea.State.Position) switch
        {
            54 or 55 => Ultima1Merchant.Armour,
            56 or 57 => Ultima1Merchant.Food,
            58 or 59 => Ultima1Merchant.Weapons,
            60 => Ultima1Merchant.Spells,
            61 => Ultima1Merchant.Tavern,
            62 => Ultima1Merchant.Transport,
            _ => (Ultima1Merchant?)null
        };
        if (merchant is Ultima1Merchant counter)
            TradePrompt = new(counter, Ultima1TradeStage.BuyOrSell, [title + text.Read(0x12a5)], []);
        else
            FinishTrade(Ultima1TradeOutcome.NoCounter, [title, text.Read(0x128a)]);
    }

    /// <summary>Feeds one key to the active merchant prompt.</summary>
    public void EnterTradeKey(char key)
    {
        var prompt = TradePrompt ?? throw new InvalidOperationException("The town merchant prompt is closed.");
        if (key == '\0')
            return;

        var text = RequireText();
        switch (prompt.Stage)
        {
            case Ultima1TradeStage.BuyOrSell:
                if (key is 'b' or 'B' or 's' or 'S')
                    OpenTrade(pickSale: key is 's' or 'S', prompt.Merchant, text);
                else
                    FinishTrade(Ultima1TradeOutcome.Cancelled, [text.Read(0x12b2).Trim()]);
                break;
            case Ultima1TradeStage.Item:
                var letter = key is >= 'A' and <= 'Z' ? key - 'A' : key - 'a';
                SelectTradeItem(prompt.Merchant, prompt.Merchant == Ultima1Merchant.Transport ? letter + 1 : letter, text);
                break;
            case Ultima1TradeStage.FoodQuantity:
                EnterFoodQuantity(prompt, key, text);
                break;
            case Ultima1TradeStage.TavernAdvice:
                if (nextTavernPage is { } page)
                {
                    TradePrompt = prompt with { Lines = page };
                    tavernLines!.AddRange(page);
                    nextTavernPage = null;
                }
                else
                {
                    FinishTrade(Ultima1TradeOutcome.Purchased, tavernLines!.AsReadOnly());
                    tavernLines = null;
                }
                break;
        }
    }

    private void OpenTrade(bool pickSale, Ultima1Merchant merchant, Ultima1DosText text)
    {
        selling = pickSale;
        var town = settlement!;
        var lines = MerchantHeadings[(int)merchant][town.LayoutIndex - 2].Select(text.Read).ToList();
        if (merchant == Ultima1Merchant.Tavern && !selling)
        {
            BuyAle(town, lines, text);
            return;
        }

        if (merchant == Ultima1Merchant.Food && !selling)
        {
            lines.Add(text.Read(0x11da) + TradePrice(merchant, 0).ToString(CultureInfo.InvariantCulture) + text.Read(0x11f2));
            lines.Add(text.Read(0x11f9) + " " + text.Read(0x1213));
            TradePrompt = new(merchant, Ultima1TradeStage.FoodQuantity, lines.AsReadOnly(), []);
            return;
        }

        var displayed = new List<int>();
        var emptyStockPrompt = false;
        var laterStock = unchecked((int)Turns) > 3000;
        var oddLayout = town.LayoutIndex % 2;
        if (selling)
        {
            var limit = merchant == Ultima1Merchant.Weapons ? Ultima1DosSave.WeaponCount : Ultima1DosSave.ArmourCount;
            if (merchant is Ultima1Merchant.Armour or Ultima1Merchant.Weapons)
            {
                displayed.AddRange(Enumerable.Range(1, limit - 1).Where(i => TradeQuantity(merchant, i) != 0).Take(8));
            }
            allowedTradeItems = displayed.ToArray();
        }
        else
        {
            switch (merchant)
            {
                case Ultima1Merchant.Armour:
                    allowedTradeItems = laterStock ? [1, 2, 3, 4, 5] : [1, 2, 3];
                    displayed.AddRange(allowedTradeItems);
                    break;
                case Ultima1Merchant.Weapons:
                    var count = laterStock ? 5 : 2 + unchecked((int)Turns) % 32767 / 1500;
                    for (var i = 0; i < count; i++)
                        displayed.Add(2 - oddLayout + 2 * i);
                    allowedTradeItems = displayed.ToArray();
                    break;
                case Ultima1Merchant.Spells:
                    var last = 5 + oddLayout + (Character.ClassIndex == 2 ? 4 : 0);
                    var spells = new List<int>();
                    for (var i = 1 + oddLayout; i <= last; i += 2)
                        spells.Add(i);
                    allowedTradeItems = spells.ToArray();
                    displayed.AddRange(spells.Where(i => i != 4));
                    break;
                case Ultima1Merchant.Transport:
                    var transportOffers = TransportOffers(town.TransportSites, laterStock);
                    emptyStockPrompt = transportOffers is not null;
                    allowedTradeItems = transportOffers ?? [];
                    displayed.AddRange(allowedTradeItems.Where(i => i != 6 || Character.GetTransportQuantity(6) == 0));
                    break;
            }
        }

        if (allowedTradeItems.Length == 0 && !emptyStockPrompt)
        {
            lines.AddRange(TradeRefusal(merchant, text));
            FinishTrade(Ultima1TradeOutcome.Refused, lines.AsReadOnly());
            return;
        }

        var offers = displayed.ConvertAll(i =>
            new Ultima1TradeOffer((char)((merchant == Ultima1Merchant.Transport ? 'a' - 1 : 'a') + i),
                TradeName(merchant, i, text), TradePrice(merchant, i))
            {
                ExperienceCost = TradeExperienceCost(merchant, i)
            });
        TradePrompt = new(merchant, Ultima1TradeStage.Item, lines.AsReadOnly(), offers.AsReadOnly());
    }

    private int[]? TransportOffers(Ultima1NearbyTerrain sites, bool laterStock)
    {
        var atLimit = transportShopCount == 15;
        if ((sites.Water, sites.Grass, sites.Woods) == (0, 0, 0) ||
            atLimit && (Character.GetTransportQuantity(6) != 0 || sites.Grass == 0))
            return null;

        var offers = new List<int>();
        if (!atLimit && (sites.Grass != 0 || sites.Woods != 0))
            offers.AddRange([1, 2]);
        if (!atLimit && sites.Water != 0)
            offers.AddRange([3, 4]);
        if (laterStock && sites.Grass != 0)
            offers.AddRange(atLimit ? [6] : [5, 6]);
        return offers.ToArray();
    }

    private string[] TradeRefusal(Ultima1Merchant merchant, Ultima1DosText text) => merchant switch
    {
        Ultima1Merchant.Armour => [text.Read(0x1186), text.Read(0x220)],
        Ultima1Merchant.Food => [text.Read(0x11c3), text.Read(0x220)],
        Ultima1Merchant.Weapons => [text.Read(0x1164), text.Read(0x220)],
        Ultima1Merchant.Spells => [text.Read(0x11a5), text.Read(0x220)],
        Ultima1Merchant.Tavern => [text.Read(0x1143), text.Read(0x115b), text.Read(0x220)],
        Ultima1Merchant.Transport when selling => [text.Read(0x1231), text.Read(0x1249), text.Read(0x220)],
        _ => [text.Read(0x1255)]
    };

    private void SelectTradeItem(Ultima1Merchant merchant, int index, Ultima1DosText text)
    {
        if (!allowedTradeItems.Contains(index))
        {
            FinishTrade(Ultima1TradeOutcome.Cancelled, [text.Read(0x220)]);
            return;
        }

        var price = TradePrice(merchant, index);
        var experienceCost = TradeExperienceCost(merchant, index);
        if (!selling && (price > (short)Coin || (experienceCost > 0 && experienceCost > (short)Experience)))
        {
            FinishTrade(Ultima1TradeOutcome.CannotAfford, [text.Read(0x220), text.Read(0xdb2)]);
            return;
        }

        var name = TradeName(merchant, index, text);
        ChangeTradeCoin(selling ? price : -price);
        Experience -= (ushort)experienceCost;
        if (merchant == Ultima1Merchant.Transport)
            ParkPurchasedTransport(index);
        else
            ChangeTradeInventory(merchant, index);
        FinishTrade(selling ? Ultima1TradeOutcome.Sold : Ultima1TradeOutcome.Purchased,
            [name, text.Read(selling ? 0xdac : 0xda6)]);
    }

    private void ChangeTradeInventory(Ultima1Merchant merchant, int index)
    {
        var quantity = TradeQuantity(merchant, index);
        if (!selling && (short)quantity >= 255)
            return;

        var updated = unchecked((ushort)(quantity + (selling ? -1 : 1)));
        if (merchant == Ultima1Merchant.Spells)
            Character = Character.WithSpellQuantity(index, updated);
        else if (merchant == Ultima1Merchant.Weapons)
        {
            Character = Character.WithWeaponQuantity(index, updated);
            if (selling && Character.WeaponIndex == index)
                Character = Character.WithEquipment(Ultima1EquipmentKind.Weapon, 0);
        }
        else
        {
            Character = Character.WithArmourQuantity(index, updated);
            if (selling && Character.ArmourIndex == index)
                Character = Character.WithEquipment(Ultima1EquipmentKind.Armour, 0);
        }
    }

    private void EnterFoodQuantity(Ultima1TradePrompt prompt, char key, Ultima1DosText text)
    {
        var (digits, submitted) = ReadQuantityKey(prompt.QuantityInput, key);
        if (!submitted)
        {
            TradePrompt = prompt with { QuantityInput = digits };
            return;
        }

        var packs = digits.Length == 0 ? 0 : int.Parse(digits, CultureInfo.InvariantCulture);
        var price = unchecked((short)(TradePrice(Ultima1Merchant.Food, 0) * packs));
        if (price < 0)
            price = unchecked((short)(Coin + 1));
        if (packs == 0)
            FinishTrade(Ultima1TradeOutcome.Cancelled, [text.Read(0x220)]);
        else if (price > (short)Coin)
            FinishTrade(Ultima1TradeOutcome.CannotAfford, [text.Read(0x220), text.Read(0xdb2)]);
        else
        {
            ChangeTradeCoin(-price);
            var food = (ushort)Math.Clamp((int)unchecked((short)(Food + 10 * packs)), 0, 9999);
            FinishTrade(Ultima1TradeOutcome.Purchased, [text.Read(0x1225), text.Read(0xda6)], food);
        }
    }

    private static (string Digits, bool Submitted) ReadQuantityKey(string digits, char key)
    {
        if (key is '\b' or '\x01')
            return (digits.Length == 0 ? digits : digits[..^1], false);
        if (key is < '0' or > '9')
            return (digits, true);
        if (key != '0' || digits.Length > 0)
            digits += key;
        return (digits, digits.Length == 4);
    }

    private void ParkPurchasedTransport(int index)
    {
        transportShopCount++;
        Character = Character.WithTransportQuantity(index, unchecked((ushort)(Character.GetTransportQuantity(index) + 1)));
        if (index == 6)
            Character = Character.WithShuttleSupplies();

        var town = settlement!;
        var sites = town.TransportSites;
        var ground = (byte)(index is 3 or 4 ? 0 : index <= 2 && sites.Woods != 0 ? 2 : 1);
        town.TransportSites = ground switch
        {
            0 => sites with { Water = sites.Water - 1 },
            1 => sites with { Grass = sites.Grass - 1 },
            _ => sites with { Woods = sites.Woods - 1 }
        };

        var (x, y) = Position;
        var cell = (x + 2, y + 2);
        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                if (SurfaceFrame((x + dx, y + dy), firstSlot: 1) != ground)
                    continue;

                AppendAt((x + dx, y + dy));
                return;
            }
        }
        AppendAt(cell);

        void AppendAt((int X, int Y) site) => objects.Append(new((ushort)(index + (index <= 4 ? 10 : 11)),
            ground, unchecked((ushort)site.X), unchecked((ushort)site.Y), 0));
    }

    private void BuyAle(Ultima1Settlement town, List<string> lines, Ultima1DosText text)
    {
        if (Coin == 0)
        {
            lines.AddRange(new[] { 0x10d0, 0x10e0, 0x10f9, 0x220 }.Select(text.Read));
            FinishTrade(Ultima1TradeOutcome.CannotAfford, lines.AsReadOnly());
            return;
        }

        ChangeTradeCoin(-1);
        lines.AddRange(new[] { 0x110e, 0x1128, 0x113f }.Select(text.Read));
        if (++town.TavernDrinks > (short)Character.Stamina / 4 && town.HasPatronNear(areas.ActiveArea.State.Position))
        {
            lines.AddRange(new[] { 0xddf, 0xdf7, 0xe0b }.Select(text.Read));
            Coin = unchecked((ushort)((short)Coin / 2));
            var wisdom = unchecked((ushort)(Character.Wisdom - 1));
            Character = Character.WithWisdom(wisdom == 4 ? (ushort)5 : wisdom);
        }
        if (random.Roll(1, 255) < 75)
        {
            var advice = random.Roll(11, 89) / 10;
            int[] offsets = advice switch
            {
                1 => [0xe1a, 0xe2e, 0xe43, 0xe5a],
                2 => [0xe6c, Character.SexIndex == 0 ? 0xe7a : 0xe81],
                3 => [0xe89, 0xea6, 0xec3, 0xee2],
                4 => [0xef7],
                5 => [0xf12, 0xf26],
                6 => [0xf34, 0xf51],
                7 => [0xf6f],
                _ => [0xf85, 0xfa2, 0xfc0, 0xfde, 0xffb]
            };
            lines.Add(text.Read(0xdcc));
            lines.AddRange(offsets.Select(text.Read));
            if (advice == 8)
            {
                int[] secondPage = [0x1005, 0x1023, 0x1041, 0x105a, 0x1077, 0x1095, 0x10b2];
                nextTavernPage = Array.ConvertAll(secondPage, text.Read);
                tavernLines = lines;
                TradePrompt = new(Ultima1Merchant.Tavern, Ultima1TradeStage.TavernAdvice, lines.ToArray(), []);
                return;
            }
        }
        FinishTrade(Ultima1TradeOutcome.Purchased, lines.AsReadOnly());
    }

    private void ChangeTradeCoin(int change) =>
        Coin = unchecked((ushort)Math.Min(9999, (int)unchecked((short)(Coin + change))));

    private int TradePrice(Ultima1Merchant merchant, int index) => merchant switch
    {
        Ultima1Merchant.Armour when selling => unchecked((short)((short)Character.Charisma / 4 * index)),
        Ultima1Merchant.Armour => unchecked((short)(unchecked((short)(200 - Character.Intelligence)) / 4 * index)),
        Ultima1Merchant.Weapons when selling => unchecked((short)((Character.Charisma + 40) * index * index)) / 256 + 1,
        Ultima1Merchant.Weapons => unchecked((short)((255 - Character.Intelligence) * index * index)) / 256 + 5,
        Ultima1Merchant.Spells => unchecked((short)(unchecked((short)(200 - Character.Wisdom)) / 32 * index)),
        Ultima1Merchant.Food => 5 - (short)Character.Intelligence / 20,
        Ultima1Merchant.Transport => unchecked((short)(unchecked((short)(200 - Character.Intelligence)) / 5 * index * index)),
        _ => throw new ArgumentOutOfRangeException(nameof(merchant))
    };

    private static int TradeExperienceCost(Ultima1Merchant merchant, int index) =>
        merchant == Ultima1Merchant.Spells && index == KillSpell ? 10 : 0;

    private ushort TradeQuantity(Ultima1Merchant merchant, int index) => merchant switch
    {
        Ultima1Merchant.Weapons => Character.GetWeaponQuantity(index),
        Ultima1Merchant.Armour => Character.GetArmourQuantity(index),
        Ultima1Merchant.Spells => Character.GetSpellQuantity(index),
        _ => throw new ArgumentOutOfRangeException(nameof(merchant))
    };

    private static string TradeName(Ultima1Merchant merchant, int index, Ultima1DosText text) =>
        text.ReadName(merchant switch
        {
            Ultima1Merchant.Armour => 0x2968,
            Ultima1Merchant.Weapons => 0x277e,
            Ultima1Merchant.Spells => 0x2910,
            Ultima1Merchant.Transport => 0x29ae,
            _ => throw new ArgumentOutOfRangeException(nameof(merchant))
        }, index);

    private void FinishTrade(Ultima1TradeOutcome outcome, IReadOnlyList<string> lines, ushort? food = null)
    {
        TradePrompt = null;
        LastTradeResult = new(outcome, lines);
        var area = areas.ActiveArea;
        area.TakeStationaryTurn(area.State.Player with { Food = food ?? area.State.Player.Food });
    }
}
