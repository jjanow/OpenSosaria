namespace OpenSosaria.Core;

/// <summary>The armourer, who buys and sells (overlay SHOPPES). See docs/re/ultima5/shops.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>A visit (routine b542).</summary>
    private async Task VisitArmourer(int member)
    {
        PrintFilledText("arms-welcome");
        await ReadCommandKey(Ultima5Input.AnyKey);
        PrintFilledText("arms-says");
        Print(text["arms-greeting", Random.Next(1)]);
        PrintText("arms-says-end");
        int key;
        do
            key = await ReadCommandKey(Ultima5Input.Choice, "BS ");
        while (key is not (' ' or 'B' or 'S'));
        var result = NothingBought;
        switch (key)
        {
            case ' ':
                PrintText("arms-leave");
                break;
            case 'B':
                PrintText("arms-buy");
                Print(OneOfFour("arms-pleased"));
                Print(OneOfFour("arms-stock-word"));
                result = await SellArms(member);
                break;
            case 'S':
                PrintText("arms-sell");
                await BuyArms(member);
                result = Angry;
                break;
        }
        PartFromCustomer(result);
    }

    /// <summary>The armourer's list (routine adc0): up to eight things by letters.</summary>
    private async Task<int> SellArms(int member)
    {
        const int widest = 12;
        var result = NothingBought;
        while (true)
        {
            PrintText("arms-list");
            var stock = rules.ArmsStock(shopNumber).ToArray();
            for (var place = 0; place < stock.Length; place++)
            {
                Put((byte)('a' + place));
                PrintText("arms-dots");
                var name = text["arms-name", stock[place]];
                Print(name.Length <= widest ? name : text["arms-short", stock[place]]);
                if (Current.Column != 0)
                    Put(NewLine);
            }
            Put(NewLine);
            Print(OneOfFour("arms-ask-which"));
            PrintText("arms-list-end");
            int key;
            do
                key = await ReadCommandKey(Ultima5Input.Choice, "ABCDEFGH"[..stock.Length] + EscapeKey);
            while (key is not (Ultima5Keys.Escape or ' ') && (key < 'A' || key >= 'A' + stock.Length));
            if (key is Ultima5Keys.Escape or ' ')
                return result;
            Put((byte)(key + 0x20));
            result = await SellPiece(result, stock[key - 'A'], member);
            if (result == Angry)
                return result;
        }
    }

    /// <summary>One piece is offered (routine ac3c).</summary>
    private async Task<int> SellPiece(int result, int arms, int member)
    {
        price = PriceFor(member, rules.ArmsPrice(arms));
        PrintText("arms-offer");
        PrintShopText(rules.ArmsText(arms));
        PrintText("arms-line");
        Print(OneOfFour("arms-ask-buy"));
        PrintText("arms-quote");
        if (await AskYesNo("arms-yes", "arms-no"))
        {
            ref var owned = ref State.Arms(arms);
            if (owned == Ultima5State.MostOfAThing)
            {
                PrintText("arms-full");
                PrintFilledText("arms-full-says");
                await ReadCommandKey(Ultima5Input.AnyKey);
            }
            else if (State.Gold < price)
            {
                PrintText("arms-poor");
                Print(OneOfFour("arms-poor-word"));
                PrintFilledText("arms-poor-end");
                return Angry;
            }
            else
            {
                Pay();
                ShowParty();
                if (arms is Arrows or Bolts)
                    owned = Ultima5State.MostOfAThing;
                else
                    Raise(ref owned, 1, Ultima5State.MostOfAThing);
                PrintFilledText("arms-sold");
                result = Bought;
            }
        }
        PrintText("arms-more");
        PrintText(result == NothingBought ? "arms-then" : State.Character(member).Sex == FemaleSign ? "arms-lady" : "arms-sir");
        return result;
    }

    private int NextArms(int arms) => FindOwned(AnyMember, Ultima5ThingList.Arms, arms);
    private int ArmsBefore(int arms) => FindOwnedBefore(AnyMember, Ultima5ThingList.Arms, arms);
    /// <summary>Whether the party has any arms that nobody wears (routine aee8).</summary>
    private bool HasArms => NextArms(-1) != -1;

    /// <summary>The party sells its arms from a list of four rows (routine b1f4).</summary>
    private async Task BuyArms(int member)
    {
        const int height = 5, rows = 4;
        if (!HasArms)
        {
            PrintFilledText("sell-nothing");
            return;
        }
        Print(OneOfFour("sell-ask"));
        PrintText("sell-quote");
        ShowTitle(text["sell-title"]);
        SelectWindow(PartyWindow);
        ShowItemWindow(height);
        int marked = NextArms(-1), first = marked;
        var row = ShowArmsForSale(ref marked, ref first);
        bool isRefused = false, isDone = false;
        while (!isDone)
        {
            var key = await ReadCommandKey(Ultima5Input.List);
            switch (key)
            {
                case Ultima5Keys.Enter or ' ':
                    isRefused = await BuyPiece(marked, member);
                    if (isRefused || !HasArms)
                    {
                        isDone = true;
                        continue;
                    }
                    row = ShowArmsForSale(ref marked, ref first);
                    PrintText("sell-more");
                    Print(OneOfFour("sell-ask-more"));
                    PrintText("sell-more-end");
                    continue;
                case Ultima5Keys.Escape:
                    isDone = true;
                    continue;
                case West or North or PageUpKey:
                    for (var step = key == PageUpKey ? rows : 1; step > 0; step--)
                    {
                        var before = ArmsBefore(marked);
                        if (marked != first)
                            marked = before;
                        else if (before >= 0)
                            marked = first = before;
                    }
                    break;
                case East or South or PageDownKey:
                    for (var step = key == PageDownKey ? rows : 1; step > 0; step--)
                    {
                        var next = NextArms(marked);
                        if (next < 0)
                            continue;
                        marked = next;
                        if (++row > rows)
                            first = NextArms(first);
                    }
                    break;
                case HomeKey:
                    marked = first = NextArms(-1);
                    break;
                case EndKey:
                    marked = first = ArmsBefore(Ultima5State.ArmsKinds);
                    for (var above = 1; above < rows && ArmsBefore(first) is not -1 and var before; above++)
                        first = before;
                    break;
                default:
                    continue;
            }
            row = ShowArmsForSale(ref marked, ref first);
        }
        ShowParty();
        ClearTitle();
        if (isRefused)
            return;
        PrintText("sell-farewell");
        Print(OneOfFour("sell-farewell-word"));
        PrintText("sell-farewell-end");
        if (HasArms)
            PrintFilledText("sell-says");
    }

    /// <summary>
    /// Draws the list (routine af10). When the last of the marked kind is gone, the mark goes to a neighbour.
    /// </summary>
    /// <returns>The row of the mark.</returns>
    private int ShowArmsForSale(ref int marked, ref int first)
    {
        const int end = 5;
        if (State.Arms(marked) == 0)
        {
            if (first == marked)
            {
                marked = ArmsBefore(marked);
                if (marked == -1)
                    marked = NextArms(-1);
                first = marked;
            }
            else
            {
                marked = NextArms(marked);
                if (marked == -1)
                {
                    marked = ArmsBefore(Ultima5State.ArmsKinds);
                    if (ArmsBefore(first) is >= 0 and var before)
                        first = before;
                }
            }
        }
        SelectWindow(PartyWindow);
        MoveCursor(1, 1);
        int row = 0, last = first;
        while (last != -1)
        {
            if (last == marked)
            {
                Put(Invert);
                row = Current.Row;
            }
            PrintThing((byte)'-', Ultima5ThingList.Arms, last);
            if (last == marked)
                Put(Invert);
            MoveCursor(Current.Row, 1);
            if (Current.Row == end)
                break;
            last = NextArms(last);
        }
        for (var blank = Current.Row; blank != end; blank++)
        {
            MoveCursor(blank, 1);
            PrintText("arms-blank");
        }
        bool above = ArmsBefore(first) != -1, below = last != -1 && NextArms(last) != -1;
        if (above || below)
        {
            MoveCursor(6, 6);
            OpenTitle();
            Put(above && below ? MoreBoth : above ? MoreAbove : MoreBelow);
            CloseTitle();
        }
        else
            DrawMiddleEdge();
        SelectWindow(MessageWindow);
        return row;
    }

    /// <summary>The armourer makes an offer for a piece (routine b106).</summary>
    /// <returns>Whether the armourer is angry about used ammunition.</returns>
    private async Task<bool> BuyPiece(int arms, int member)
    {
        if (arms is Arrows or Bolts)
        {
            PrintFilledText("sell-ammunition");
            return true;
        }
        PrintText("sell-line");
        if (rules.ArmsPrice(arms) == 0)
        {
            PrintFilledText("sell-cannot");
            return false;
        }
        price = (short)((uint)(ushort)(State.Character(member).Intelligence * rules.ArmsPrice(arms)) * 3 / 100 + 1);
        namedThing = text["arms-spoken", arms];
        if (namedThing == "")
            namedThing = text["arms-name", arms];
        PrintShopText(rules.SellText(Random.Next(7)));
        PrintText("sell-deal");
        int key;
        do
            key = await ReadCommandKey(Ultima5Input.YesNo);
        while (key is not ('Y' or 'N'));
        if (key == 'N')
            PrintText("sell-no");
        else
        {
            PrintFilledText("sell-yes");
            State.Gold = Ultima5State.More(State.Gold, price);
            Lower(ref State.Arms(arms), 1);
        }
        ShowGold();
        return false;
    }
}
