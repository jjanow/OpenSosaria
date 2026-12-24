namespace OpenSosaria.Core;

/// <summary>Taverns (overlay SHOPPES2): meals, drinks, rations and rumours. See docs/re/ultima5/shops.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Which letters and words a tavern uses (bd16).</summary>
    private int tavernStyle;
    /// <summary>Drinks in this visit (bd20). The program never sets it back, and so counts all since it was started.</summary>
    internal short Drinks { get; set; }
    private int meals, living;
    private const int NextRound = 0, ThrownOut = 1, NoSale = 2;

    /// <summary>The price for all who live (routine e1e0).</summary>
    private void CountMeals(int priceEach)
    {
        living = 0;
        for (var member = 0; member < State.PartyCount; member++)
            if (State.Character(member).Status != Ultima5Character.Dead)
                living++;
        meals = living;
        price = (short)(living * priceEach);
        Put(NewLine);
        Put(NewLine);
    }

    /// <summary>The Avatar is addressed (routine e28c). The active player is forgotten meanwhile.</summary>
    private void PrintSirOrLady()
    {
        State.ActivePlayer = None;
        PrintText(State.Character(0).Sex == MaleSign ? "tavern-sir" : "tavern-lady");
    }

    private bool CannotPay(string message)
    {
        if (State.Gold >= price)
            return false;
        PrintText(message);
        Print(keeperName);
        Put((byte)'.');
        Put(NewLine);
        return true;
    }

    /// <summary>The bill for all (routine e2bc). A meal fills the plate on the table before or behind the party.</summary>
    private int ServeAll()
    {
        Put(Quote);
        PrintText("tavern-price");
        PrintNumber(price, 1);
        PrintText("tavern-price-for");
        if (living is >= 2 and <= 6)
            PrintText($"tavern-count-{living}");
        PrintText("tavern-price-end");
        PrintSirOrLady();
        Put((byte)'.');
        if (CannotPay("tavern-poor"))
            return ThrownOut;
        Pay();
        if (meals == 0)
            Drinks++;
        else
        {
            State.Food = Ultima5State.More(State.Food, meals);
            if (State.Cell(State.Y - 1, State.X) == TableTile)
            {
                State.Cell(State.Y - 1, State.X) = PlateSouthTile;
                Redraw();
            }
            else if (State.Cell(State.Y + 1, State.X) == TableTile)
            {
                State.Cell(State.Y + 1, State.X) = PlateNorthTile;
                Redraw();
            }
        }
        PrintText("tavern-enjoy");
        return NextRound;
    }

    private int SellMeals()
    {
        Put(rules.TavernLetter(TavernGoods.Meals, tavernStyle));
        CountMeals(rules.MealPrice(shopNumber));
        return ServeAll();
    }

    /// <summary>Drinks for all, or a glass of wine (routine e3d4). After three the keeper asks whether it is not enough.</summary>
    private async Task<int> SellDrinks()
    {
        const int enough = 3;
        const byte staggers = 25;
        var letter = rules.TavernLetter(TavernGoods.Drinks, tavernStyle);
        Put(letter);
        if (Drinks == enough)
        {
            PrintText("tavern-pardon");
            PrintSirOrLady();
            PrintText("tavern-pardon-says");
            Print(keeperName);
            PrintText("tavern-enough");
            if (await AskYesNo("tavern-enough-yes", "tavern-enough-no"))
                return NextRound;
            State.Drunkenness = staggers;
            Lower(ref State.Karma, 1);
        }
        CountMeals(1);
        if (letter != 'W')
        {
            meals = 0;
            return ServeAll();
        }
        PrintText("tavern-wines");
        PrintSirOrLady();
        PrintText("tavern-wines-line");
        for (var wine = 0; wine < 6; wine++)
            PrintText($"wine-{wine}");
        PrintText("wine-choose");
        int key;
        do
            key = await ReadCommandKey(Ultima5Input.Choice, "ABCDEF ");
        while (key is not (' ' or >= 'A' and <= 'F'));
        if (key != ' ')
        {
            Put((byte)key);
            PrintText("wine-choice");
            PrintSirOrLady();
            Put((byte)'.');
            var offered = price;
            price = rules.WinePrice(key - 'A');
            if (CannotPay("wine-poor"))
                return ThrownOut;
            Pay();
            price = offered;
            Drinks++;
            PrintText("wine-enjoy");
        }
        Put(NewLine);
        Put(NewLine);
        if (key != ' ')
            return NextRound;
        PrintShopText("tavern-no-wine");
        return NoSale;
    }

    /// <summary>Rations of 25 (routine e560). The hungry poor get a crust.</summary>
    private async Task<int> SellRations(int member)
    {
        const int ration = 25, hungry = 3;
        Put(rules.TavernLetter(TavernGoods.Rations, tavernStyle));
        Put(NewLine);
        Put(NewLine);
        price = PriceFor(member, rules.RationPrice(shopNumber));
        Put(Quote);
        PrintShopText(rules.RationText(Random.Next(6)));
        PrintText("rations-ask");
        var wanted = await ReadNumber(2);
        if (wanted == 0)
        {
            PrintText("rations-none");
            return NoSale;
        }
        var left = wanted;
        do
        {
            if (State.Gold >= price)
            {
                State.Gold = Ultima5State.Less(State.Gold, price);
                State.Food = Ultima5State.More(State.Food, ration);
                continue;
            }
            PrintText("rations-poor-line");
            if (wanted != left)
            {
                PrintText("rations-only");
                PrintNumber(wanted - left, 1);
                PrintText("rations-only-end");
                return NextRound;
            }
            if (State.Food < hungry)
            {
                State.Food = Ultima5State.More(State.Food, Random.Next(1) + 1);
                PrintShopText("rations-crust");
            }
            else
            {
                PrintText("rations-out");
                PrintText("rations-yells");
                Print(keeperName);
                PrintText("rations-out-end");
            }
            return ThrownOut;
        }
        while (State.Food != Ultima5State.MostGoldOrFood && --left != 0);
        PrintText("rations-end");
        Overcharge();
        return NextRound;
    }

    /// <summary>The keeper knows who can say more about 26 words, for a price (routine e6e8).</summary>
    private async Task<int> SellRumour()
    {
        const int words = 26;
        Put(rules.TavernLetter(TavernGoods.Rumours, tavernStyle));
        PrintText("rumour-line");
        int word;
        while (true)
        {
            PrintText("rumour-ask");
            PrintSirOrLady();
            PrintText("rumour-respond");
            typed = await ReadLine(TypedLength);
            PrintText("rumour-typed");
            if (typed == "")
                return NextRound;
            for (word = 0; word < words && !IsTyped(text["rumour-word", word]);)
                word++;
            if (word < words)
                break;
            PrintText("rumour-unknown");
        }
        price = rules.RumourPrice(word);
        PrintShopText("rumour-fee");
        PrintText("rumour-fair");
        if (!await AskYesNo("rumour-yes", "rumour-no"))
            return NextRound;
        if (State.Gold < price)
        {
            PrintText("rumour-poor");
            PrintSirOrLady();
            PrintShopText("rumour-too-poor");
            return ThrownOut;
        }
        State.Gold -= price;
        ShowParty();
        namedThing = text["rumour-person", word];
        namedPlace = text["rumour-place", rules.RumourPlaces[word]];
        PrintShopText(rules.RumourText(Random.Next(3)));
        PrintText("rumour-says");
        Print(keeperName);
        PrintText("rumour-end");
        return NextRound;
    }

    /// <summary>A visit (routine e84c). Rumours are only for those who have bought something.</summary>
    private async Task VisitTavern(int member)
    {
        const int wide = 15;
        tavernStyle = rules.TavernStyles[shopNumber];
        var hasBought = false;
        if (!rules.PlaysAsProgram)
            Drinks = 0;
        GreetCustomer();
        if (!await WantsToTrade("tavern-yes", "tavern-no"))
        {
            PartFromCustomer(NothingBought);
            return;
        }
        PrintShopText(rules.TavernText(tavernStyle));
        Put(Quote);
        Put((byte)' ');
        if (Current.Column >= wide)
            Put(NewLine);
        while (true)
        {
            var result = -1;
            while (result < 0)
            {
                var key = await ReadCommandKey(Ultima5Input.Choice, rules.TavernLetters(tavernStyle, hasBought) + EscapeKey);
                if (key is ' ' or Ultima5Keys.Escape or Ultima5Keys.Enter)
                {
                    PartFromCustomer(hasBought ? Bought : NothingBought);
                    return;
                }
                if (key == rules.TavernLetter(TavernGoods.Meals, tavernStyle))
                    result = SellMeals();
                else if (key == rules.TavernLetter(TavernGoods.Drinks, tavernStyle))
                    result = await SellDrinks();
                else if (key == rules.TavernLetter(TavernGoods.Rations, tavernStyle))
                    result = await SellRations(member);
                else if (key == rules.TavernLetter(TavernGoods.Rumours, tavernStyle) && hasBought)
                    result = await SellRumour();
            }
            if (result == ThrownOut)
                return;
            hasBought |= result != NoSale;
            ShowParty();
            PrintText("tavern-more");
            if (!await AskYesNo("tavern-more-yes", "tavern-more-no"))
            {
                PartFromCustomer(hasBought ? Bought : NothingBought);
                return;
            }
            PrintShopText(rules.TavernMoreText(tavernStyle));
            Put(Quote);
            Put((byte)' ');
        }
    }
}

/// <summary>What taverns sell.</summary>
internal enum TavernGoods { Meals, Drinks, Rations, Rumours }
