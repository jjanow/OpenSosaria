using System.Collections.ObjectModel;

namespace OpenSosaria.Core;

internal sealed class AkalabethPlayer
{
    internal const int RetailSlotCount = 6;
    private const int StatusLimit = 9999;
    private readonly Dictionary<string, AkalabethShopOffer> offersByKey = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> inventory = new(StringComparer.Ordinal);
    private readonly string?[] inventorySlots = new string[RetailSlotCount];
    private readonly double[] unlistedInventory = new double[RetailSlotCount];

    internal AkalabethPlayer(AkalabethClass playerClass, AkalabethRoll attributes, IEnumerable<AkalabethShopOffer> offers)
    {
        Class = playerClass;
        Attributes = attributes;
        var offerList = new List<AkalabethShopOffer>();
        foreach (var offer in offers)
        {
            if (offer is null || string.IsNullOrWhiteSpace(offer.ItemKey) || offer.Price <= 0 || offer.Quantity <= 0 ||
                offer.RequiredClass is not (null or AkalabethClass.Fighter or AkalabethClass.Mage))
            {
                throw new InvalidDataException("Each shop offer needs an item key, positive price and quantity, and a valid class requirement.");
            }
            if (!offersByKey.TryAdd(offer.ItemKey, offer))
            {
                throw new InvalidDataException($"Duplicate shop offer for '{offer.ItemKey}'.");
            }

            inventory.Add(offer.ItemKey, 0);
            offerList.Add(offer);
        }
        if (offerList.Count == 0)
        {
            throw new InvalidDataException("The opening shop needs at least one offer.");
        }

        Offers = offerList.AsReadOnly();
        Inventory = new ReadOnlyDictionary<string, double>(inventory);
    }

    internal AkalabethClass Class { get; }
    internal AkalabethRoll Attributes { get; private set; }
    internal string Name { get; set; } = "";
    internal int QuestTask { get; set; }
    internal IReadOnlyList<AkalabethShopOffer> Offers { get; }
    internal IReadOnlyDictionary<string, double> Inventory { get; }

    internal double[] UnlistedInventory => [.. unlistedInventory];

    internal void Restore(AkalabethSave save)
    {
        if (save.UnlistedInventory.Length != unlistedInventory.Length || save.Inventory.Count != inventory.Count ||
            !save.Inventory.Keys.All(inventory.ContainsKey) || save.Name is null)
            throw new InvalidDataException("The saved game's belongings are not those of this module.");
        foreach (var (key, amount) in save.Inventory)
            inventory[key] = amount;
        save.UnlistedInventory.CopyTo(unlistedInventory, 0);
        (Name, QuestTask) = (save.Name, save.QuestTask);
    }

    internal void SetRetailInventorySlots(string foodItemKey)
    {
        inventorySlots[0] = foodItemKey;
        var slot = 1;
        foreach (var offer in Offers)
        {
            if (offer.ItemKey != foodItemKey && slot < inventorySlots.Length)
            {
                inventorySlots[slot++] = offer.ItemKey;
            }
        }
    }

    internal double GetSlot(int slot)
    {
        if (slot >= inventorySlots.Length)
        {
            throw new OverflowException("The inventory slot is outside the retail array.");
        }
        return inventorySlots[slot] is { } key ? inventory[key] : unlistedInventory[slot];
    }

    internal void AddToSlot(int slot, int amount)
    {
        var quantity = ApplesoftNumericInput.RoundForStorage(GetSlot(slot) + amount);
        if (inventorySlots[slot] is { } key)
        {
            inventory[key] = quantity;
        }
        else
        {
            unlistedInventory[slot] = quantity;
        }
    }

    internal string? ItemKeyAtSlot(int slot) => inventorySlots[slot];

    internal void ChangeHitPoints(int amount) =>
        Attributes = Attributes with { HitPoints = ApplesoftNumericInput.RoundForStorage(Attributes.HitPoints + amount) };

    internal void HalveHitPoints() =>
        Attributes = Attributes with { HitPoints = ApplesoftNumericInput.RoundForStorage(Attributes.HitPoints / 2) };

    internal void BecomeToad() =>
        Attributes = Attributes with { Strength = 3, Dexterity = 3, Stamina = 3, Wisdom = 3 };

    internal void BecomeLizard() =>
        Attributes = Attributes with
        {
            HitPoints = LizardAttribute(Attributes.HitPoints),
            Strength = LizardAttribute(Attributes.Strength),
            Dexterity = LizardAttribute(Attributes.Dexterity),
            Stamina = LizardAttribute(Attributes.Stamina),
            Wisdom = LizardAttribute(Attributes.Wisdom)
        };

    private static double LizardAttribute(double value) =>
        Math.Floor(ApplesoftNumericInput.TruncateWorking(value * 2.5));

    internal void AddGold(int amount) =>
        Attributes = Attributes with { Gold = Attributes.Gold + amount };

    internal void ApplyCastleReward() =>
        Attributes = new(
            ApplesoftNumericInput.RoundForStorage(Attributes.HitPoints + 1),
            ApplesoftNumericInput.RoundForStorage(Attributes.Strength + 1),
            ApplesoftNumericInput.RoundForStorage(Attributes.Dexterity + 1),
            ApplesoftNumericInput.RoundForStorage(Attributes.Stamina + 1),
            ApplesoftNumericInput.RoundForStorage(Attributes.Wisdom + 1),
            Attributes.Gold + 1);

    internal ShopPurchaseResult Buy(string itemKey)
    {
        if (!offersByKey.TryGetValue(itemKey, out var offer))
        {
            return ShopPurchaseResult.UnknownItem;
        }
        if (offer.RequiredClass is { } requiredClass && Class != requiredClass)
        {
            return ShopPurchaseResult.ClassRestricted;
        }
        if (Attributes.Gold < offer.Price)
        {
            return ShopPurchaseResult.InsufficientGold;
        }

        inventory[itemKey] = ApplesoftNumericInput.RoundForStorage(inventory[itemKey] + offer.Quantity);
        Attributes = Attributes with { Gold = Attributes.Gold - offer.Price };
        return ShopPurchaseResult.Purchased;
    }

    internal bool ConsumeFood(string itemKey, bool underground)
    {
        var food = ApplesoftNumericInput.RoundForStorage(inventory[itemKey] - 1);
        if (underground)
        {
            food = ApplesoftNumericInput.RoundForStorage(food + ApplesoftNumericInput.RoundForStorage(0.9));
        }

        inventory[itemKey] = food;
        if (food >= 0)
        {
            return true;
        }

        Attributes = Attributes with { HitPoints = 0 };
        return false;
    }

    internal void TruncateFood(string itemKey)
    {
        var tenths = Math.Floor(ApplesoftNumericInput.TruncateWorking(inventory[itemKey] * 10));
        inventory[itemKey] = ApplesoftNumericInput.RoundForStorage(tenths / 10);
    }

    internal void HalveFood() => inventory[inventorySlots[0]!] = Math.Floor(GetSlot(0) / 2);

    internal void CapStatus()
    {
        Attributes = new(
            Math.Min(Attributes.HitPoints, StatusLimit),
            Math.Min(Attributes.Strength, StatusLimit),
            Math.Min(Attributes.Dexterity, StatusLimit),
            Math.Min(Attributes.Stamina, StatusLimit),
            Math.Min(Attributes.Wisdom, StatusLimit),
            Math.Min(Attributes.Gold, StatusLimit));
        foreach (var offer in Offers)
        {
            inventory[offer.ItemKey] = Math.Min(inventory[offer.ItemKey], StatusLimit);
        }
        for (var slot = 0; slot < unlistedInventory.Length; slot++)
        {
            unlistedInventory[slot] = Math.Min(unlistedInventory[slot], StatusLimit);
        }
    }
}
