using System.Buffers.Binary;
using static OpenSosaria.Core.Ultima1SettlementTile;

namespace OpenSosaria.Core.Tests;

public sealed class Ultima1DropTests
{
    private const int Town = 1;
    private const int Castle = 33;
    private const int Dungeon = 49;
    private const int SeedBeforeCastleEntry = 28088;

    [Theory]
    [InlineData(0, true)]
    [InlineData(Dungeon, true)]
    [InlineData(Dungeon, false)]
    public void DropRefusesOutsideAndUnderground(int landmark, bool sound)
    {
        var session = Start(landmark, sound: sound);
        var before = session.Turns;

        var response = session.TakeAction(Ultima1OutdoorCommand.Drop);

        Assert.Equal(new Ultima1OutdoorResponse(nameof(Ultima1Text.DropCommand), sound), response);
        Assert.Null(session.DropPrompt);
        Assert.Equal(before + 1, session.Turns);
    }

    [Theory]
    [InlineData('s')]
    [InlineData('T')]
    [InlineData('\x1b')]
    public void UnsupportedCategoryCancelsOnOneSettlementTurn(char key)
    {
        var session = Start(Town);
        var before = session.Turns;

        var response = session.TakeAction(Ultima1OutdoorCommand.Drop);
        Assert.Equal(nameof(Ultima1Text.DropCategoryPrompt), response.Text);
        Assert.Equal(Ultima1DropStage.Category, session.DropPrompt?.Stage);
        for (var poll = 0; poll < 1501; poll++)
            Assert.False(session.PollIdle());
        Assert.Throws<InvalidOperationException>(() => session.TakeAction(OverworldAction.Wait));
        Assert.Throws<InvalidOperationException>(() => session.StartReady());
        Assert.Equal(before, session.Turns);

        session.EnterDropKey(key);

        AssertFinished(session, before, Ultima1Text.DropCancelled);
        Assert.Equal((ushort)40, session.Coin);
        Assert.Equal((ushort)25, session.Food);
    }

    [Fact]
    public void ArmourChoicesKeepLettersAndClearLastEquippedCopy()
    {
        var session = Start(Town, configure: character => character
            .WithArmourQuantity(0, 1).WithArmourQuantity(2, 1).WithArmourQuantity(5, 1)
            .WithEquipment(Ultima1EquipmentKind.Armour, 2));
        var before = session.Turns;
        session.TakeAction(Ultima1OutdoorCommand.Drop);

        session.EnterDropKey('A');

        Assert.Equal(Ultima1DropStage.Armour, session.DropPrompt?.Stage);
        Assert.Equal(new[] { 'c', 'f' }, session.DropPrompt!.Choices.Select(choice => choice.Letter));
        Assert.Equal(before, session.Turns);
        session.EnterDropKey('C');

        Assert.Equal((ushort)0, session.Character.GetArmourQuantity(2));
        Assert.Equal((ushort)0, session.Character.ArmourIndex);
        Assert.Equal((ushort)1, session.Character.GetArmourQuantity(0));
        Assert.Equal("Armour 2", session.LastDropResult?.Text);
        Assert.Null(session.DropPrompt);
        Assert.Equal(before + 1, session.Turns);
    }

    [Fact]
    public void DroppingOneOfTwoEquippedWeaponsKeepsItReady()
    {
        var session = Start(Castle, configure: character => character
            .WithWeaponQuantity(4, 2).WithEquipment(Ultima1EquipmentKind.Weapon, 4));
        var before = session.Turns;
        session.TakeAction(Ultima1OutdoorCommand.Drop);
        session.EnterDropKey('w');
        Assert.Equal(Ultima1DropStage.Weapon, session.DropPrompt?.Stage);
        session.EnterDropKey('e');

        Assert.Equal((ushort)1, session.Character.GetWeaponQuantity(4));
        Assert.Equal((ushort)4, session.Character.WeaponIndex);
        Assert.Equal("Weapons 4", session.LastDropResult?.Text);
        Assert.Null(session.DropPrompt);
        Assert.Equal(before + 1, session.Turns);
    }

    [Theory]
    [InlineData("w", true)]
    [InlineData("ab", false)]
    [InlineData("a!", false)]
    public void EmptyOrInvalidItemSelectionLeavesInventoryAlone(string keys, bool emptyWeaponList)
    {
        var session = Start(Town, configure: character => character.WithArmourQuantity(2, 1));
        var before = session.Turns;

        Drop(session, keys);

        var expected = (emptyWeaponList ? nameof(Ultima1Text.DropWeaponPrompt) : "") + nameof(Ultima1Text.DropNothing);
        Assert.Equal(expected, session.LastDropResult?.Text);
        Assert.Equal((ushort)1, session.Character.GetArmourQuantity(2));
        Assert.Null(session.DropPrompt);
        Assert.Equal(before + 1, session.Turns);
    }

    [Theory]
    [InlineData("P0\r", 40, nameof(Ultima1Text.DropNothing), false)]
    [InlineData("p41\r", 40, nameof(Ultima1Text.DropCannotAfford), true)]
    [InlineData("p11\r", 29, nameof(Ultima1Text.DropAcknowledged), false)]
    [InlineData("p123\b4\r", 0, nameof(Ultima1Text.DropAcknowledged), false)]
    public void PenceUsesTheSharedAmountReader(string keys, ushort expectedCoin, string feedback, bool rejected)
    {
        var session = Start(Town, configure: character => keys.Contains('\b') ? character.WithCoin(124) : character);
        var before = session.Turns;

        Drop(session, keys);

        AssertFinished(session, before, Enum.Parse<Ultima1Text>(feedback), rejected: rejected);
        Assert.Equal(expectedCoin, session.Coin);
        Assert.Equal(expectedCoin, session.CaptureCharacter().Coin);
        Assert.Equal((ushort)25, session.Food);
    }

    [Fact]
    public void OrdinaryCastlePenceDropCapsRemainingCoin()
    {
        var session = Start(Castle, configure: character => character.WithCoin(12000));
        var before = session.Turns;

        Drop(session, "p1\r");

        AssertFinished(session, before, Ultima1Text.DropAcknowledged);
        Assert.Equal((ushort)9999, session.Coin);
    }

    [Theory]
    [InlineData(0, 75, 91, 255, true)]
    [InlineData(1528, 9998, 9999, 256, false)]
    public void TownOfferingHealsAndCanGrantTheRemappedSpell(ushort seed, ushort originalHp, ushort expectedHp,
        ushort expectedSpellFive, bool sound)
    {
        var session = Start(Town, TownHealingOffering, seed, sound,
            character => character.WithHitPoints(originalHp).WithSpellQuantity(4, 1).WithSpellQuantity(5, 255));
        var before = session.Turns;

        Drop(session, "p11\r");

        AssertFinished(session, before, expectedSpellFive == 256 ? Ultima1Text.DropSpellReward : Ultima1Text.DropDonation,
            rewarded: sound);
        Assert.Equal((ushort)29, session.Coin);
        Assert.Equal(expectedHp, session.Character.HitPoints);
        Assert.Equal((ushort)1, session.Character.GetSpellQuantity(4));
        Assert.Equal(expectedSpellFive, session.Character.GetSpellQuantity(5));
    }

    [Fact]
    public void CastleAttributeOfferingRaisesOnlyTheChosenAttributeAndRespectsTheCap()
    {
        var session = Start(Castle, CastleAttributeOffering, SeedBeforeCastleEntry,
            configure: character => character.WithIntelligence(98).WithStrength(20));
        var before = session.Turns;

        Drop(session, "p30\r");

        AssertFinished(session, before, Ultima1Text.DropDonation, rewarded: true);
        Assert.Equal((ushort)10, session.Coin);
        Assert.Equal((ushort)20, session.Character.Strength);
        Assert.Equal((ushort)99, session.Character.Intelligence);
    }

    [Theory]
    [InlineData("p9\r", 0, 0, 31)]
    [InlineData("p10\r", 0, 1, 30)]
    [InlineData("p10\r", 255, 255, 30)]
    public void CastleWeaponOfferingRespectsMinimumAndQuantityCap(string keys, ushort initial,
        ushort expected, ushort coin)
    {
        var session = Start(Castle, CastleWeaponOffering, SeedBeforeCastleEntry,
            configure: character => character.WithWeaponQuantity(12, initial));
        var before = session.Turns;

        Drop(session, keys);

        AssertFinished(session, before, Ultima1Text.DropDonation, rewarded: true);
        Assert.Equal(coin, session.Coin);
        Assert.Equal(expected, session.Character.GetWeaponQuantity(12));
    }

    [Theory]
    [InlineData("p11\r", 40, 25, 29, 58)]
    [InlineData("p1111", 1111, 9900, 0, 9999)]
    [InlineData("p9999", 9999, 9999, 0, 0)]
    public void CastleFoodOfferingUpdatesLiveFoodWithSignedWordArithmetic(string keys, ushort coin, ushort food,
        ushort expectedCoin, ushort expectedFood)
    {
        var session = Start(Castle, CastleFoodOffering, food: food,
            configure: character => character.WithCoin(coin));
        var before = session.Turns;

        Drop(session, keys);

        AssertFinished(session, before, Ultima1Text.DropDonation, rewarded: true);
        Assert.Equal(expectedCoin, session.Coin);
        Assert.Equal(expectedFood, session.Food);
        Assert.Equal(expectedFood, session.CaptureCharacter().Food);
        Assert.Equal(expectedFood != 0, session.IsAlive);
    }

    private static void Drop(Ultima1Session session, string keys)
    {
        session.TakeAction(Ultima1OutdoorCommand.Drop);
        foreach (var key in keys)
            session.EnterDropKey(key);
    }

    private static void AssertFinished(Ultima1Session session, uint before, Ultima1Text text, bool rejected = false,
        bool rewarded = false)
    {
        Assert.Null(session.DropPrompt);
        Assert.Equal(new Ultima1OutdoorResponse(text.ToString(), rejected) { PlayDonationSound = rewarded },
            session.LastDropResult);
        Assert.Equal(before + 1, session.Turns);
    }

    private static Ultima1Session Start(int landmark, byte tile = Floor, ushort seed = 0, bool sound = true,
        Func<Ultima1DosSave, Ultima1DosSave>? configure = null, ushort food = 25)
    {
        var slot = new byte[Ultima1DosSave.RecordLength];
        "Nia"u8.CopyTo(slot);
        Write(0x16, 75);
        Write(0x24, 40);
        Write(0x28, food);
        Write(0x32, unchecked((ushort)(seed - Ultima1DosSave.ClockSeed(default) % 999)));
        Write(0x34, 2);
        Write(0x36, 2);
        Write(0xb4, Ultima1SurfaceFrame.Player);
        Write(0xb8, 2);
        Write(0xba, 2);
        using var stream = new MemoryStream(slot);
        var character = Ultima1DosSave.Read(stream).WithSoundEnabled(sound);
        character = configure?.Invoke(character) ?? character;

        const int width = Ultima1OutdoorLocations.SettlementWidth;
        var tiles = Enumerable.Repeat(Floor, width * Ultima1OutdoorLocations.SettlementHeight).ToArray();
        tiles[landmark == Castle ? 9 * width : 17 * width + 19] = tile;
        var positions = new (int X, int Y)[Ultima1OutdoorLocations.LandmarkCount];
        if (landmark != 0)
            positions[landmark - 1] = (2, 2);
        var actors = Enumerable.Repeat<IReadOnlyList<Ultima1SettlementActor>>([],
            Ultima1OutdoorLocations.SettlementCount).ToArray();
        var text = new Ultima1TextCatalogue(id => id.ToString(), (list, index) => $"{list} {index}", (_, _) => []);
        var rules = new Ultima1Rules([0], [], [], [], [0], [4])
        {
            Text = text,
            Inventory = new(text),
            Locations = new(new(positions, [], actors), text),
            DungeonFloors = (_, _, _, _, _) => new(Enumerable.Repeat(new Ultima1DungeonCell(
                Ultima1DungeonFloor.Open, Ultima1DungeonFloor.NoCreature, Ultima1DungeonFloor.NoFixture, 0),
                Ultima1DungeonFloor.Side * Ultima1DungeonFloor.Side).ToArray(), 0)
        };

        var session = new Ultima1Session(new(5, 5, Enumerable.Repeat(Floor, 25).ToArray()), character, _ => { },
            rules, default, _ => tiles);
        if (landmark != 0)
            session.Enter();
        return session;

        void Write(int offset, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(slot.AsSpan(offset), value);
    }
}
