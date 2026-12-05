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
    private readonly AkalabethCreationRules creationRules;
    private readonly AkalabethOptions options;
    private readonly double luckyNumber;
    private readonly int difficulty;
    private readonly AkalabethPlayer player;
    private AkalabethOverworld? overworld;
    private AkalabethSurface? surface;

    /// <summary>Opens the shop for a character whose class has been selected.</summary>
    public AkalabethOpeningShop(AkalabethCharacterCreation creation, IEnumerable<AkalabethShopOffer> offers)
    {
        ArgumentNullException.ThrowIfNull(creation);
        ArgumentNullException.ThrowIfNull(offers);
        if (creation.Step != AkalabethCreationStep.Complete)
        {
            throw new InvalidOperationException("Select a class before entering the opening shop.");
        }

        random = creation.Random;
        creationRules = creation.Rules;
        options = creation.Options;
        luckyNumber = creation.LuckyNumber!.Value;
        difficulty = creation.Difficulty!.Value;
        player = new(creation.Class!.Value, creation.Roll!.Value, offers);
    }

    public AkalabethClass Class => player.Class;
    public AkalabethRoll Attributes => player.Attributes;
    public IReadOnlyList<AkalabethShopOffer> Offers => player.Offers;
    public IReadOnlyDictionary<string, double> Inventory => player.Inventory;
    public bool IsOpen { get; private set; } = true;

    public ShopPurchaseResult Buy(string itemKey)
    {
        ArgumentNullException.ThrowIfNull(itemKey);
        if (!IsOpen)
        {
            throw new InvalidOperationException("The opening shop is closed.");
        }

        return player.Buy(itemKey);
    }

    public void Leave() => IsOpen = false;

    /// <summary>Generates the starting overworld once, using the session RNG after the shop closes.</summary>
    public AkalabethOverworld EnterOverworld()
    {
        if (IsOpen)
        {
            throw new InvalidOperationException("Leave the opening shop before entering the overworld.");
        }

        return overworld ??= AkalabethOverworld.Generate(random, luckyNumber, options);
    }

    /// <summary>Starts or resumes surface play with the module's designated food item.</summary>
    public AkalabethSurface StartSurface(string foodItemKey)
    {
        ArgumentNullException.ThrowIfNull(foodItemKey);
        if (!Inventory.ContainsKey(foodItemKey))
        {
            throw new ArgumentException("The food item must be available in the shop inventory.", nameof(foodItemKey));
        }
        if (surface is not null && surface.FoodItemKey != foodItemKey)
        {
            throw new InvalidOperationException("The surface session already has a designated food item.");
        }

        return surface ??= new(EnterOverworld(), player, random, creationRules, options, foodItemKey, luckyNumber, difficulty);
    }
}
