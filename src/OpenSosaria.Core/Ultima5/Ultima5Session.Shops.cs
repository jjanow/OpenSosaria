namespace OpenSosaria.Core;

/// <summary>What all shops share, with the guild, the herbalist, the stables and the healer (overlay SHOPPES). See docs/re/ultima5/shops.md.</summary>
public sealed partial class Ultima5Session
{
    private const string ShopTexts = "SHOPPE.DAT";
    /// <summary>What a visit ends with: thanks, a farewell, or no words as the keeper is angry.</summary>
    private const int NothingBought = 0, Bought = 1, Angry = -1;
    private const byte FemaleSign = 0x0C, MaleSign = 0x0B;

    /// <summary>What the marks in shop texts stand for: a price (b118), an amount (b11a), a thing or person (ab00), a place (ac62).</summary>
    private short price, shopAmount;
    private string namedThing = "", namedPlace = "";

    /// <summary>
    /// Prints a text in which marks stand for names and numbers, and bytes above 7F for words of the conversations' list (routine a2b6).
    /// </summary>
    private void PrintFilled(string value)
    {
        var filled = new System.Text.StringBuilder();
        for (var i = 0; i < value.Length; i++)
        {
            var mark = value[i];
            if (mark >= 0x80)
            {
                filled.Append(' ').Append(text["talk-word", mark - 0x7F]);
                if (i + 1 < value.Length && value[i + 1] < 0x80)
                    filled.Append(' ');
                continue;
            }
            const int noon = 12, evening = 18;
            filled.Append(mark switch
            {
                '#' => shopName,
                '$' => keeperName,
                '%' => price.ToString(),
                '^' => shopAmount.ToString(),
                '&' => namedThing,
                '*' => namedPlace,
                '@' => text[State.Hour < noon ? "shop-morning" : State.Hour < evening ? "shop-afternoon" : "shop-evening"],
                _ => mark.ToString()
            });
        }
        Print(filled.ToString());
    }

    private void PrintFilledText(string name) => PrintFilled(text[name]);

    private void PrintShopText(string name) => PrintShopText(rules.FilePlace(name));

    /// <summary>A text of the shops' file by its place (routine a40a).</summary>
    private void PrintShopText(int offset)
    {
        var file = files.Read(ShopTexts).AsSpan(offset);
        var end = file.IndexOf((byte)0);
        PrintFilled(System.Text.Encoding.Latin1.GetString(end < 0 ? file : file[..end]));
    }

    /// <summary>
    /// The price for a member (from routine a54a and others): one hundredth less than twice the base for each third of a point of
    /// intelligence.
    /// </summary>
    private short PriceFor(int member, int basePrice) =>
        (short)(basePrice + (int)((uint)((100 - State.Character(member).Intelligence * 3) * basePrice) / 100));

    /// <summary>Where the Shadowlord of falsehood is, shops take up to 64 gold too much (routine a42a).</summary>
    private void Overcharge()
    {
        if (State.ShadowlordHere == 0)
            State.Gold = Ultima5State.Less(State.Gold, Random.Next(64, 1));
    }

    private void Pay()
    {
        State.Gold -= price;
        Overcharge();
    }

    /// <summary>One of four texts for a kind of shop.</summary>
    private int ShopText(Func<int, int> texts) => texts(shopKind * 4 + Random.Next(3));
    private string OneOfFour(string list) => text[list, Random.Next(3)];

    /// <summary>The keeper's greeting, and room for the answer (routine a446).</summary>
    private void GreetCustomer()
    {
        const int narrow = 12;
        Put(Quote);
        PrintShopText(ShopText(rules.ShopGreeting));
        if (Current.Column >= narrow)
            PrintText("shop-colon");
        else if (Current.Column != 0)
            Put((byte)' ');
        else
            PrintText("shop-line-colon");
    }

    /// <summary>The keeper's last words (routine a492).</summary>
    private void PartFromCustomer(int result)
    {
        if (result is not (NothingBought or Bought))
            return;
        PrintText(result == Bought ? "shop-thanks" : "shop-leaves");
        PrintShopText(ShopText(result == Bought ? rules.ShopThanks : rules.ShopFarewell));
        if (Current.Column != 0)
            Put(NewLine);
        PrintFilledText("shop-says");
    }

    /// <summary>Waits for Y or N and prints a text for it. Where a space may be given, it is no.</summary>
    private async Task<bool> AskYesNo(string yes, string? no, bool allowsSpace = false)
    {
        while (true)
            switch (await ReadCommandKey(Ultima5Input.YesNo, allowsSpace ? "YN " : "YN"))
            {
                case 'Y':
                    PrintText(yes);
                    return true;
                case 'N':
                case ' ' when allowsSpace:
                    if (no is not null)
                        PrintText(no);
                    return false;
            }
    }

    private Task<bool> WantsToTrade(string yes, string no) => AskYesNo(yes, no, allowsSpace: true);

    /// <summary>The guild (routine a732) sells keys, gems and torches.</summary>
    private async Task VisitGuild(int member)
    {
        GreetCustomer();
        PartFromCustomer(await WantsToTrade("guild-sells", "guild-no") ? await SellTools(member) : NothingBought);
    }

    /// <summary>The guild's list (routine a686).</summary>
    private async Task<int> SellTools(int member)
    {
        var result = NothingBought;
        while (true)
        {
            PrintText("guild-keys");
            PrintText("guild-gems");
            PrintText("guild-torches");
            PrintText("guild-choose");
            int key;
            do
                key = await ReadCommandKey(Ultima5Input.Choice, "ABCD" + EscapeKey);
            while (key is not (' ' or Ultima5Keys.Escape or >= 'A' and <= 'D'));
            if (key is ' ' or Ultima5Keys.Escape)
                return result;
            if (key == 'D')
            {
                PrintShopText("guild-lore");
                continue;
            }
            Put((byte)(key | 0x20));
            result = await SellTool(result, key - 'A', member);
            if (result == Angry)
                return result;
        }
    }

    private async Task<int> SellTool(int result, int tool, int member)
    {
        price = PriceFor(member, rules.GuildPrice(shopNumber, tool));
        PrintText("guild-offer");
        PrintShopText(rules.GuildText(tool));
        PrintText("guild-interested");
        if (!await AskYesNo("guild-yes", "guild-refused"))
            return result;
        if (State.Gold < price)
        {
            PrintShopText("guild-poor");
            return Angry;
        }
        Pay();
        ShowParty();
        // Three keys, four gems or five torches.
        Raise(ref State.Tools(tool), 3 + tool, Ultima5State.MostOfAThing);
        PrintFilledText("guild-sold");
        PrintText(State.Character(member).Sex == FemaleSign ? "guild-lady" : "guild-lord");
        PrintText("guild-end");
        return Bought;
    }

    /// <summary>The herbalist (routine a9ee) sells reagents.</summary>
    private async Task VisitHerbalist(int member)
    {
        GreetCustomer();
        PartFromCustomer(await WantsToTrade("herbs-sells", "herbs-no") ? await SellHerbs(member) : NothingBought);
    }

    /// <summary>The herbalist's list (routine a8f6): only what this one has, by letters.</summary>
    private async Task<int> SellHerbs(int member)
    {
        const int notSold = -2;
        var result = NothingBought;
        while (true)
        {
            var letter = 'A';
            for (var herb = 0; herb < Ultima5State.ReagentKinds; herb++)
            {
                if (rules.ReagentPrice(shopNumber, herb) == 0)
                    continue;
                Put((byte)letter++);
                PrintText("herbs-dots");
                Print(text["reagent-name", herb]);
                Put(NewLine);
            }
            PrintText("herbs-choose");
            var answer = notSold;
            while (answer == notSold)
            {
                var key = await ReadCommandKey(Ultima5Input.Choice, "ABCDE"[..Math.Min(letter - 'A', 5)] + EscapeKey);
                if (key is Ultima5Keys.Escape or Ultima5Keys.Enter or ' ')
                    return result;
                if (key is >= 'A' and <= 'E')
                    answer = await SellHerb(result, key - 'A', member);
            }
            result = answer;
            if (result == Angry)
                return result;
        }

        async Task<int> SellHerb(int before, int place, int customer)
        {
            const int wide = 12;
            var herb = 0;
            for (; herb < Ultima5State.ReagentKinds; herb++)
                if (rules.ReagentPrice(shopNumber, herb) != 0 && place-- == 0)
                    break;
            if (herb == Ultima5State.ReagentKinds)
                return notSold;
            if (State.Reagents(herb) == Ultima5State.MostOfAThing)
            {
                PrintText("herbs-full");
                await ReadCommandKey(Ultima5Input.AnyKey);
                return before;
            }
            price = PriceFor(customer, rules.ReagentPrice(shopNumber, herb));
            shopAmount = rules.ReagentAmount(shopNumber, herb);
            PrintText("herbs-offer");
            PrintShopText(rules.ReagentText(herb));
            PrintText("herbs-need");
            if (Current.Column > wide)
                PrintText("herbs-colon");
            if (!await AskYesNo("herbs-yes", "herbs-refused"))
                return before;
            if (State.Gold < price)
            {
                PrintShopText("herbs-poor");
                return Angry;
            }
            Pay();
            ShowParty();
            Raise(ref State.Reagents(herb), shopAmount, Ultima5State.MostOfAThing);
            PrintFilledText("herbs-thanks");
            PrintText("herbs-more");
            return Bought;
        }
    }

    /// <summary>The stables (routine aa4e). They are closed if there is no room for a horse beside the party.</summary>
    private async Task VisitStables(int member)
    {
        const byte grass = 5, floor = 0x44, cannonFloor = 0x45, horse = 0x10;
        const int places = 4;
        var index = 0;
        while (index < Ultima5Object.Count && State.Object(index).Tile != 0)
            index++;
        int x = 0, y = 0, place = 0;
        for (; place < places; place++)
        {
            (x, y) = (State.X + rules.HorseX(place), State.Y + rules.HorseY(place));
            var tile = State.Cell(y, x);
            if (FindObject(x, y, State.Floor) == 0 && tile is floor or cannonFloor or grass)
                break;
        }
        if (place == places || index == Ultima5Object.Count)
        {
            PrintText("horse-closed");
            return;
        }
        price = PriceFor(member, rules.HorsePrice(shopNumber));
        GreetCustomer();
        var result = NothingBought;
        if (await WantsToTrade("horse-yes", "horse-no"))
        {
            PrintShopText("horse-offer");
            PrintText("horse-deal");
            if (await AskYesNo("horse-buys", "horse-refused"))
            {
                if (State.Gold < price)
                {
                    PrintText("horse-poor");
                    PrintFilledText("horse-poor-end");
                    result = Angry;
                }
                else
                {
                    Pay();
                    SetObject(index, horse, horse, (byte)x, (byte)y, State.Floor, 0);
                    (State.Object(index).Animation, State.Object(index).Extra) = (0, 0);
                    Redraw();
                    ShowParty();
                    result = Bought;
                }
            }
        }
        PartFromCustomer(result);
    }

    // Two towns where healing costs nothing, or up to 100 gold for whoever has not got it.
    private const byte FreeHealing = 5, KindHealing = 7;

    /// <summary>The healer (routine b788).</summary>
    private async Task VisitHealer(int member)
    {
        GreetCustomer();
        while (await AskYesNo("healer-yes", "healer-no"))
        {
            PrintText("healer-powers");
            PrintFilledText("healer-asks");
            int key;
            do
                key = await ReadCommandKey(Ultima5Input.Choice, "CHR ");
            while (key is not ('C' or 'H' or 'R' or ' ' or Ultima5Keys.Enter));
            switch (key)
            {
                case 'C':
                    await Cure();
                    break;
                case 'H':
                    await Heal();
                    break;
                case 'R':
                    await Resurrect();
                    break;
                default:
                    PrintText("healer-nothing");
                    PartFromCustomer(Bought);
                    return;
            }
            ShowParty();
            PrintText("healer-other");
            PrintText("healer-other-end");
        }
        PartFromCustomer(Bought);
    }

    /// <summary>Who needs the healer (routine b60c).</summary>
    private async Task<int> ChoosePatient()
    {
        if (State.PartyCount == 1)
            return 0;
        PrintText("healer-who");
        var patient = await ChooseMember();
        if (patient == NoMember)
            PrintText("healer-nobody");
        return patient;
    }

    /// <summary>Whether the party does not pay the healer's price (routine b6fa).</summary>
    private async Task<bool> RefusesHealer()
    {
        const int small = 100;
        PrintFilledText("healer-price");
        if (!await AskYesNo("healer-pays", "healer-refuses"))
            return true;
        if (State.Gold >= price)
        {
            Pay();
            return false;
        }
        if (price <= small && State.Location == KindHealing)
            return false;
        PrintShopText("healer-poor");
        return true;
    }

    private async Task Cure()
    {
        PrintText("healer-curing");
        var patient = await ChoosePatient();
        if (patient == NoMember)
            return;
        if (State.Character(patient).Status != Ultima5Character.Poisoned)
        {
            PrintFilledText("healer-no-need");
            return;
        }
        PrintText("healer-cure-line");
        if (State.Location == FreeHealing)
            PrintText("healer-cure-free");
        else
        {
            PrintText("healer-cure");
            price = rules.CurePrice(shopNumber);
            if (await RefusesHealer())
                return;
        }
        ShineHealing();
        State.Character(patient).Status = Ultima5Character.Good;
    }

    private async Task Heal()
    {
        PrintText("healer-healing");
        var patient = await ChoosePatient();
        if (patient == NoMember)
            return;
        var character = State.Character(patient);
        if (character.Status == Ultima5Character.Dead || character.HitPoints == character.MaximumHitPoints)
        {
            PrintFilledText("healer-no-need");
            return;
        }
        PrintText("healer-heal-line");
        if (State.Location == FreeHealing)
            PrintText("healer-heal-free");
        else
        {
            PrintText("healer-heal");
            price = rules.HealPrice(shopNumber);
            if (await RefusesHealer())
                return;
        }
        ShineHealing();
        character.HitPoints = character.MaximumHitPoints;
    }

    private async Task Resurrect()
    {
        PrintText("healer-resurrect");
        var patient = await ChoosePatient();
        if (patient == NoMember)
            return;
        var character = State.Character(patient);
        if (character.Status != Ultima5Character.Dead)
        {
            PrintFilledText("healer-no-need");
            return;
        }
        PrintText("healer-raise-line");
        PrintText("healer-raise");
        PrintText("healer-raise-end");
        price = rules.RaisePrice(shopNumber);
        if (await RefusesHealer())
            return;
        ShineHealing();
        Revive(Reviver.Other, patient);
        character.HitPoints = character.MaximumHitPoints;
        ShowParty();
    }

    /// <summary>The view turns over with rising and falling sounds (routine b640).</summary>
    private void ShineHealing()
    {
        SetColour(Red);
        TurnView();
        Sweep(1, 5000, 0x57E4, 1, 0x100E);
        Sweep(-1, 0x6B6C, 0x57E4, 1, 0x100E);
        SetColour(White);
        TurnView();
        Sweep(1, 1, 40000, 1, 0x11B2);
        Sweep(-1, 40000, 40000, 1, 0x11B2);
        TurnView();
        Sweep(2, 1, 18000, 1, 0x8FC);
        Sweep(-2, 36000, 18000, 1, 0x8FC);

        void TurnView() => TurnOver(ViewLeft, ViewTop, ViewRight, ViewBottom);
    }
}
