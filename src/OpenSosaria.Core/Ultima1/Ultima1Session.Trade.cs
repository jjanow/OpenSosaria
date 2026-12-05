using System.Globalization;
using static OpenSosaria.Core.Ultima1Text;

namespace OpenSosaria.Core;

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

public sealed partial class Ultima1Session
{
    private const int LaterStockTurns = 3000;
    private const int WeaponStockInterval = 1500;
    private const int TransportObjectLimit = 15;
    private const int KillExperienceCost = 10;
    private const int FoodPerPack = 10;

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
        var title = text.Read(TransactTitle);
        if (local.GuardsAlerted)
        {
            FinishTrade(Ultima1TradeOutcome.GuardsAlerted, [title, text.Read(TradeGuardsAlerted)]);
            return;
        }

        var merchant = local.CounterAt(areas.ActiveArea.State.Position) switch
        {
            Ultima1SettlementTile.ArmourCounter or Ultima1SettlementTile.ArmourCache => Ultima1Merchant.Armour,
            Ultima1SettlementTile.FoodCounter or Ultima1SettlementTile.FoodCache => Ultima1Merchant.Food,
            Ultima1SettlementTile.WeaponCounter or Ultima1SettlementTile.WeaponCache => Ultima1Merchant.Weapons,
            Ultima1SettlementTile.SpellCounter => Ultima1Merchant.Spells,
            Ultima1SettlementTile.TavernCounter => Ultima1Merchant.Tavern,
            Ultima1SettlementTile.TransportCounter => Ultima1Merchant.Transport,
            _ => (Ultima1Merchant?)null
        };
        if (merchant is Ultima1Merchant counter)
            TradePrompt = new(counter, Ultima1TradeStage.BuyOrSell, [title + text.Read(TradeBuyOrSell)], []);
        else
            FinishTrade(Ultima1TradeOutcome.NoCounter, [title, text.Read(TradeNoCounter)]);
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
                    FinishTrade(Ultima1TradeOutcome.Cancelled, [text.Read(TradeCancelled).Trim()]);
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

    private void OpenTrade(bool pickSale, Ultima1Merchant merchant, Ultima1TextCatalogue text)
    {
        selling = pickSale;
        var town = settlement!;
        var lines = text.ReadBlock(Ultima1TextBlock.MerchantHeading,
            Ultima1TextCatalogue.MerchantHeadingIndex(merchant, town.LayoutIndex - Ultima1LandmarkId.CastleLayoutCount))
            .ToList();
        if (merchant == Ultima1Merchant.Tavern && !selling)
        {
            BuyAle(town, lines, text);
            return;
        }

        if (merchant == Ultima1Merchant.Food && !selling)
        {
            lines.Add(text.Read(FoodPricePrefix) + TradePrice(merchant, 0).ToString(CultureInfo.InvariantCulture) +
                text.Read(FoodPriceSuffix));
            lines.Add(text.Read(FoodQuantityPromptStart) + " " + text.Read(FoodQuantityPromptEnd));
            TradePrompt = new(merchant, Ultima1TradeStage.FoodQuantity, lines.AsReadOnly(), []);
            return;
        }

        var displayed = new List<int>();
        var emptyStockPrompt = false;
        var laterStock = unchecked((int)Turns) > LaterStockTurns;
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
                    var count = laterStock ? 5 : 2 + unchecked((int)Turns) % short.MaxValue / WeaponStockInterval;
                    for (var i = 0; i < count; i++)
                        displayed.Add(2 - oddLayout + 2 * i);
                    allowedTradeItems = displayed.ToArray();
                    break;
                case Ultima1Merchant.Spells:
                    var last = 5 + oddLayout + (Character.ClassIndex == Ultima1Class.Wizard ? 4 : 0);
                    var spells = new List<int>();
                    for (var i = 1 + oddLayout; i <= last; i += 2)
                        spells.Add(i);
                    allowedTradeItems = spells.ToArray();
                    displayed.AddRange(spells.Where(i => i != Ultima1Spell.UnlistedInShops));
                    break;
                case Ultima1Merchant.Transport:
                    var transportOffers = TransportOffers(town.TransportSites, laterStock);
                    emptyStockPrompt = transportOffers is not null;
                    allowedTradeItems = transportOffers ?? [];
                    displayed.AddRange(allowedTradeItems.Where(i =>
                        i != Ultima1Transport.Shuttle || Character.GetTransportQuantity(Ultima1Transport.Shuttle) == 0));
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
        var atLimit = transportShopCount == TransportObjectLimit;
        if ((sites.Water, sites.Grass, sites.Woods) == (0, 0, 0) ||
            atLimit && (Character.GetTransportQuantity(Ultima1Transport.Shuttle) != 0 || sites.Grass == 0))
            return null;

        var offers = new List<int>();
        if (!atLimit && (sites.Grass != 0 || sites.Woods != 0))
            offers.AddRange([Ultima1Transport.Horse, Ultima1Transport.Cart]);
        if (!atLimit && sites.Water != 0)
            offers.AddRange([Ultima1Transport.Raft, Ultima1Transport.Frigate]);
        if (laterStock && sites.Grass != 0)
            offers.AddRange(atLimit ? [Ultima1Transport.Shuttle] : [Ultima1Transport.Aircar, Ultima1Transport.Shuttle]);
        return offers.ToArray();
    }

    private string[] TradeRefusal(Ultima1Merchant merchant, Ultima1TextCatalogue text) => merchant switch
    {
        Ultima1Merchant.Armour => [text.Read(ArmourSaleRefused), text.Read(TradeEnded)],
        Ultima1Merchant.Food => [text.Read(FoodSaleRefused), text.Read(TradeEnded)],
        Ultima1Merchant.Weapons => [text.Read(WeaponSaleRefused), text.Read(TradeEnded)],
        Ultima1Merchant.Spells => [text.Read(SpellSaleRefused), text.Read(TradeEnded)],
        Ultima1Merchant.Tavern => [text.Read(TavernSaleRefusedLine1), text.Read(TavernSaleRefusedLine2), text.Read(TradeEnded)],
        Ultima1Merchant.Transport when selling =>
            [text.Read(TransportSaleRefusedLine1), text.Read(TransportSaleRefusedLine2), text.Read(TradeEnded)],
        _ => [text.Read(TransportUnavailable)]
    };

    private void SelectTradeItem(Ultima1Merchant merchant, int index, Ultima1TextCatalogue text)
    {
        if (!allowedTradeItems.Contains(index))
        {
            FinishTrade(Ultima1TradeOutcome.Cancelled, [text.Read(TradeEnded)]);
            return;
        }

        var price = TradePrice(merchant, index);
        var experienceCost = TradeExperienceCost(merchant, index);
        if (!selling && (price > (short)Coin || (experienceCost > 0 && experienceCost > (short)Experience)))
        {
            FinishTrade(Ultima1TradeOutcome.CannotAfford, [text.Read(TradeEnded), text.Read(TradeCannotAfford)]);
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
            [name, text.Read(selling ? TradeSold : TradePurchased)]);
    }

    private void ChangeTradeInventory(Ultima1Merchant merchant, int index)
    {
        var quantity = TradeQuantity(merchant, index);
        if (!selling && (short)quantity >= Ultima1World.QuantityCap)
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

    private void EnterFoodQuantity(Ultima1TradePrompt prompt, char key, Ultima1TextCatalogue text)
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
            FinishTrade(Ultima1TradeOutcome.Cancelled, [text.Read(TradeEnded)]);
        else if (price > (short)Coin)
            FinishTrade(Ultima1TradeOutcome.CannotAfford, [text.Read(TradeEnded), text.Read(TradeCannotAfford)]);
        else
        {
            ChangeTradeCoin(-price);
            var food = (ushort)Math.Clamp((int)unchecked((short)(Food + FoodPerPack * packs)), 0, Ultima1World.CounterCap);
            FinishTrade(Ultima1TradeOutcome.Purchased, [text.Read(FoodPurchased), text.Read(TradePurchased)], food);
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
        if (index == Ultima1Transport.Shuttle)
            Character = Character.WithShuttleSupplies();

        var town = settlement!;
        var sites = town.TransportSites;
        var ground = (byte)(index is Ultima1Transport.Raft or Ultima1Transport.Frigate ? Ultima1SurfaceFrame.Water
            : index <= Ultima1Transport.Cart && sites.Woods != 0 ? Ultima1SurfaceFrame.Woods
            : Ultima1SurfaceFrame.Grass);
        town.TransportSites = ground switch
        {
            (byte)Ultima1SurfaceFrame.Water => sites with { Water = sites.Water - 1 },
            (byte)Ultima1SurfaceFrame.Grass => sites with { Grass = sites.Grass - 1 },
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

        void AppendAt((int X, int Y) site) => objects.Append(new(Ultima1SurfaceFrame.OfTransport(index),
            ground, unchecked((ushort)site.X), unchecked((ushort)site.Y), 0));
    }

    private void BuyAle(Ultima1Settlement town, List<string> lines, Ultima1TextCatalogue text)
    {
        if (Coin == 0)
        {
            lines.AddRange(text.ReadBlock(Ultima1TextBlock.TavernNoCoin));
            lines.Add(text.Read(TradeEnded));
            FinishTrade(Ultima1TradeOutcome.CannotAfford, lines.AsReadOnly());
            return;
        }

        ChangeTradeCoin(-1);
        lines.AddRange(text.ReadBlock(Ultima1TextBlock.AleServed));
        if (++town.TavernDrinks > (short)Character.Stamina / 4 && town.HasPatronNear(areas.ActiveArea.State.Position))
        {
            lines.AddRange(text.ReadBlock(Ultima1TextBlock.TavernRobbed));
            Coin = unchecked((ushort)((short)Coin / 2));
            var wisdom = unchecked((ushort)(Character.Wisdom - 1));
            Character = Character.WithWisdom(wisdom == 4 ? (ushort)5 : wisdom);
        }
        if (random.Roll(1, 255) < 75)
        {
            var advice = random.Roll(11, 89) / 10;
            lines.Add(text.Read(TavernAdviceIntroduction));
            lines.AddRange(text.ReadBlock(Ultima1TextBlock.TavernAdvice, advice - 1));
            if (advice == 2)
            {
                lines.Add(text.Read(Character.SexIndex == 0
                    ? TavernAdvice2EndingForMale : TavernAdvice2EndingForFemale));
            }
            if (advice == 8)
            {
                nextTavernPage = text.ReadBlock(Ultima1TextBlock.TavernAdviceSecondPage).ToArray();
                tavernLines = lines;
                TradePrompt = new(Ultima1Merchant.Tavern, Ultima1TradeStage.TavernAdvice, lines.ToArray(), []);
                return;
            }
        }
        FinishTrade(Ultima1TradeOutcome.Purchased, lines.AsReadOnly());
    }

    private void ChangeTradeCoin(int change) =>
        Coin = unchecked((ushort)Math.Min(Ultima1World.CounterCap, (int)unchecked((short)(Coin + change))));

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
        merchant == Ultima1Merchant.Spells && index == Ultima1Spell.Kill ? KillExperienceCost : 0;

    private ushort TradeQuantity(Ultima1Merchant merchant, int index) => merchant switch
    {
        Ultima1Merchant.Weapons => Character.GetWeaponQuantity(index),
        Ultima1Merchant.Armour => Character.GetArmourQuantity(index),
        Ultima1Merchant.Spells => Character.GetSpellQuantity(index),
        _ => throw new ArgumentOutOfRangeException(nameof(merchant))
    };

    private static string TradeName(Ultima1Merchant merchant, int index, Ultima1TextCatalogue text) =>
        text.ReadName(merchant switch
        {
            Ultima1Merchant.Armour => Ultima1NameList.Armour,
            Ultima1Merchant.Weapons => Ultima1NameList.Weapons,
            Ultima1Merchant.Spells => Ultima1NameList.Spells,
            Ultima1Merchant.Transport => Ultima1NameList.Transports,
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
