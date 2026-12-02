using System.Collections.ObjectModel;

namespace OpenSosaria.Core;

internal sealed class AkalabethPlayer
{
    private const int StatusLimit = 9999;
    private readonly Dictionary<string, AkalabethShopOffer> offersByKey = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> inventory = new(StringComparer.Ordinal);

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
        Inventory = new ReadOnlyDictionary<string, long>(inventory);
    }

    internal AkalabethClass Class { get; }
    internal AkalabethRoll Attributes { get; private set; }
    internal IReadOnlyList<AkalabethShopOffer> Offers { get; }
    internal IReadOnlyDictionary<string, long> Inventory { get; }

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

        inventory[itemKey] += offer.Quantity;
        Attributes = Attributes with { Gold = Attributes.Gold - offer.Price };
        return ShopPurchaseResult.Purchased;
    }

    internal bool ConsumeSurfaceFood(string itemKey)
    {
        if (--inventory[itemKey] >= 0)
        {
            return true;
        }

        Attributes = Attributes with { HitPoints = 0 };
        return false;
    }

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
    }
}
