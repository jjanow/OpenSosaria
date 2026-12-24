namespace OpenSosaria.Core;

/// <summary>Shipwrights (overlay SHOPPES2). See docs/re/ultima5/shops.md.</summary>
public sealed partial class Ultima5Session
{
    private const byte OrderedShip = 0x80, OrderedSkiff = 0x40, NewShip = OrderedShip | 2;
    private bool lacksGoldForShip, hasBoughtShip;

    /// <summary>A visit (routine ec9c).</summary>
    private async Task VisitShipwright(int member)
    {
        (lacksGoldForShip, hasBoughtShip) = (false, false);
        GreetCustomer();
        if (await WantsToTrade("ship-yes", "ship-no"))
            await SellShips(member);
        if (!lacksGoldForShip)
            PartFromCustomer(hasBoughtShip ? Bought : NothingBought);
    }

    private bool CanPayForShip(int amount)
    {
        if (amount <= State.Gold)
            return true;
        PrintShopText("ship-poor");
        PrintFilledText("ship-yells");
        lacksGoldForShip = true;
        return false;
    }

    /// <summary>The deal is made (routine e9ee). A ship waits at the place's own mooring.</summary>
    /// <returns>Whether that is all.</returns>
    internal async Task<bool> CloseShipDeal(int member, bool pays, bool delivers)
    {
        if (delivers)
        {
            PrintShopText("ship-mooring");
            (State.OrderX, State.OrderY) = (rules.ShipX[shopNumber], rules.ShipY[shopNumber]);
        }
        if (pays)
        {
            State.Gold -= price;
            hasBoughtShip = true;
            Overcharge();
        }
        ShowParty();
        PrintShopText("ship-anything-more");
        // The program compares the sex with a letter that no member has, so everyone is a sir.
        PrintText(State.Character(member).Sex == (rules.PlaysAsProgram ? (byte)'F' : FemaleSign) ? "ship-lady" : "ship-sir");
        PrintText("ship-more");
        return !await AskYesNo("ship-more-yes", "ship-more-no");
    }

    /// <summary>Frigates and skiffs (routine ea88).</summary>
    private async Task SellShips(int member)
    {
        const int tooMuch = 10000;
        while (true)
        {
            PrintShopText("ship-choice");
            switch (await ReadCommandKey(Ultima5Input.Choice, "FS" + EscapeKey))
            {
                case Ultima5Keys.Escape or ' ':
                    return;
                case 'F' when (State.Order & (OrderedShip | OrderedSkiff)) != 0:
                    PrintText("ship-frigate");
                    PrintShopText("ship-second");
                    if (await AskYesNo("ship-second-yes", "ship-second-no"))
                        CanPayForShip(tooMuch);
                    else
                        await SellShips(member);
                    return;
                case 'F':
                    PrintText("ship-frigate");
                    price = PriceFor(member, rules.FrigatePrice(shopNumber));
                    PrintShopText("ship-frigate-praise");
                    PrintShopText("ship-asks");
                    if (!await AskYesNo("ship-frigate-yes", "ship-frigate-no") || !CanPayForShip(price))
                        return;
                    State.Order = NewShip;
                    if (await CloseShipDeal(member, pays: true, delivers: true))
                        return;
                    break;
                case 'S':
                    PrintText("ship-skiff");
                    price = PriceFor(member, rules.SkiffPrice(shopNumber));
                    PrintShopText("ship-skiff-praise");
                    PrintShopText("ship-asks");
                    if (!await AskYesNo("ship-skiff-yes", "ship-skiff-no") || !CanPayForShip(price))
                        return;
                    bool pays = true, delivers = false;
                    if ((State.Order & OrderedShip) != 0)
                    {
                        PrintShopText("ship-skiff-aboard");
                        State.Order++;
                    }
                    else if ((State.Order & OrderedSkiff) != 0)
                    {
                        PrintShopText("ship-one-skiff");
                        pays = false;
                    }
                    else
                    {
                        State.Order = OrderedSkiff;
                        delivers = true;
                    }
                    if (await CloseShipDeal(member, pays, delivers))
                        return;
                    break;
            }
        }
    }
}
