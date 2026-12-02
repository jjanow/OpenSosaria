using System.Text;
using OpenSosaria.Core;

namespace OpenSosaria.Data.Tests;

public sealed class AkalabethOpeningShopTests
{
    private const string Food = "item/base/provisions";
    private const string RestrictedItem = "item/base/gear";
    private const string ExpensiveItem = "item/base/pack";
    private const string Offers = """
        {
            "offers": [
                {"item": "item/base/provisions", "price": 1, "quantity": 10},
                {"item": "item/base/gear", "price": 11, "quantity": 1, "requiredClass": "fighter"},
                {"item": "item/base/pack", "price": 12, "quantity": 1}
            ]
        }
        """;

    private static readonly RulesProfile Retail = RulesProfile.Resolve("akalabeth-apple2-retail", "akalabeth");

    [Fact]
    public void OpeningPurchaseMatchesTheRecordedInventoryAndGold()
    {
        var random = new ApplesoftRandom();
        var creation = CreateCharacter(random, AkalabethClass.Fighter);
        var afterRoll = random.State;
        var shop = OpenShop(creation);

        Assert.Equal(11, shop.Attributes.Gold);
        Assert.Equal([Food, RestrictedItem, ExpensiveItem], shop.Offers.Select(offer => offer.ItemKey));
        Assert.All(shop.Inventory.Values, quantity => Assert.Equal(0L, quantity));

        Assert.Equal(ShopPurchaseResult.Purchased, shop.Buy(Food));
        shop.Leave();

        Assert.False(shop.IsOpen);
        Assert.Equal(new AkalabethRoll(21, 23, 15, 4, 12, 10), shop.Attributes);
        Assert.Equal(10L, shop.Inventory[Food]);
        Assert.Equal(0L, shop.Inventory[RestrictedItem]);
        Assert.Equal(0L, shop.Inventory[ExpensiveItem]);
        Assert.Equal(afterRoll, random.State);
        Assert.Throws<InvalidOperationException>(() => shop.Buy(Food));
    }

    [Fact]
    public void FailedPurchasesKeepTheShopOpenAndPreserveGoldAndInventory()
    {
        var shop = OpenShop(CreateCharacter(new ApplesoftRandom(), AkalabethClass.Mage));

        Assert.Equal(ShopPurchaseResult.UnknownItem, shop.Buy("item/base/missing"));
        Assert.Equal(ShopPurchaseResult.InsufficientGold, shop.Buy(ExpensiveItem));
        Assert.Equal(11, shop.Attributes.Gold);
        Assert.All(shop.Inventory.Values, quantity => Assert.Equal(0L, quantity));

        Assert.Equal(ShopPurchaseResult.Purchased, shop.Buy(Food));
        Assert.Equal(ShopPurchaseResult.ClassRestricted, shop.Buy(RestrictedItem));
        Assert.Equal(10, shop.Attributes.Gold);
        Assert.Equal(0L, shop.Inventory[RestrictedItem]);
        Assert.Equal(ShopPurchaseResult.Purchased, shop.Buy(Food));
        Assert.Equal(20L, shop.Inventory[Food]);
        Assert.Equal(9, shop.Attributes.Gold);
        Assert.True(shop.IsOpen);
    }

    [Fact]
    public void AnExactBalanceBuysAnEligibleItemAndLeavingNeedsNoFood()
    {
        var shop = OpenShop(CreateCharacter(new ApplesoftRandom(), AkalabethClass.Fighter));

        Assert.Equal(ShopPurchaseResult.Purchased, shop.Buy(RestrictedItem));
        Assert.Equal(0, shop.Attributes.Gold);
        Assert.Equal(1L, shop.Inventory[RestrictedItem]);
        Assert.Equal(ShopPurchaseResult.InsufficientGold, shop.Buy(Food));
        shop.Leave();

        Assert.False(shop.IsOpen);
        Assert.Equal(0L, shop.Inventory[Food]);
    }

    [Fact]
    public void TheShopCanBeLeftWithoutBuyingAnything()
    {
        var shop = OpenShop(CreateCharacter(new ApplesoftRandom(), AkalabethClass.Fighter));

        shop.Leave();

        Assert.False(shop.IsOpen);
        Assert.Equal(11, shop.Attributes.Gold);
        Assert.All(shop.Inventory.Values, quantity => Assert.Equal(0L, quantity));
    }

    [Fact]
    public void StartingTheShopRequiresASelectedClass()
    {
        var creation = Retail.CreateCharacterCreation(new ApplesoftRandom());

        Assert.Throws<InvalidOperationException>(() => OpenShop(creation));
    }

    [Theory]
    [InlineData("""{"offers":[]}""", "at least one offer")]
    [InlineData("""{"offers":[{"item":"spell/base/0","price":1,"quantity":1}]}""", "Invalid shop item key")]
    [InlineData("""{"offers":[{"item":"item/base/0","price":0,"quantity":1}]}""", "'price' must be a positive integer")]
    [InlineData("""{"offers":[{"item":"item/base/0","price":1,"quantity":-1}]}""", "'quantity' must be a positive integer")]
    [InlineData("""{"offers":[{"item":"item/base/0","price":1,"quantity":1,"requiredClass":"unknown"}]}""", "Unknown shop class")]
    [InlineData("""{"offers":[{"item":"item/base/0","price":1,"quantity":1,"other":true}]}""", "Invalid shop property 'other'")]
    [InlineData("""{"offers":[{"item":"item/base/0","price":1,"quantity":1},{"item":"item/base/0","price":2,"quantity":3}]}""", "Duplicate shop offer")]
    [InlineData("""{"offers":[{"item":"item/base/0","price":1,"price":2,"quantity":1}]}""", "Invalid opening shop JSON")]
    public void RejectsInvalidOffers(string json, string diagnostic)
    {
        var creation = CreateCharacter(new ApplesoftRandom(), AkalabethClass.Fighter);

        Assert.Contains(diagnostic, Assert.Throws<InvalidDataException>(() => OpenShop(creation, json)).Message);
    }

    private static AkalabethCharacterCreation CreateCharacter(ApplesoftRandom random, AkalabethClass characterClass)
    {
        var creation = Retail.CreateCharacterCreation(random);
        Assert.True(creation.SubmitNumber("42"));
        Assert.True(creation.SubmitNumber("1"));
        creation.ReviewRoll(accept: true);
        Assert.True(creation.SelectClass(characterClass));
        return creation;
    }

    private static AkalabethOpeningShop OpenShop(AkalabethCharacterCreation creation, string json = Offers)
    {
        using var ruleTable = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return ModuleRules.ReadOpeningShop(ruleTable, Retail, creation);
    }
}
