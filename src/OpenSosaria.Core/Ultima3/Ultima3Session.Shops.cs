namespace OpenSosaria.Core;

/// <summary>Transact: townspeople, Lord British and the shops. See docs/re/ultima3/towns-and-shops.md.</summary>
public sealed partial class Ultima3Session
{
    private const byte Shopkeeper = 0x40;
    /// <summary>Dawn's column, by which its two shops are known.</summary>
    private bool InDawn => Party.SosariaX == DawnX;

    private async Task TransactCommand()
    {
        const byte modeBits = 0xC0, speechBits = 0x3F, shopRows = 7;
        Print(text["command-transact"]);
        if (await ReadMember() is not { } member)
            return;
        if (!member.IsActive)
        {
            Refuse("incapacitated", Unable);
            return;
        }
        Print(text["transact-direction"]);
        var (directionX, directionY) = await ReadDirection();
        if ((directionX, directionY) == (0, 0))
            return;
        var (x, y) = (Stride(X, directionX), Stride(Y, directionY));
        var slot = map.FindCreature(x, y);
        if (slot >= 0)
        {
            var flags = map.CreatureFlags[slot];
            if (map.CreatureTiles[slot] == LordBritish)
                MeetLordBritish(member);
            else if (flags == modeBits)
                Print(text["hostile-answer"]);
            else
                Print((flags & speechBits) == 0 ? text["good-day"] : map.Speech(flags & speechBits));
            return;
        }
        var behind = Ultima3Map.CellBeyondEdge((byte)(x + directionX), (byte)(y + directionY));
        if (!IsCounter(map[x, y]) || behind < 0 || map.Raw[behind] != Shopkeeper)
        {
            Refuse("not-here", Unable);
            return;
        }
        var index = IndexOf(member);
        Report(new Ultima3MarkMemberEvent(index));
        ReportOccasion(Ultima3Occasion.ShopEntered);
        // The stable is the one shop with its counter to the west. The rest go by the row.
        await ((directionX < 0 ? shopRows : Y & shopRows) switch
        {
            0 => VisitTavern(member),
            1 => VisitGrocer(member),
            2 => VisitHealer(member),
            3 => VisitWeaponShop(member),
            4 => VisitArmourShop(member),
            5 => VisitGuild(member),
            6 => VisitOracle(member),
            _ => VisitStable(member)
        });
        ReportOccasion(Ultima3Occasion.ShopLeft);
        Report(new Ultima3MarkMemberEvent(index));
    }

    /// <summary>Raises the maximum by a hundred while its hundreds do not pass the hundreds of experience.</summary>
    private void MeetLordBritish(Ultima3Character member)
    {
        const byte highest = 0x25, freeUntil = 0x05, pitch = 0x80, length = 0x40;
        ReportOccasion(Ultima3Occasion.AudienceBegun);
        Print(text["lord-welcome"]);
        var hundreds = (byte)(member.MaximumHitPoints >> 8);
        if (hundreds > member.Experience >> 8)
            Print(text["lord-experience"]);
        else if (hundreds >= highest)
            Print(text["lord-no-more"]);
        else if (hundreds >= freeUntil && (member.MarksAndCards & KingsMark) == 0)
            Print(text["lord-seek-mark"]);
        else
        {
            member.MaximumHitPoints = (ushort)(Ultima3Bcd.Increment(hundreds) << 8 | member.MaximumHitPoints & 0xFF);
            Print(text["lord-greater"]);
            Report(new Ultima3InvertViewEvent());
            Sound(Transition, Tone(pitch, length), Ultima3Occasion.Raised);
            Report(new Ultima3InvertViewEvent());
        }
    }

    /// <summary>Takes a packed decimal price. False, and nothing taken, when it is more than the gold.</summary>
    private static bool Pay(Ultima3Character member, ushort price)
    {
        if (member.Gold < price)
            return false;
        member.Gold = Ultima3Bcd.Subtract(member.Gold, price, out _);
        return true;
    }

    /// <summary>The tens of what is paid choose the rumour. All of the purse cannot be paid, only less.</summary>
    private async Task VisitTavern(Ultima3Character member)
    {
        const byte price = 7;
        Print(text["tavern-welcome"]);
        while (true)
        {
            Print(text["tavern-drink"]);
            var paid = await ReadCount();
            Write("\n");
            if (paid is not { } sum)
            {
                Print(text["what"]);
                Sound(Refused);
                return;
            }
            if (sum < price)
            {
                Print(text["tavern-leave"]);
                Sound(Unable);
                return;
            }
            if (sum >= member.Gold)
            {
                Print(text["cannot-pay"]);
                Sound(Refused);
                return;
            }
            Write("\n");
            Pay(member, sum);
            Print(text[$"tavern-hint-{sum >> 4}"]);
            Print(text["tavern-another"]);
            var again = await ReadYesNo();
            Write("\n");
            if (again)
                continue;
            Print(text["tavern-pleasure"]);
            return;
        }
    }

    private async Task VisitGrocer(Ultima3Character member)
    {
        Print(text["grocer-welcome"]);
        var rations = await ReadSum();
        if (rations > member.Gold)
        {
            Print(text["cannot-pay"]);
            Sound(Unable);
            return;
        }
        if (rations != 0)
        {
            var food = Ultima3Bcd.Add(member.Food, rations, out var tooMuch);
            if (tooMuch)
            {
                Print(text["grocer-too-much"]);
                Sound(Unable);
                return;
            }
            member.Food = food;
            Pay(member, rations);
            ReportStatus();
        }
        Print(text["grocer-thanks"]);
    }

    private async Task VisitHealer(Ultima3Character member)
    {
        Print(text["healer-welcome"]);
        var quit = text["choice-healer-quit"];
        var treated = await ReadChoice(new('1', text["choice-healer-1"]), new('2', text["choice-healer-2"]),
            new('3', text["choice-healer-3"]), new('4', text["choice-healer-4"]), new('Q', quit), new((char)27, quit)) switch
        {
            '1' => await Heal(member, 0x0100, "healer-cure-price", "healer-cure-whom", Cure),
            '2' => await Heal(member, 0x0200, "healer-heal-price", "healer-heal-whom", RestoreHitPoints),
            '3' => await Heal(member, 0x0500, "healer-resurrect-price", "healer-resurrect-whom", Resurrect),
            '4' => await Heal(member, 0x0900, "healer-recall-price", "healer-recall-whom", Recall),
            _ => true
        };
        if (!treated)
            return;
        Print(text["healer-farewell"]);
        ReportStatus();
    }

    /// <summary>The price is taken only when the treatment works.</summary>
    private async Task<bool> Heal(Ultima3Character payer, ushort price, string offer, string question,
        Func<Ultima3Character, string?> treat)
    {
        Print(text[offer]);
        if (!await ReadYesNo())
        {
            Print(text["healer-no-offering"]);
            return false;
        }
        if (payer.Gold < price)
        {
            Print(text["healer-no-gold"]);
            Sound(Unable);
            return false;
        }
        Print(text[question]);
        if (await ReadMember() is not { } patient)
            return false;
        if (treat(patient) is { } failure)
        {
            Print(text[failure]);
            Sound(Unable);
            return false;
        }
        Pay(payer, price);
        return true;
    }

    private void ShowTreatment(Ultima3Character patient)
    {
        const byte pitch = 0xC0, length = 0x80;
        var index = IndexOf(patient);
        Report(new Ultima3InvertViewEvent());
        Report(new Ultima3FlashMemberEvent(index));
        Sound(Transition, Tone(pitch, length), Ultima3Occasion.Treated);
        Report(new Ultima3FlashMemberEvent(index));
        Report(new Ultima3InvertViewEvent());
    }

    private string? Cure(Ultima3Character patient)
    {
        if (patient.Status == Ultima3Character.Good)
            return "healer-not-injured";
        ShowTreatment(patient);
        if (patient.Status != Ultima3Character.Poisoned)
            return "healer-failed";
        patient.Status = Ultima3Character.Good;
        return null;
    }

    private string? RestoreHitPoints(Ultima3Character patient)
    {
        if (patient.MaximumHitPoints < patient.HitPoints)
            return "healer-not-injured";
        patient.HitPoints = patient.MaximumHitPoints;
        ShowTreatment(patient);
        return null;
    }

    private string? Resurrect(Ultima3Character patient)
    {
        switch (patient.Status)
        {
            case Ultima3Character.Good: return "healer-not-injured";
            case Ultima3Character.Poisoned: return "healer-not-dead";
        }
        ShowTreatment(patient);
        if (patient.Status != Ultima3Character.Dead)
            return "healer-failed";
        patient.Status = Ultima3Character.Good;
        return null;
    }

    private string? Recall(Ultima3Character patient)
    {
        if (patient.Status == Ultima3Character.Good)
            return "healer-not-injured";
        if (patient.Status != Ultima3Character.Ashes)
            return "healer-not-ashes";
        patient.Status = Ultima3Character.Good;
        ShowTreatment(patient);
        return null;
    }

    private async Task VisitWeaponShop(Ultima3Character member)
    {
        Print(text["weapons-welcome"]);
        if (await ReadYesNo())
            await ListWeapons();
        await TradeItems(member, Ultima3Character.WeaponsOffset, rules.WeaponPrice, WeaponNames,
            () => InDawn && Party.DawnWeaponsSeen ? BestWeapon : CommonWeapon);
    }

    private async Task VisitArmourShop(Ultima3Character member)
    {
        Print(text["armour-welcome"]);
        if (await ReadYesNo())
            await ListArmour();
        await TradeItems(member, Ultima3Character.ArmourOffset, rules.ArmourPrice, ArmourNames,
            () => InDawn && Party.DawnArmourSeen ? BestArmour : CommonArmour);
    }

    /// <summary>In Dawn, reading on past the common weapons makes the better ones known for good.</summary>
    private async Task ListWeapons()
    {
        Print(text["weapons-list"]);
        if (!await ReadMore())
            return;
        Print(text["weapons-list-two-handed"]);
        if (!InDawn)
            return;
        Party.DawnWeaponsSeen = true;
        Print(text["weapons-list-dawn"]);
        if (await ReadMore())
            Print(text["weapons-list-dawn-last"]);
    }

    private async Task ListArmour()
    {
        Print(text["armour-list"]);
        if (!await ReadMore())
            return;
        if (InDawn)
        {
            Party.DawnArmourSeen = true;
            Print(text["armour-list-dawn"]);
        }
        Write("\n");
    }

    /// <summary>Buys, or sells at the same price, until the customer quits or a trade fails.</summary>
    private async Task TradeItems(Ultima3Character member, int offset, Func<int, ushort> price, int names, Func<int> best)
    {
        Print(text["shop-buy-or-sell"]);
        var trade = await ReadChoice(WithQuit(new('B', text["choice-buy"]), new('S', text["choice-sell"])));
        Write("\n");
        if (IsQuit(trade))
            return;
        var buying = trade == 'B';
        while (true)
        {
            Print(text[buying ? "shop-interest" : "shop-for-sale"]);
            var letter = await ReadChoice(ItemOptions(names, 1, best()));
            if (IsQuit(letter))
            {
                Write("\n");
                return;
            }
            var kind = letter - 'A';
            if ((buying ? Buy(kind) : Sell(kind)) is { } failure)
            {
                Print(text[failure]);
                Sound(Refused, occasion: Ultima3Occasion.TradeRefused);
                return;
            }
            Print(text[buying ? "shop-bought" : "shop-sold"]);
        }

        string? Buy(int kind)
        {
            ref var owned = ref member.Record[offset + kind];
            if (owned == Full)
                return "shop-no-room";
            if (!Pay(member, price(kind)))
                return "shop-no-gold";
            owned = Ultima3Bcd.Increment(owned);
            return null;
        }

        string? Sell(int kind)
        {
            ref var owned = ref member.Record[offset + kind];
            if (owned == 0)
                return "shop-not-owned";
            var gold = Ultima3Bcd.Add(member.Gold, price(kind), out var tooMuch);
            if (tooMuch)
                return "shop-too-much-gold";
            member.Gold = gold;
            var borrow = false;
            owned = Ultima3Bcd.Subtract(owned, 1, ref borrow);
            // Any sale leaves the seller with bare hands or skin.
            member.Record[offset] = 0;
            return null;
        }
    }

    private async Task VisitGuild(Ultima3Character member)
    {
        while (true)
        {
            Print(text["guild-welcome"]);
            var (offset, price) = await ReadChoice(WithQuit(new('G', text["choice-guild-gems"]), new('K', text["choice-guild-keys"]),
                new('P', text["choice-guild-powders"]), new('T', text["choice-guild-torches"]))) switch
            {
                'G' => (Ultima3Character.GemsOffset, 75),
                'K' => (Ultima3Character.KeysOffset, 50),
                'P' => (Ultima3Character.PowdersOffset, 90),
                'T' => (Ultima3Character.TorchesOffset, 6),
                _ => (0, 0)
            };
            if (offset == 0)
                break;
            Print(text["guild-how-many"]);
            if (await ReadCount() is not { } count)
            {
                Write("\n");
                Sound(Unable);
                return;
            }
            var carry = false;
            var owned = Ultima3Bcd.Add(member.Record[offset], count, ref carry);
            if (carry)
            {
                Print(text["grocer-too-much"]);
                Sound(Unable);
                return;
            }
            if (!Pay(member, Ultima3Bcd.ToWord(Ultima3Bcd.ToInt(count) * price)))
            {
                Print(text["guild-no-funds"]);
                Write("\n");
                Sound(Unable);
                return;
            }
            member.Record[offset] = owned;
            Print(text["guild-anything-else"]);
            if (!await ReadYesNo())
                break;
        }
        Print(text["guild-thanks"]);
    }

    /// <summary>
    /// Each hundred up to 900 has its verse. From 1000 the original takes its pointer from the text behind the
    /// table and prints whatever lies there; here the gold is taken and nothing is said.
    /// </summary>
    private async Task VisitOracle(Ultima3Character member)
    {
        const int verses = 10;
        Print(text["oracle-welcome"]);
        while (true)
        {
            Print(text["oracle-offering"]);
            if (await ReadCount() is not { } hundreds)
            {
                Write("\n");
                Print(text["what"]);
                Sound(Refused);
                return;
            }
            Write("\n");
            Write("\n");
            if (!Pay(member, (ushort)(hundreds << 8)))
            {
                Print(text["cannot-pay"]);
                Sound(Refused, occasion: Ultima3Occasion.OfferRefused);
                return;
            }
            if (hundreds < verses)
                Print(text[$"oracle-verse-{hundreds}"]);
            Print(text["oracle-more"]);
            var more = await ReadYesNo();
            Write("\n");
            if (!more)
                break;
        }
        Write("\n");
        Print(text["oracle-farewell"]);
    }

    /// <summary>Two hundred gold for each character, dead or alive.</summary>
    private async Task VisitStable(Ultima3Character member)
    {
        Print(text["horses-welcome"]);
        Write(Party.Size.ToString());
        Print(text["horses-cost"]);
        var hundreds = (byte)(Party.Size << 1);
        Write(hundreds.ToString());
        Print(text["horses-price"]);
        if (!await ReadYesNo())
            Print(text["horses-declined"]);
        else if (Pay(member, (ushort)(hundreds << 8)))
        {
            Print(text["horses-sold"]);
            Party.Transport = Ultima3Transport.Horse;
        }
        else
        {
            Print(text["healer-no-gold"]);
            Sound(Unable, occasion: Ultima3Occasion.OfferRefused);
        }
    }
}
