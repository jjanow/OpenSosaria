namespace OpenSosaria.Core;

/// <summary>Shops that sell things. See docs/re/ultima4/shops.md.</summary>
public sealed partial class Ultima4Session
{
    /// <summary>
    /// The seller behind a counter whose sign ends at a row of the towne (routine a686). A towne has at most one seller of
    /// each kind.
    /// </summary>
    private Task TalkToSeller(byte row)
    {
        const int healer = 5, stables = 8, seer = 9;
        const byte stablesRow = 0x18, seerRow = 0x19, serpentHealerRow = 18;
        var kind = rules.SellerAt(Party.Location, row);
        if (kind < 0 && row == stablesRow && Party.Location == Ultima4Places.Buccaneers)
            kind = stables;
        if (kind < 0 && row == seerRow && Party.Location == Ultima4Places.Castle)
            kind = seer;
        // The table has another row for this healer, so that in the program nobody answers.
        if (kind < 0 && row == serpentHealerRow && Party.Location == Ultima4Places.SerpentsHold && !PlaysAsProgram)
            kind = healer;
        return kind switch
        {
            0 => VisitSmith(Weaponsmith, rules.ShopAt("weapon-shop-at", Party.Location)),
            1 => VisitSmith(Armourer, rules.ShopAt("armour-shop-at", Party.Location)),
            2 => VisitProvisioner(rules.ShopAt("food-shop-at", Party.Location)),
            3 => VisitTavern(rules.ShopAt("tavern-at", Party.Location)),
            4 => VisitHerbalist(rules.ShopAt("herb-shop-at", Party.Location)),
            healer => VisitHealer(rules.ShopAt("healer-at", Party.Location)),
            6 => VisitInn(rules.ShopAt("inn-at", Party.Location)),
            7 => VisitGuild(rules.ShopAt("guild-at", Party.Location)),
            stables => VisitStables(),
            seer => VisitSeer(),
            _ => Say("no-response")
        };
    }

    /// <summary>
    /// What the shops for weapons and for armour have different: names of texts and tables, small habits, and which part of
    /// the price they pay. The program's armouries pay as well as its weapon shops.
    /// </summary>
    private sealed record Smith(string Prefix, string Goods, char LastLetter, char Separator, bool NamesMany, int PaysOneIn);

    private static readonly Smith
        Weaponsmith = new("weapon-shop", "weapon", 'O', '-', true, ProgramPaysOneIn), Armourer = new("armour-shop", "armour", 'G', ' ', false, 4);
    private const int ProgramPaysOneIn = 2;

    private Ultima4Words Stock(Smith smith) => smith == Weaponsmith ? Party.Weapons : Party.Armours;
    private Task DrawStock(Smith smith) => smith == Weaponsmith ? DrawWeapons() : DrawArmour();

    // Routines d085 and d4ae
    private async Task VisitSmith(Smith smith, int shop)
    {
        ClearParty();
        await DrawStock(smith);
        await Say($"{smith.Prefix}-welcome");
        await Print(text[$"{smith.Prefix}-name", shop]);
        await Say($"{smith.Prefix}-owner-line");
        await Print(text[$"{smith.Prefix}-owner", shop]);
        await Say($"{smith.Prefix}-buy-or-sell");
        while (true)
        {
            var key = await ReadKey(Ultima4Input.Choice, "BS");
            var letter = char.ToLowerInvariant((char)(byte)key);
            if (letter is 'b' or 's')
            {
                Put(letter);
                NewLine();
                await (letter == 'b' ? BuyFrom(smith, shop) : SellTo(smith));
                break;
            }
            if (letter is ' ' or '\n' or '\r' or '\u001b')
            {
                NewLine();
                break;
            }
            Sound(Refused);
        }
        LeaveShop(borderFirst: true);
        NewLine();
        await Print(text[$"{smith.Prefix}-owner", shop]);
        await Say($"{smith.Prefix}-farewell");
    }

    /// <summary>Puts the party back into the window that showed the stock.</summary>
    private void LeaveShop(bool borderFirst = false)
    {
        if (borderFirst)
            DrawPartyBorder();
        ClearParty();
        if (!borderFirst)
            DrawPartyBorder();
        ShowParty();
    }

    // Routines cd80 and d1d0
    private async Task BuyFrom(Smith smith, int shop)
    {
        const int choices = 4, digits = 2;
        var stock = rules.ShopStock(smith.Prefix, shop, choices);
        if (smith.NamesMany)
            NewLine();
        await Say($"{smith.Prefix}-very-well");
        do
        {
            await Say($"{smith.Prefix}-goods");
            foreach (var item in stock)
            {
                if (item == 0)
                    continue;
                Put((char)('A' + item));
                Put(smith.Separator);
                await Print(text[smith.Goods, item]);
                if (smith.NamesMany)
                    Put('s');
                NewLine();
            }
            if (!smith.NamesMany)
                NewLine();
            int chosen;
            while (true)
            {
                chosen = await ReadChoice(text[$"{smith.Prefix}-choice"], 'B', smith.LastLetter) - 'A';
                if (chosen < 0 || Array.IndexOf(stock, (byte)chosen) >= 0)
                    break;
                Sound(Refused);
            }
            if (chosen < 0)
                break;
            var price = rules.Price(smith.Prefix, chosen);
            if (Party.Gold < price)
                await Say($"{smith.Prefix}-not-one");
            else
            {
                NewLine();
                await Print(text[$"{smith.Prefix}-praise", chosen]);
                NewLine();
                await Say($"{smith.Prefix}-how-many");
                var count = await ReadNumber(digits);
                if (count > 0)
                    await Pay(price, count, chosen);
                else if (count == 0 || !smith.NamesMany)
                    await Say($"{smith.Prefix}-too-bad");
                else
                    Sound(Refused);
            }
            await Say($"{smith.Prefix}-anything-else");
        }
        while (await ReadYesNo() == 'Y');
        if (smith.NamesMany)
            NewLine();

        // Routines cd1d and d16d
        async Task Pay(int price, int count, int item)
        {
            // The program's product has sixteen bits, so that many dear things may cost next to nothing.
            var cost = PlaysAsProgram ? (ushort)(price * count) : price * count;
            if (Party.Gold < cost)
            {
                await Say($"{smith.Prefix}-not-enough");
                return;
            }
            Party.Gold -= (ushort)cost;
            ShowGold();
            var owned = Stock(smith);
            owned[item] = (ushort)Math.Min(owned[item] + count, MaximumStock);
            await DrawStock(smith);
            NewLine();
            await Print(text[$"{smith.Prefix}-owner", shop]);
            await Say($"{smith.Prefix}-bought");
        }
    }

    /// <summary>The shop pays a part of the price (routines cebe and d2f8).</summary>
    private async Task SellTo(Smith smith)
    {
        const int digits = 2;
        var owned = Stock(smith);
        var hasDealt = false;
        var paysOneIn = PlaysAsProgram ? ProgramPaysOneIn : smith.PaysOneIn;
        await Say($"{smith.Prefix}-sell");
        while (true)
        {
            (Row, Column) = (WindowRow, WindowColumn);
            var item = await ReadChoice(text[$"{smith.Prefix}-sell-choice"], 'B', (char)(smith.LastLetter + 1)) - 'A';
            NewLine();
            if (item < 0)
                return;
            if (owned[item] == 0)
            {
                await Say($"{smith.Prefix}-not-owned");
                // The program looks at the last answer, which there is only after an offer.
                if (PlaysAsProgram && !hasDealt)
                    return;
                continue;
            }
            var count = 1;
            var price = rules.Price(smith.Prefix, item);
            if (owned[item] == 1)
            {
                await Say($"{smith.Prefix}-offer-one");
                PutNumber(price / paysOneIn, 1);
                await Say($"{smith.Prefix}-offer-one-for");
                await Print(text[smith.Goods, item]);
            }
            else
            {
                await Say($"{smith.Prefix}-sell-many");
                await Print(text[smith.Goods, item]);
                await Say($"{smith.Prefix}-sell-how-many");
                count = await ReadNumber(digits);
                if (count <= 0)
                {
                    if (count < 0 && smith.NamesMany)
                        Sound(Refused);
                    else
                        await Say($"{smith.Prefix}-sell-too-bad");
                    return;
                }
                if (owned[item] < count)
                {
                    await Say($"{smith.Prefix}-sell-too-many");
                    return;
                }
                await Say($"{smith.Prefix}-offer");
                PutNumber(price * count / paysOneIn, 1);
                await Say($"{smith.Prefix}-offer-for");
                await Say(count < 2 ? $"{smith.Prefix}-offer-it" : $"{smith.Prefix}-offer-them");
            }
            await Say($"{smith.Prefix}-deal");
            var answer = await ReadYesNo();
            if (answer < 'N')
                return;
            hasDealt = true;
            if (answer == 'N')
            {
                await Say($"{smith.Prefix}-no-deal");
                continue;
            }
            owned[item] -= (ushort)count;
            Party.Gold = (ushort)Math.Min(Party.Gold + price * count / paysOneIn, MaximumGold);
            ShowGold();
            await DrawStock(smith);
            await Say($"{smith.Prefix}-sold");
        }
    }

    /// <summary>
    /// The blind herbalist trusts the party to name the sum it pays (routine caf6). What is owed costs honesty, justice and
    /// honour.
    /// </summary>
    private async Task VisitHerbalist(int shop)
    {
        const int countDigits = 2, goldDigits = 3, trust = 2, smallTheft = 4, smallDebt = 12;
        await Say("herb-shop-welcome");
        await Print(text["herb-shop-name", shop]);
        ClearParty();
        await DrawReagents();
        await Say("herb-shop-i-am");
        await Print(text["herb-shop-owner", shop]);
        await Say("herb-shop-need");
        if (await ReadYesNo() == 'Y')
        {
            await Say("herb-shop-very-well");
            do
            {
                await Say("herb-shop-goods");
                var herb = await ReadChoice(text["herb-shop-choice"], 'A', 'F') - 'A';
                if (herb < 0)
                    break;
                var price = rules.HerbPrice(shop, herb);
                await Say("herb-shop-sell");
                await Print(text["herb", herb]);
                await Say("herb-shop-for");
                PutNumber(price, 1);
                await Say("herb-shop-how-many");
                await Buy(herb, price, await ReadNumber(countDigits));
                await Say("herb-shop-anything-else");
            }
            while (await ReadYesNo() == 'Y');
        }
        LeaveShop();
        NewLine();
        await Print(text["herb-shop-owner", shop]);
        await Say("herb-shop-farewell");

        async Task Buy(int herb, int price, int count)
        {
            if (count < 1)
            {
                await Say("herb-shop-none");
                return;
            }
            await Say("herb-shop-cost");
            PutNumber(price * count, 1);
            await Say("herb-shop-you-pay");
            var paid = await ReadNumber(goldDigits);
            if (paid <= 0)
            {
                if (paid < 0)
                    Sound(Refused);
                return;
            }
            Ultima4Virtue[] virtues = [Ultima4Virtue.Honesty, Ultima4Virtue.Justice, Ultima4Virtue.Honor];
            var owed = price * count - paid;
            if (owed > 0)
                foreach (var virtue in virtues)
                    await LowerKarma(virtue, owed < smallDebt ? smallTheft : owed / 3);
            if (Party.Gold < paid)
            {
                await Say("herb-shop-not-enough");
                return;
            }
            // Even who paid too little is a little better for having paid.
            foreach (var virtue in virtues)
                RaiseKarma(virtue, trust);
            Party.Gold -= (ushort)paid;
            ShowGold();
            var herbs = Party.Reagents;
            herbs[herb] = (ushort)Math.Min(herbs[herb] + count, MaximumStock);
            await DrawReagents();
            await Say("herb-shop-very-good");
        }
    }

    // Routine d61e
    private async Task VisitGuild(int shop)
    {
        ClearParty();
        await DrawEquipment();
        await Say("guild-welcome");
        await PrintOwner();
        await Say("guild-question");
        await PrintOwner();
        await Say("guild-welcome-to");
        await Print(text["guild-name", shop]);
        await Say("guild-see-goods");
        while (await ReadYesNo() == 'Y')
        {
            NewLine();
            await PrintOwner();
            await Say("guild-goods");
            var item = await ReadChoice(text["guild-choice"], 'A', 'D') - 'A';
            if (item < 0)
                break;
            NewLine();
            await Print(text["guild-praise", item]);
            await Say("guild-buy");
            var answer = await ReadYesNo();
            if (answer != 'Y')
            {
                if (answer == 'N')
                    await Say("guild-refused");
                break;
            }
            var price = rules.Price("guild", item);
            if (Party.Gold < price)
            {
                LeaveShop();
                await Say("guild-not-enough");
                return;
            }
            var count = rules.GuildQuantity(item);
            switch (item)
            {
                case 0: Party.Torches = More(Party.Torches); break;
                case 1: Party.Gems = More(Party.Gems); break;
                case 2: Party.Keys = More(Party.Keys); break;
                default: Party.Sextants = More(Party.Sextants); break;
            }
            Party.Gold -= price;
            await Say("guild-fine");
            ShowGold();
            await DrawEquipment();
            NewLine();
            await PrintOwner();
            await Say("guild-see-more");

            ushort More(ushort owned) => (ushort)Math.Min(owned + count, MaximumStock);
        }
        LeaveShop();
        NewLine();
        await PrintOwner();
        await Say("guild-farewell");

        Task PrintOwner() => Print(text["guild-owner", shop]);
    }

    /// <summary>A horse for each member, which the party then rides at once (routine d596).</summary>
    private async Task VisitStables()
    {
        const int price = 100;
        await Say("stables-welcome");
        var answer = await ReadYesNo();
        if (answer == 'Y')
        {
            await Say("stables-only");
            PutNumber(Party.Size, 1);
            await Say("stables-price");
            answer = await ReadYesNo();
            if (answer == 'Y')
            {
                if (Party.Gold < Party.Size * price)
                {
                    await Say("stables-not-enough");
                    return;
                }
                Party.Gold -= (ushort)(Party.Size * price);
                ShowGold();
                await Say("stables-sold");
                Party.Transport = Ultima4WorldTiles.HorseWest;
            }
            else if (answer == 'N')
                await Say("stables-no-deal");
        }
        else if (answer == 'N')
            await Say("stables-refused");
    }

    // Routine e088
    private async Task VisitProvisioner(int shop)
    {
        const int digits = 3, packWeight = 2500;
        await Say("food-shop-welcome");
        await Print(text["food-shop-name", shop]);
        await Say("food-shop-owner-line");
        await Print(text["food-shop-owner", shop]);
        await Say("food-shop-interest");
        var answer = await ReadYesNo();
        if (answer != 'Y')
        {
            if (answer == 'N')
                await Say("food-shop-refused");
            return;
        }
        var price = rules.Price("food-shop", shop);
        await Say("food-shop-only");
        PutNumber(price, 1);
        await Say("food-shop-gold");
        do
        {
            await Say("food-shop-how-many");
            var count = await ReadNumber(digits);
            // The program keeps this number in a signed byte.
            if (PlaysAsProgram)
                count = unchecked((sbyte)count);
            if (count < 1)
            {
                await Say("food-shop-too-bad");
                break;
            }
            if (Party.Gold < count * price)
            {
                if (Party.Gold < price)
                {
                    await Say("food-shop-none");
                    break;
                }
                await Say("food-shop-can-afford");
                PutNumber(Party.Gold / price, 1);
                await Say("food-shop-packs");
                continue;
            }
            Party.Food = (uint)Math.Min(Party.Food + count * packWeight, Ultima4Party.MaximumFood);
            Party.Gold -= (ushort)(count * price);
            ShowParty();
            await Say("food-shop-anything-else");
            answer = await ReadYesNo();
        }
        while (answer == 'Y');
        await Say("food-shop-farewell");
    }

    // Routine dfaf
    private async Task VisitTavern(int shop)
    {
        var mugs = 0;
        NewLine();
        await PrintKeeper();
        await Say("tavern-welcome");
        await Print(text["tavern-name", shop]);
        NewLine();
        do
        {
            await PrintKeeper();
            await Say("tavern-food-or-ale");
            char order;
            while ((order = UpperCase(await ReadKey(Ultima4Input.Choice, "FA"))) is not ('F' or 'A'))
            {
                if (order is ' ' or '\u001b' or '\r')
                {
                    NewLine();
                    return;
                }
                Sound(Refused);
            }
            Put(order);
            NewLine();
            if (!await (order == 'F' ? SellMeals() : SellAle()))
                break;
            ShowParty();
            await Say("tavern-something-else");
        }
        while (await ReadYesNo() == 'Y');
        await Say("tavern-farewell");

        Task PrintKeeper() => Print(text["tavern-owner", shop]);

        // Routine dd24. False when the keeper has had enough.
        async Task<bool> SellMeals()
        {
            const int digits = 2, mealWeight = 100;
            var price = rules.Price("tavern", shop);
            await Say("tavern-specialty-is");
            await Print(text["tavern-specialty", shop]);
            await Say("tavern-costs");
            PutNumber(price, 1);
            await Say("tavern-how-many");
            var count = await ReadNumber(digits);
            if (count < 1)
            {
                if (count < 0)
                    Sound(Refused);
                return false;
            }
            for (var served = 0; served < count; served++)
            {
                if (Party.Gold < price)
                {
                    if (served == 0)
                    {
                        await Say("tavern-cannot-afford");
                        return false;
                    }
                    await Say("tavern-can-afford");
                    PutNumber(served, 1);
                    await Say("tavern-plate");
                    if (served != 1)
                        Put('s');
                    Put('.');
                    NewLine();
                    break;
                }
                Party.Gold -= price;
                Party.Food = Math.Min(Party.Food + mealWeight, Ultima4Party.MaximumFood);
                ShowParty();
            }
            return true;
        }

        // Routine de35: a good tip loosens the keeper's tongue.
        async Task<bool> SellAle()
        {
            const int mostMugs = 3, digits = 2, price = 2, topics = 7, topicLength = 14, lettersCompared = 16, mandrake = 3;
            if (mugs == mostMugs)
            {
                NewLine();
                await PrintKeeper();
                await Say("tavern-too-many");
                return false;
            }
            mugs++;
            await Say("tavern-mug");
            var paid = await ReadNumber(digits);
            if (paid < 1)
            {
                if (paid < 0)
                    Sound(Refused);
                return false;
            }
            if (paid < price)
            {
                await Say("tavern-will-not-pay");
                return false;
            }
            if (Party.Gold < paid)
            {
                await Say("tavern-no-gold");
                return false;
            }
            Party.Gold -= (ushort)paid;
            ShowGold();
            if (paid > price)
            {
                await Say("tavern-what-to-know");
                var topic = FindWord(await ReadLine(topicLength), "tavern-topic", topics, lettersCompared);
                // Mandrake has two names.
                if (topic == topics - 1)
                    topic = mandrake;
                // A keeper knows the matter of their own tavern and those of the ones after it.
                if (topic < shop)
                    await Say("tavern-no-help");
                else
                {
                    while (paid < rules.TopicPrice(topic))
                    {
                        await Say("tavern-foggy");
                        var more = await ReadNumber(digits);
                        if (more < 1)
                        {
                            await Say("tavern-sorry");
                            return false;
                        }
                        if (Party.Gold < more)
                        {
                            await Say("tavern-not-that-much");
                            await Say("tavern-sorry-then");
                            return false;
                        }
                        Party.Gold -= (ushort)more;
                        ShowGold();
                        paid += more;
                    }
                    NewLine();
                    await PrintKeeper();
                    await Say("tavern-says");
                    await PrintLine(text["tavern-reply", topic]);
                }
            }
            await Say("tavern-anything-else");
            return await ReadYesNo() == 'Y';
        }
    }
}

public sealed partial class Ultima4Rules
{
    private const int SellersPerPlace = 8;

    /// <summary>The kind of the seller whose counter ends at a row, or -1 (2ccc).</summary>
    internal int SellerAt(int location, byte row) =>
        Table("sellers").Slice(location * SellersPerPlace, SellersPerPlace).LastIndexOf(row);

    /// <summary>Which shop of a kind a towne has, from 0.</summary>
    internal int ShopAt(string kind, int location) => Table(kind)[location] - 1;

    internal byte[] ShopStock(string shops, int shop, int count) => Table($"{shops}-stock").Slice(shop * count, count).ToArray();

    internal ushort Price(string shops, int item) => Word($"{shops}-price", item);

    internal byte HerbPrice(int shop, int herb)
    {
        const int herbsSold = 6;
        return Table("herb-shop-price")[shop * herbsSold + herb];
    }

    internal ushort GuildQuantity(int item) => Word("guild-quantity", item);

    /// <summary>What a keeper must have been paid to talk about something (5ef8).</summary>
    internal ushort TopicPrice(int topic) => Word("tavern-topic-price", topic);
}
