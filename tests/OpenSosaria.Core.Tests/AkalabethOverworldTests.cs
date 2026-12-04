using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace OpenSosaria.Core.Tests;

public sealed class AkalabethOverworldTests
{
    private const string Food = "item/base/provisions";
    private const string FirstOverworldFingerprint = "FE52CF92AD0E65BE7E116B4987014D0B99CDDB25BB7F21DB8D4187EBF2F4B22D";
    private static readonly RulesProfile Retail = RulesProfile.Resolve("akalabeth-apple2-retail", "akalabeth");
    private static readonly AkalabethCreationRules CreationRules = new(1, 10, 21, 4);

    [Fact]
    public void FirstOverworldMatchesTheRetailCheckpointAfterShopping()
    {
        var random = new ApplesoftRandom();
        var shop = OpenShop(random, "42");

        Assert.Throws<InvalidOperationException>(() => shop.EnterOverworld());
        Assert.Equal(ShopPurchaseResult.Purchased, shop.Buy(Food));
        shop.Leave();
        Assert.Equal(0x7e0bae0e12ul, random.State);

        var world = shop.EnterOverworld();
        Assert.Equal(441, world.Tiles.Length);
        Assert.Equal(FirstOverworldFingerprint, Fingerprint(world));
        Assert.Equal((5, 17), world.StartingTown);
        Assert.Equal(AkalabethOverworldTile.Town, world[5, 17]);
        Assert.Equal(AkalabethOverworldTile.Castle, world[7, 18]);
        Assert.Equal(0x805c899c9aul, random.State);
        Assert.Equal(10L, shop.Inventory[Food]);
        Assert.Equal(10, shop.Attributes.Gold);
    }

    [Fact]
    public void NonzeroLuckReseedsAfterARejectedRoll()
    {
        var random = new ApplesoftRandom();
        var shop = OpenShop(random, "-42", rejectFirstRoll: true);
        shop.Leave();
        Assert.Equal(0x8053028cd7ul, random.State);

        Assert.Equal(FirstOverworldFingerprint, Fingerprint(shop.EnterOverworld()));
        Assert.Equal(0x805c899c9aul, random.State);
    }

    [Fact]
    public void ZeroLuckContinuesFromTheRollAndGeneratesOnlyOnce()
    {
        var random = new ApplesoftRandom();
        var shop = OpenShop(random, "0");
        shop.Leave();
        Assert.Equal(0x801e0f2dc9ul, random.State);

        var world = shop.EnterOverworld();
        Assert.Equal("A311144C902F78337E42FD184ACA69EF7A4AB5D569D6568CEDDA63B77BE1FE43", Fingerprint(world));
        Assert.Equal((13, 5), world.StartingTown);
        Assert.Equal(AkalabethOverworldTile.Castle, world[9, 2]);
        Assert.Same(world, shop.EnterOverworld());
        Assert.Equal(0x7e7ab953c2ul, random.State);
    }

    [Fact]
    public void RepeatableZeroReseedsForBothTheFirstRollAndTheMapAfterRestart()
    {
        var random = new ApplesoftRandom(0x7e0bae0e12ul);
        var options = new AkalabethOptions { RepeatableLuckyNumberZero = true };
        var first = Retail.CreateCharacterCreation(random, CreationRules, options);
        var shop = OpenShop(first, "0", rejectFirstRoll: true);
        Assert.Equal(new AkalabethRoll(24, 19, 22, 22, 11, 22), first.Roll);
        shop.Leave();
        var surface = shop.StartSurface(Food);
        var map = Fingerprint(surface.World);
        var mapState = random.State;
        Assert.Equal(AkalabethSurfaceOutcome.Passed, surface.TakeCommand(AkalabethSurfaceAction.Pass));
        Assert.Equal(AkalabethSurfaceStep.Starved, surface.Step);

        var restarted = surface.Restart();
        var restartedShop = OpenShop(restarted, "0");
        Assert.Equal(options, restarted.Options);
        Assert.Equal(new AkalabethRoll(24, 10, 6, 22, 19, 20), restarted.Roll);
        restartedShop.Leave();
        Assert.Equal(map, Fingerprint(restartedShop.EnterOverworld()));
        Assert.Equal(surface.World.StartingTown, restartedShop.EnterOverworld().StartingTown);
        Assert.Equal(mapState, random.State);

        var nonzero = Retail.CreateCharacterCreation(random, CreationRules, options);
        var nonzeroShop = OpenShop(nonzero, "42");
        nonzeroShop.Leave();
        Assert.Equal(new AkalabethRoll(21, 23, 15, 4, 12, 11), nonzero.Roll);
        Assert.Equal(FirstOverworldFingerprint, Fingerprint(nonzeroShop.EnterOverworld()));
    }

    [Fact]
    public void StartingTownOverwritesTheCastleWhenTheirCoordinatesCoincide()
    {
        var random = new ApplesoftRandom();
        var shop = OpenShop(random, "41");
        shop.Leave();

        var world = shop.EnterOverworld();
        Assert.Equal((1, 10), world.StartingTown);
        Assert.Equal(AkalabethOverworldTile.Town, world[1, 10]);
        Assert.DoesNotContain(AkalabethOverworldTile.Castle, world.Tiles.ToArray());
        Assert.Equal(0x7f7ba1d56bul, random.State);
    }

    private static string Fingerprint(AkalabethOverworld world) =>
        Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(world.Tiles)));

    private static AkalabethOpeningShop OpenShop(ApplesoftRandom random, string luckyNumber, bool rejectFirstRoll = false) =>
        OpenShop(Retail.CreateCharacterCreation(random), luckyNumber, rejectFirstRoll);

    private static AkalabethOpeningShop OpenShop(AkalabethCharacterCreation creation, string luckyNumber,
        bool rejectFirstRoll = false)
    {
        Assert.True(creation.SubmitNumber(luckyNumber));
        Assert.True(creation.SubmitNumber("1"));
        if (rejectFirstRoll)
        {
            creation.ReviewRoll(accept: false);
        }
        creation.ReviewRoll(accept: true);
        Assert.True(creation.SelectClass(AkalabethClass.Fighter));
        return Retail.CreateOpeningShop(creation, [new(Food, Price: 1, Quantity: 10)]);
    }
}
