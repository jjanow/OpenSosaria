using System.Globalization;
using System.Numerics;

namespace OpenSosaria.Core;

public enum Ultima2Merchant { Weapons, Armour, Food, Horse, Tavern, ClericSpells, WizardSpells, Clues }
public enum Ultima2MerchantInput { Choice, Confirmation, Tip }
public enum Ultima2MerchantOutcome { Purchased, Declined, InvalidChoice, WrongProfession, InsufficientGold }

/// <summary>The pending input, with the current offer's item ID and price when applicable.</summary>
public sealed record Ultima2MerchantPrompt(Ultima2Merchant Merchant, Ultima2MerchantInput Input,
    int? ItemId, int? Price, string? Text);

internal enum Ultima2MerchantMessage
{
    WeaponsMenu, ArmourMenu, FoodOffer, HorseOffer, TavernMenu, ClericMenu, WizardMenu, ClueMenu,
    ConfirmWeapons, ConfirmArmour, ConfirmCleric, ConfirmWizard, TavernTip,
    InvalidEquipment, InvalidCleric, InvalidWizard, RefuseCleric, RefuseWizard,
    DeclineEquipment, DeclineCleric, DeclineWizard, DeclineFood, DeclineHorse, SoldEquipment, SoldCleric,
    SoldWizard, SoldFood, SoldHorse, InsufficientGold, TavernDrink, TavernReply, ClueReply
}

internal sealed class Ultima2TradeState(int gold, int profession, byte packedCharisma, byte packedIntelligence)
{
    public int Gold { get; set; } = gold;
    public int Profession { get; } = profession;
    public byte PackedCharisma { get; } = packedCharisma;
    public byte PackedIntelligence { get; } = packedIntelligence;
    public int[] Weapons { get; } = new int[9];
    public int[] Armour { get; } = new int[6];
    public int[] Spells { get; } = new int[9];
}

internal sealed partial class Ultima2Surface
{
    private const byte MerchantTile = 0x68;
    private const byte PlainCounterTile = 0x7C;
    private const byte FirstDecoratedCounterTile = 0x80;
    private const int Cleric = 1;
    private const int Wizard = 2;
    private const int DrinkPrice = 5;
    private const int FoodPriceIndex = 3;
    private const int HorsePriceIndex = 4;
    private const int FoodBundle = 10_000;
    private const int SpellBundle = 5;
    private const int StockLimit = 100;
    private const int GoldLimit = 10_000;

    public Ultima2TradeState Trade { get; } = trade ?? new(0, 0, 0, 0);
    public Ultima2MerchantPrompt? MerchantPrompt { get; private set; }
    public Ultima2MerchantOutcome? LastMerchantOutcome { get; private set; }

    public Ultima2SurfaceResult PressMerchantKey(char key)
    {
        if (MerchantPrompt is not { } prompt)
            throw new InvalidOperationException("No merchant is waiting for input.");

        var result = prompt.Input == Ultima2MerchantInput.Confirmation
            ? ConfirmOffer(prompt, key is 'Y' or 'y')
            : key is >= '0' and <= '9'
                ? ChooseMerchantOption(prompt, key - '0')
                : Ultima2SurfaceResult.AwaitingMerchantInput;
        if (result == Ultima2SurfaceResult.AwaitingMerchantInput)
            return result;

        UpdateWorld(Map.Cell(X, Y));
        return IsDead ? Ultima2SurfaceResult.Died : result;
    }

    private Ultima2Merchant? MerchantAtCounter(int dx, int dy)
    {
        var counterX = X + dx;
        var counterY = Y + dy;
        var merchantX = counterX + dx;
        var merchantY = counterY + dy;
        const int split = Ultima2SurfaceMap.Width / 2;
        if ((uint)merchantX >= Ultima2SurfaceMap.Width || (uint)merchantY >= Ultima2SurfaceMap.Width ||
            Map.Cell(counterX, counterY) is not (PlainCounterTile or >= FirstDecoratedCounterTile) ||
            Map.Cell(merchantX, merchantY) != MerchantTile)
            return null;

        return (Area == Ultima2EarthArea.Town, X < split, Y < split) switch
        {
            (true, true, true) => Ultima2Merchant.Weapons,
            (true, false, true) => Ultima2Merchant.Armour,
            (true, true, false) => Ultima2Merchant.Tavern,
            (true, false, false) => Ultima2Merchant.Horse,
            (false, true, true) => Ultima2Merchant.Clues,
            (false, false, true) => Ultima2Merchant.Food,
            (false, true, false) => Ultima2Merchant.WizardSpells,
            (false, false, false) => Ultima2Merchant.ClericSpells
        };
    }

    private Ultima2SurfaceResult BeginMerchant(Ultima2Merchant merchant) => merchant switch
    {
        Ultima2Merchant.ClericSpells when Trade.Profession != Cleric =>
            FinishMerchant(Ultima2MerchantOutcome.WrongProfession, Ultima2MerchantMessage.RefuseCleric),
        Ultima2Merchant.WizardSpells when Trade.Profession != Wizard =>
            FinishMerchant(Ultima2MerchantOutcome.WrongProfession, Ultima2MerchantMessage.RefuseWizard),
        Ultima2Merchant.Food => AskMerchant(merchant, Ultima2MerchantInput.Confirmation,
            Ultima2MerchantMessage.FoodOffer, price: Price(FoodPriceIndex)),
        Ultima2Merchant.Horse => AskMerchant(merchant, Ultima2MerchantInput.Confirmation,
            Ultima2MerchantMessage.HorseOffer, price: Price(HorsePriceIndex)),
        _ => AskMerchant(merchant, Ultima2MerchantInput.Choice, merchant switch
        {
            Ultima2Merchant.Weapons => Ultima2MerchantMessage.WeaponsMenu,
            Ultima2Merchant.Armour => Ultima2MerchantMessage.ArmourMenu,
            Ultima2Merchant.Tavern => Ultima2MerchantMessage.TavernMenu,
            Ultima2Merchant.ClericSpells => Ultima2MerchantMessage.ClericMenu,
            Ultima2Merchant.WizardSpells => Ultima2MerchantMessage.WizardMenu,
            Ultima2Merchant.Clues => Ultima2MerchantMessage.ClueMenu,
            _ => throw new ArgumentOutOfRangeException(nameof(merchant))
        })
    };

    private Ultima2SurfaceResult ChooseMerchantOption(Ultima2MerchantPrompt prompt, int choice)
    {
        var merchant = prompt.Merchant;
        if (merchant == Ultima2Merchant.Clues)
            return BuyReply(choice * 100, Ultima2MerchantMessage.ClueReply, choice);
        if (prompt.Input == Ultima2MerchantInput.Tip)
            return BuyReply(choice, Ultima2MerchantMessage.TavernReply, choice);
        if (merchant == Ultima2Merchant.Tavern)
            return choice switch
            {
                1 => BuyReply(DrinkPrice, Ultima2MerchantMessage.TavernDrink, 1),
                2 => AskMerchant(merchant, Ultima2MerchantInput.Tip, Ultima2MerchantMessage.TavernTip),
                _ => FinishMerchant(Ultima2MerchantOutcome.InvalidChoice)
            };

        var maxChoice = merchant == Ultima2Merchant.Weapons ? 8 : 6;
        if (choice == 0 || choice > maxChoice)
            return FinishMerchant(Ultima2MerchantOutcome.InvalidChoice, merchant switch
            {
                Ultima2Merchant.ClericSpells => Ultima2MerchantMessage.InvalidCleric,
                Ultima2Merchant.WizardSpells => Ultima2MerchantMessage.InvalidWizard,
                _ => Ultima2MerchantMessage.InvalidEquipment
            });

        var item = merchant == Ultima2Merchant.WizardSpells && choice >= 4 ? choice + 3 : choice;
        return AskMerchant(merchant, Ultima2MerchantInput.Confirmation, merchant switch
        {
            Ultima2Merchant.Weapons => Ultima2MerchantMessage.ConfirmWeapons,
            Ultima2Merchant.Armour => Ultima2MerchantMessage.ConfirmArmour,
            Ultima2Merchant.ClericSpells => Ultima2MerchantMessage.ConfirmCleric,
            _ => Ultima2MerchantMessage.ConfirmWizard
        }, item, Price(merchant == Ultima2Merchant.Armour ? item * 2 : item));
    }

    private Ultima2SurfaceResult ConfirmOffer(Ultima2MerchantPrompt prompt, bool accepted)
    {
        if (!accepted)
            return FinishMerchant(Ultima2MerchantOutcome.Declined, prompt.Merchant switch
            {
                Ultima2Merchant.Food => Ultima2MerchantMessage.DeclineFood,
                Ultima2Merchant.Horse => Ultima2MerchantMessage.DeclineHorse,
                Ultima2Merchant.ClericSpells => Ultima2MerchantMessage.DeclineCleric,
                Ultima2Merchant.WizardSpells => Ultima2MerchantMessage.DeclineWizard,
                _ => Ultima2MerchantMessage.DeclineEquipment
            });
        if (!TryDebit(prompt.Price!.Value))
            return FinishMerchant(Ultima2MerchantOutcome.InsufficientGold, Ultima2MerchantMessage.InsufficientGold);

        switch (prompt.Merchant)
        {
            case Ultima2Merchant.Food:
                Food = (Food + FoodBundle) % (FoodBundle * StockLimit);
                return FinishMerchant(Ultima2MerchantOutcome.Purchased, Ultima2MerchantMessage.SoldFood);
            case Ultima2Merchant.Horse:
                Vehicle = Ultima2Vehicle.Horse;
                return FinishMerchant(Ultima2MerchantOutcome.Purchased, Ultima2MerchantMessage.SoldHorse);
            case Ultima2Merchant.Weapons:
                AddStock(Trade.Weapons, prompt.ItemId!.Value, 1);
                return FinishMerchant(Ultima2MerchantOutcome.Purchased, Ultima2MerchantMessage.SoldEquipment);
            case Ultima2Merchant.Armour:
                AddStock(Trade.Armour, prompt.ItemId!.Value, 1);
                return FinishMerchant(Ultima2MerchantOutcome.Purchased, Ultima2MerchantMessage.SoldEquipment);
            default:
                AddStock(Trade.Spells, prompt.ItemId!.Value, SpellBundle);
                return FinishMerchant(Ultima2MerchantOutcome.Purchased, prompt.Merchant == Ultima2Merchant.ClericSpells
                    ? Ultima2MerchantMessage.SoldCleric : Ultima2MerchantMessage.SoldWizard);
        }
    }

    private Ultima2SurfaceResult BuyReply(int price, Ultima2MerchantMessage message, int reply)
    {
        if (!TryDebit(price))
            return FinishMerchant(Ultima2MerchantOutcome.InsufficientGold, Ultima2MerchantMessage.InsufficientGold);

        if (message == Ultima2MerchantMessage.TavernDrink)
            random();
        if (message == Ultima2MerchantMessage.TavernReply)
            reply += Math.Sign(unchecked((sbyte)random()));
        return FinishMerchant(Ultima2MerchantOutcome.Purchased, message, reply is >= 0 and <= 9 ? reply : 0);
    }

    private bool TryDebit(int price)
    {
        if (Trade.Gold < price)
            return false;
        Trade.Gold -= price;
        return true;
    }

    private int Price(int index)
    {
        var statSum = unchecked((byte)(packedAttributes[(int)Ultima2Attribute.Charisma] +
            packedAttributes[(int)Ultima2Attribute.Intelligence]));
        var steps = index + 8 - (BitOperations.Log2(statSum) + 1);
        var previous = 4;
        var current = 4;
        for (var step = 0; step < steps; step++)
            (previous, current) = (current, (previous + current) % GoldLimit);
        return current;
    }

    private static void AddStock(int[] stock, int item, int amount) => stock[item - 1] = (stock[item - 1] + amount) % StockLimit;

    private Ultima2SurfaceResult AskMerchant(Ultima2Merchant merchant, Ultima2MerchantInput input,
        Ultima2MerchantMessage message, int? item = null, int? price = null)
    {
        var text = merchantText?.Invoke(message, item ?? 0);
        if (price.HasValue)
            text = text?.Replace("{gold}", price.Value.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        MerchantPrompt = new(merchant, input, item, price, text);
        return Ultima2SurfaceResult.AwaitingMerchantInput;
    }

    private Ultima2SurfaceResult FinishMerchant(Ultima2MerchantOutcome outcome, Ultima2MerchantMessage? message = null,
        int reply = 0)
    {
        MerchantPrompt = null;
        LastMerchantOutcome = outcome;
        IsActorDialogue = outcome == Ultima2MerchantOutcome.Purchased && message is Ultima2MerchantMessage.ClueReply or
            Ultima2MerchantMessage.TavernReply or Ultima2MerchantMessage.TavernDrink;
        LastDialogue = message.HasValue ? merchantText?.Invoke(message.Value, reply) : null;
        if (outcome == Ultima2MerchantOutcome.InsufficientGold)
        {
            report?.Invoke(Ultima2TurnEvent.CommandRefused);
            DosSound(Ultima2SoundCue.Refused);
        }
        return Ultima2SurfaceResult.MerchantResolved;
    }
}
