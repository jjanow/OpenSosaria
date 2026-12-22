namespace OpenSosaria.Core;

/// <summary>Hand Equipment, Ready, Wear and Ztats. See docs/re/ultima3/commands.md.</summary>
public sealed partial class Ultima3Session
{
    // How the choices grow: all of them once the exotic kind is owned, and most of them once Dawn's list was read.
    private const int ExoticWeapon = 15, BestWeapon = 14, CommonWeapon = 7, ExoticArmour = 7, BestArmour = 6, CommonArmour = 4;
    private const int WeaponNames = 65, ArmourNames = 81;
    private const byte Full = 0x99;

    /// <summary>The choices from Hand or Skin (letter A) to the last kind the party has heard of.</summary>
    private Option[] WeaponOptions() => ItemOptions(WeaponNames, 0,
        Party.ExoticWeaponFound ? ExoticWeapon : Party.DawnWeaponsSeen ? BestWeapon : CommonWeapon);

    private Option[] ArmourOptions() => ItemOptions(ArmourNames, 0,
        Party.ExoticArmourFound ? ExoticArmour : Party.DawnArmourSeen ? BestArmour : CommonArmour);

    private Option[] ItemOptions(int names, int first, int last) => WithQuit([.. Enumerable.Range(first, last - first + 1)
        .Select(kind => new Option((char)('A' + kind), ItemName(names + kind)))]);

    private async Task HandCommand()
    {
        Print(text["command-hand"]);
        if (await ReadMember() is not { } giver)
            return;
        Print(text["to-player"]);
        if (await ReadMember() is not { } taker)
            return;
        if (ReferenceEquals(giver, taker))
        {
            Refuse("what", Refused);
            return;
        }
        Print(text["hand-what"]);
        switch (await ReadChoice(WithQuit(new('F', text["choice-hand-food"]), new('G', text["choice-hand-gold"]),
            new('E', text["choice-hand-equipment"]), new('W', text["choice-hand-weapons"]), new('A', text["choice-hand-armour"]))))
        {
            case 'F':
                await HandSum(() => (giver.Food, taker.Food), (left, given) => (giver.Food, taker.Food) = (left, given));
                break;
            case 'G':
                await HandSum(() => (giver.Gold, taker.Gold), (left, given) => (giver.Gold, taker.Gold) = (left, given));
                break;
            case 'E':
                await HandTools(giver, taker);
                break;
            case 'W':
                await HandItems(giver, taker, Ultima3Character.WeaponsOffset, WeaponOptions());
                break;
            case 'A':
                await HandItems(giver, taker, Ultima3Character.ArmourOffset, ArmourOptions());
                break;
            default:
                EndHanding();
                break;
        }
    }

    private async Task HandSum(Func<(ushort Giver, ushort Taker)> read, Action<ushort, ushort> write)
    {
        Print(text["hand-how-much"]);
        var amount = await ReadSum();
        var (giver, taker) = read();
        if (!Transfer(amount, ref giver, ref taker))
            return;
        write(giver, taker);
        Print(text["hand-done"]);
        EndHanding();
    }

    private async Task HandTools(Ultima3Character giver, Ultima3Character taker)
    {
        Print(text["hand-equipment"]);
        int offset;
        switch (await ReadChoice(WithQuit(new('G', text["choice-give-gems"]), new('K', text["choice-give-keys"]),
            new('P', text["choice-give-powder"]), new('T', text["choice-give-torch"]))))
        {
            case 'G': offset = Ultima3Character.GemsOffset; break;
            case 'K': offset = Ultima3Character.KeysOffset; break;
            case 'P': offset = Ultima3Character.PowdersOffset; break;
            case 'T': offset = Ultima3Character.TorchesOffset; break;
            default: EndHanding(); return;
        }
        Print(text["hand-how-much"]);
        await HandCounted(giver, taker, offset, null);
    }

    private async Task HandItems(Ultima3Character giver, Ultima3Character taker, int offset, Option[] options)
    {
        Write("\n");
        var letter = await ReadChoice(options);
        if (letter == 'A')
            Refuse("what", Refused);
        else if (IsQuit(letter))
            EndHanding();
        else
        {
            Print(text["hand-how-many"]);
            await HandCounted(giver, taker, offset, letter - 'A');
        }
    }

    /// <summary>Hands over a one-byte count, of tools at the offset or of an item kind counted from it.</summary>
    private async Task HandCounted(Ultima3Character giver, Ultima3Character taker, int offset, int? kind)
    {
        var amount = await ReadCount();
        if (amount is null)
        {
            Sound(Refused);
            EndHanding();
            return;
        }
        if (kind is { } item)
        {
            if (amount == 0)
            {
                EndHanding();
                return;
            }
            // None of a kind in use can be given away, spare or not.
            if (giver.Record[offset] == item)
            {
                Sound(Refused);
                Print(text["hand-in-use"]);
                EndHanding();
                return;
            }
            offset += item;
        }
        ushort left = giver.Record[offset], given = taker.Record[offset];
        if (!Transfer(amount.Value, ref left, ref given))
            return;
        if (given > byte.MaxValue)
        {
            RefuseRoom();
            return;
        }
        giver.Record[offset] = (byte)left;
        taker.Record[offset] = (byte)given;
        Print(text["hand-done"]);
        EndHanding();
    }

    /// <summary>Moves a packed decimal amount, or says why it cannot be done.</summary>
    private bool Transfer(ushort amount, ref ushort from, ref ushort to)
    {
        if (amount > from)
        {
            Print(text["hand-not-enough"]);
            Sound(Refused);
            EndHanding();
            return false;
        }
        var sum = Ultima3Bcd.Add(to, amount, out var tooMuch);
        if (tooMuch)
        {
            RefuseRoom();
            return false;
        }
        (from, to) = (Ultima3Bcd.Subtract(from, amount, out _), sum);
        return true;
    }

    private void RefuseRoom()
    {
        Write("\n");
        Print(text["no-more-room"]);
        Sound(Refused);
        ReportStatus();
    }

    private void EndHanding()
    {
        Write("\n");
        ReportStatus();
    }

    private async Task ReadyCommand()
    {
        Print(text["command-ready"]);
        if (await ReadMember() is not { } member)
            return;
        if (member.IsActive)
            await ReadyWeapon(member);
        else
            Refuse("incapacitated", Unable);
    }

    private async Task WearCommand()
    {
        Print(text["command-wear"]);
        if (await ReadMember() is not { } member)
            return;
        if (member.IsActive)
            await WearArmour(member);
        else
            Refuse("incapacitated", Unable);
    }

    /// <summary>Ready without its turn; combat uses it too.</summary>
    private Task ReadyWeapon(Ultima3Character member) => PutInUse(member, "ready-weapon", Ultima3Character.WeaponsOffset,
        rules.WeaponLimit(member.Profession), 'A' + ExoticWeapon, WeaponOptions());

    private Task WearArmour(Ultima3Character member) => PutInUse(member, "wear-armour", Ultima3Character.ArmourOffset,
        rules.ArmourLimit(member.Profession), 'A' + ExoticArmour, ArmourOptions());

    /// <summary>Everyone may use the exotic kind; otherwise the letter must come before the profession's limit.</summary>
    private async Task PutInUse(Ultima3Character member, string heading, int offset, byte limit, int exotic, Option[] options)
    {
        Print(text[heading]);
        var letter = await ReadChoice(options);
        if (IsQuit(letter))
        {
            Write("\n");
            return;
        }
        if (letter != exotic && letter >= limit)
        {
            Print(text["not-allowed"]);
            Sound(Unable);
            return;
        }
        var kind = letter - 'A';
        if (kind != 0 && member.Record[offset + kind] == 0)
        {
            Write("\n");
            Print(text["none-owned"]);
            Sound(Unable);
            return;
        }
        Print(text["readied"]);
        member.Record[offset] = (byte)kind;
    }

    private async Task StatsCommand()
    {
        Print(text["command-stats"]);
        if (await ReadPlayer() is > 0 and var player)
            await ShowStats(player - 1);
    }

    /// <summary>Lists a character a line at a time, or shows the page about them. Escape ends the list.</summary>
    private async Task ShowStats(int index)
    {
        var member = Party.Members[index];
        Report(new Ultima3MarkMemberEvent(index));
        if (ShowsCharacterPages)
        {
            Report(new Ultima3CharacterPageEvent(new(member.Record)));
            await ReadKey(Ultima3Wait.AnyKey);
            Report(new Ultima3CharacterPageEvent(null));
        }
        else
            await ListStats(member);
        Report(new Ultima3MarkMemberEvent(index));
    }

    private async Task ListStats(Ultima3Character member)
    {
        Print(member.Name);
        Print(text["stats-strength"]);
        Write(Digits(member.Strength));
        Print(text["stats-dexterity"]);
        Write(Digits(member.Dexterity));
        Print(text["stats-intelligence"]);
        Write(Digits(member.Intelligence));
        Print(text["stats-wisdom"]);
        Write(Digits(member.Wisdom));
        var lines = new List<(string Label, string Digits)>
        {
            (text["stats-hit-points"], Digits(member.HitPoints)),
            (text["stats-maximum"], Digits(member.MaximumHitPoints)),
            (text["stats-gold"], Digits(member.Gold)),
            (text["stats-experience"], Digits(member.Experience)),
            (text["stats-gems"], Digits(member.Gems)),
            (text["stats-keys"], Digits(member.Keys)),
            (text["stats-powders"], Digits(member.Powders)),
            (text["stats-torches"], Digits(member.Torches))
        };
        const int marksAndCards = 8;
        for (var i = 0; i < marksAndCards; i++)
            if ((member.MarksAndCards & KingsMark >> i) != 0)
                lines.Add((text[$"stats-mark-{i}"], ""));
        lines.Add((text["stats-weapon"] + ItemName(WeaponNames + member.Weapons[0]), ""));
        lines.Add((text["stats-armour"] + ItemName(ArmourNames + member.Armour[0]), ""));
        foreach (var (label, digits) in lines)
        {
            Print(label);
            Write(digits);
            if (!await ReadMore())
                return;
        }
        Print(text["stats-weapons"]);
        if (!await ListItems(member, Ultima3Character.WeaponsOffset, ExoticWeapon, WeaponNames))
            return;
        Print(text["stats-hands"]);
        if (!await ListItems(member, Ultima3Character.ArmourOffset, ExoticArmour, ArmourNames))
            return;
        Print(text["stats-skin"]);
    }

    private async Task<bool> ListItems(Ultima3Character member, int offset, int last, int names)
    {
        for (var kind = last; kind > 0; kind--)
        {
            var count = member.Record[offset + kind];
            if (count == 0)
                continue;
            Write("\n");
            Write($"{Digits(count)}-");
            Print(ItemName(names + kind));
            Write($"-({(char)('A' + kind)})");
            if (!await ReadMore())
                return false;
        }
        return true;
    }
}
