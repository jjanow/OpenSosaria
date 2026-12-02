using System.Collections.ObjectModel;

namespace OpenSosaria.Core;

public sealed record AkalabethShopOffer(string ItemKey, int Price, int Quantity, AkalabethClass? RequiredClass = null);

public enum ShopPurchaseResult
{
    Purchased,
    UnknownItem,
    ClassRestricted,
    InsufficientGold
}

public sealed class AkalabethOpeningShop
{
    private readonly ApplesoftRandom random;
    private readonly double luckyNumber;
    private readonly Dictionary<string, AkalabethShopOffer> offersByKey = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> inventory = new(StringComparer.Ordinal);
    private AkalabethOverworld? overworld;

    internal AkalabethOpeningShop(AkalabethCharacterCreation creation, IEnumerable<AkalabethShopOffer> offers)
    {
        ArgumentNullException.ThrowIfNull(creation);
        ArgumentNullException.ThrowIfNull(offers);
        if (creation.Step != AkalabethCreationStep.Complete)
        {
            throw new InvalidOperationException("Select a class before entering the opening shop.");
        }

        random = creation.Random;
        luckyNumber = creation.LuckyNumber!.Value;
        Class = creation.Class!.Value;
        Attributes = creation.Roll!.Value;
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

    public AkalabethClass Class { get; }
    public AkalabethRoll Attributes { get; private set; }
    public IReadOnlyList<AkalabethShopOffer> Offers { get; }
    public IReadOnlyDictionary<string, long> Inventory { get; }
    public bool IsOpen { get; private set; } = true;

    public ShopPurchaseResult Buy(string itemKey)
    {
        ArgumentNullException.ThrowIfNull(itemKey);
        if (!IsOpen)
        {
            throw new InvalidOperationException("The opening shop is closed.");
        }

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

    public void Leave() => IsOpen = false;

    /// <summary>Generates the starting overworld once, using the session RNG after the shop closes.</summary>
    public AkalabethOverworld EnterOverworld()
    {
        if (IsOpen)
        {
            throw new InvalidOperationException("Leave the opening shop before entering the overworld.");
        }

        return overworld ??= AkalabethOverworld.Generate(random, luckyNumber);
    }
}
