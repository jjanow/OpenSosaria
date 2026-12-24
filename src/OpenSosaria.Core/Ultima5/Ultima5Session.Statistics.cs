namespace OpenSosaria.Core;

/// <summary>Z-stats: the pages of statistics and the lists of things (overlay ZSTATS). See docs/re/ultima5/statistics.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>The window of a page is as tall as the party's, and one of a list is a row shorter: rows 1 to 9.</summary>
    private const int PageLeft = 24, PageTop = 1, PageBottom = 9, PageRight = 38, WholeRight = 39, ListRows = 8;
    /// <summary>Characters of the runes that frame a list, and the arrows that show that there is more above and below.</summary>
    private const byte FrameTopLeft = 0x10, FrameTop = 0x11, FrameTopRight = 0x13, FrameBottomLeft = 0x14, FrameBottom = 0x15, FrameBottomRight = 0x16, FrameUpright = 0x17,
        MoreAbove = 0x18, MoreBelow = 0x19, MoreBoth = 0x12;

    private void DefinePageWindow(int right) => DefineWindow(PartyWindow, PageLeft, PageTop, right, PageBottom);

    private void ClearPage()
    {
        DefinePageWindow(PageRight);
        Put(ClearWindow);
    }

    /// <summary>Who it is about, or in a fight who is on turn (routine e1e0).</summary>
    private async Task<int> ChoosePlayer(bool allowsNobody)
    {
        var chosen = NoMember;
        if (State.Location > FirstFight && Actor(State.Acting).IsMember)
            chosen = Actor(State.Acting).Number;
        else
        {
            PrintText("stats-player");
            chosen = await ChooseMember(allowsNobody);
            if (chosen >= 0)
            {
                Print(State.Character(chosen).Name);
                if (Current.Column != 0)
                    Put((byte)'\n');
            }
        }
        if (chosen == NoMember)
            PrintText("stats-nobody");
        else if (chosen == NobodyChosen)
            Put((byte)'\n');
        return chosen;
    }

    /// <summary>The place of a letter in a list, or the list's length.</summary>
    private int IndexOf(string list, byte letter) => text[list].IndexOf((char)letter) is >= 0 and var index ? index : text[list].Length;

    /// <summary>A member's own page (routine e262).</summary>
    private void ShowAbilities(int member)
    {
        var character = State.Character(member);
        ClearLowerMark();
        ShowTitle(character.Name);
        ClearPage();
        DefinePageWindow(WholeRight);
        var profession = IndexOf("profession-letters", character.Profession);
        for (var indent = rules.ProfessionIndent(profession); indent > 0; indent--)
            Put((byte)' ');
        Put(character.Sex);
        PrintText("stats-level");
        PrintNumber(character.Level, 1);
        Put((byte)' ');
        Print(text["class", profession]);
        DefinePageWindow(PageRight);
        MoveCursor(1, 0);
        Put(CentreOn);
        Print(text["health", IndexOf("health-letters", character.Status)]);
        DefinePageWindow(WholeRight);
        MoveCursor(3, 0);
        Put(CentreOff);
        Pair("stats-strength", character.Strength, "stats-hit-points", character.HitPoints);
        Pair("stats-intelligence", character.Intelligence, "stats-maximum", character.MaximumHitPoints);
        Pair("stats-dexterity", character.Dexterity, "stats-experience", (short)character.Experience);
        PrintText("stats-magic");
        PrintNumber(character.MagicPoints, 2);

        void Pair(string name, int ability, string other, int points)
        {
            PrintText(name);
            PrintNumber(ability, 2, '0');
            PrintText(other);
            PrintNumber(points, 4);
        }
    }

    /// <summary>What a member wears (routines e488 and e458).</summary>
    private void ShowWorn(int member)
    {
        var character = State.Character(member);
        ClearLowerMark();
        ShowTitle(character.Name);
        ClearPage();
        Put(CentreOn);
        Put(Underline);
        PrintText("stats-arms");
        Put(CentreOff);
        Put(Underline);
        var isBare = true;
        foreach (var arms in character.Worn)
        {
            if (arms == Ultima5Character.Empty)
                continue;
            isBare = false;
            Put((byte)' ');
            Print(text["arms-short", arms]);
            Put((byte)'\n');
        }
        if (isBare)
        {
            MoveCursor(4, 0);
            Put(CentreOn);
            PrintText("stats-unarmed");
            Put(CentreOff);
        }
        DefinePageWindow(WholeRight);
    }

    /// <summary>Food, gold and tools (routine e57c).</summary>
    private void ShowEquipment()
    {
        ClearLowerMark();
        ShowTitle(text["stats-equipment"]);
        ClearPage();
        DefinePageWindow(WholeRight);
        Amount("stats-food", State.Food, 4);
        Amount("stats-gold", State.Gold, 4);
        Amount("stats-keys", State.Keys, 2);
        Amount("stats-gems", State.Gems, 2);
        Amount("stats-torches", State.Torches, 2);
        if (State.Grapples != 0)
            PrintText("stats-grapple");

        void Amount(string name, int amount, int width)
        {
            PrintText(name);
            PrintNumber(amount, width);
        }
    }

    /// <summary>The frame for a list of things (routine e63e).</summary>
    internal void ShowItemWindow(int height)
    {
        const int width = 13;
        DefineWindow(PartyWindow, PageLeft, PageTop, PageRight, height + 1);
        Put(ClearWindow);
        DefinePageWindow(WholeRight);
        Put(FrameTopLeft);
        Repeat(FrameTop);
        Put(FrameTopRight);
        for (var row = 1; row != height; row++)
        {
            MoveCursor(row, 0);
            Put(FrameUpright);
            MoveCursor(row, width + 1);
            Put(FrameUpright);
        }
        Put((byte)'\n');
        Put(FrameBottomLeft);
        Repeat(FrameBottom);
        Put(FrameBottomRight);

        void Repeat(byte code)
        {
            for (var i = 0; i < width; i++)
                Put(code);
        }
    }

    /// <summary>Whether a member wears a piece of arms (routine e6f8).</summary>
    private bool IsWorn(int arms, int member) => State.Character(member).Worn.Contains((byte)arms);

    /// <summary>Stands for all members where a list is asked for what one of them wears.</summary>
    internal const int AnyMember = 0xFF;

    private bool IsListed(int member, Ultima5ThingList list, int thing) => State.Counts(list)[thing] != 0 || member != AnyMember && IsWorn(thing, member);

    /// <summary>The next thing of a list that the party has or a member wears, or -1 (routine e784). Begin after -1.</summary>
    internal int FindOwned(int member, Ultima5ThingList list, int after)
    {
        var length = State.Counts(list).Length;
        while (++after < length)
            if (IsListed(member, list, after))
                return after;
        return -1;
    }

    /// <summary>The one before in a list, or -1 (routine e74c).</summary>
    private int FindOwnedBefore(int member, Ultima5ThingList list, int before)
    {
        while (--before >= 0)
            if (IsListed(member, list, before))
                return before;
        return -1;
    }

    /// <summary>Counts what the list of items shows (routine eb7a). It comes before each use of that list.</summary>
    internal void CountItems()
    {
        const int potions = 8, rest = 16, stones = 21, shards = 29;
        var counts = State.ItemCounts;
        for (var i = 0; i < Ultima5State.ScrollKinds; i++)
        {
            counts[i] = State.Scrolls(i);
            counts[potions + i] = State.Potions(i);
            counts[stones + i] = StoneLocation(i) == None ? None : (byte)0;
        }
        (counts[rest], counts[rest + 1], counts[rest + 2], counts[rest + 3], counts[rest + 4]) =
            (State.Carpets, State.SkullKeys, State.Amulet, State.Crown, State.Sceptre);
        for (var i = 0; i < 3; i++)
            counts[shards + i] = State.Shard(i);
        ReadOnlySpan<byte> last = [State.Spyglasses, State.ShipPlans == 0 ? (byte)0 : None, State.Sextants, State.PocketWatches, State.BlackBadge, State.SandalwoodBox];
        last.CopyTo(counts.AsSpan(shards + 3));
    }

    private static string NamesOf(Ultima5ThingList list) => list switch
    {
        Ultima5ThingList.Reagents => "reagent-short",
        Ultima5ThingList.Spells => "spell-name",
        Ultima5ThingList.Items => "item-name",
        _ => "arms-short"
    };

    /// <summary>
    /// A line of a list: the number unless there can be only one, a mark or a picture of the slot, and the name (routine e7c2). The first
    /// character of an item's name tells a scroll, a potion and a moonstone.
    /// </summary>
    private void PrintThing(byte mark, Ultima5ThingList list, int thing)
    {
        const int width = 14, potions = 8;
        const byte onlyOne = 0xFF;
        var count = State.Counts(list)[thing];
        if (count != onlyOne)
        {
            if (count == 0)
                PrintText("list-unnumbered");
            else
                PrintNumber(count, 2);
            if (mark < ' ')
                Font = Runes;
            Put(mark);
            Font = Letters;
        }
        var name = text[NamesOf(list), thing];
        switch (name[0])
        {
            case '*':
                Font = Runes;
                PrintText("list-scroll");
                Print(name[1..]);
                Font = Letters;
                break;
            case '!':
                Font = Runes;
                PrintText("list-potion");
                Font = Letters;
                Print(text["potion-short", thing - potions]);
                break;
            case '(':
                PrintText("list-moonstone");
                Font = Runes;
                Put((byte)name[1]);
                Font = Letters;
                break;
            default:
                Print(name);
                break;
        }
        for (var column = Current.Column; column < width; column++)
            Put((byte)' ');
        Put((byte)'\n');
    }

    /// <summary>An arrow under a list if there is more of it.</summary>
    private void ShowMore(bool above, bool below)
    {
        if (above || below)
            ShowLowerMark(above && below ? MoreBoth : above ? MoreAbove : MoreBelow);
        else
            ClearLowerMark();
    }

    /// <summary>The arrows that turn to another page of the statistics.</summary>
    private static readonly string PageKeys = $"{(char)Ultima5Keys.Left}{(char)Ultima5Keys.Right}";
    private const int HomeKey = 0xD3, EndKey = 0xD4, PageUpKey = 0xD5, PageDownKey = 0xD6, PageStep = 7;

    /// <summary>A list to look through (routine e8c8).</summary>
    /// <returns>The key that ended it.</returns>
    private async Task<int> ShowList(Ultima5ThingList list, string title)
    {
        ShowTitle(text[title]);
        ShowItemWindow(ListRows);
        var first = Next(-1);
        if (first == -1)
        {
            ShowItemWindow(ListRows);
            MoveCursor(4, 1);
            PrintText("list-empty");
            ClearLowerMark();
            SelectWindow(MessageWindow);
            return await ReadCommandKey(Ultima5Input.List, PageKeys);
        }
        while (true)
        {
            SelectWindow(PartyWindow);
            MoveCursor(1, 1);
            var last = first;
            for (; last != -1; last = Next(last))
            {
                PrintThing((byte)'-', list, last);
                MoveCursor(Current.Row, 1);
                if (Current.Row == ListRows)
                    break;
            }
            ShowMore(Previous(first) != -1, last != -1 && Next(last) != -1);
            SelectWindow(MessageWindow);
            var key = await ReadCommandKey(Ultima5Input.List, PageKeys);
            switch (key)
            {
                case ' ' or Ultima5Keys.Escape or West or East or >= '0' and <= '6':
                    return key;
                case North or PageUpKey:
                    for (var step = key == North ? 1 : PageStep; step > 0 && Previous(first) != -1; step--)
                        first = Previous(first);
                    break;
                case South or PageDownKey:
                    for (var step = key == South ? 1 : PageStep; step > 0 && last != -1 && Next(last) != -1; step--)
                        (first, last) = (Next(first), Next(last));
                    break;
                case HomeKey:
                    first = Next(-1);
                    break;
                case EndKey:
                    first = Previous(State.Counts(list).Length);
                    for (var step = 1; step < PageStep && Previous(first) != -1; step++)
                        first = Previous(first);
                    break;
            }
        }

        int Next(int thing) => FindOwned(AnyMember, list, thing);
        int Previous(int thing) => FindOwnedBefore(AnyMember, list, thing);
    }

    /// <summary>Z-stats (routine ec1a): two pages for each member, one of goods, and four lists.</summary>
    internal async Task ShowStatistics()
    {
        const int equipment = 12, reagents = 13, spells = 14, items = 15, arms = 16;
        var member = await ChoosePlayer(allowsNobody: true);
        if (member == NobodyChosen)
            member = equipment / 2;
        else if (member < 0)
            return;
        PrintText("stats-status");
        CountItems();
        OpenMiddleEdge();
        var page = member * 2;
        var key = 0;
        while (key is not (' ' or Ultima5Keys.Escape))
        {
            var last = State.PartyCount * 2 - 1;
            page = key switch
            {
                North or West => page == equipment ? last : page < 1 ? arms : page - 1,
                South or East => page == last ? equipment : page < arms ? page + 1 : 0,
                '0' => equipment,
                >= '1' and <= '6' when key - '1' < State.PartyCount => (key - '1') * 2,
                _ => page
            };
            SelectWindow(PartyWindow);
            Report(new Ultima5SceneEvent(Ultima5Scene.Statistics, page));
            switch (page)
            {
                case < equipment when (page & 1) == 0:
                    ShowAbilities(page / 2);
                    break;
                case < equipment:
                    ShowWorn(page / 2);
                    break;
                case equipment:
                    ShowEquipment();
                    break;
                default:
                    key = page switch
                    {
                        reagents => await ShowList(Ultima5ThingList.Reagents, "title-reagents"),
                        spells => await ShowList(Ultima5ThingList.Spells, "title-spells"),
                        items => await ShowList(Ultima5ThingList.Items, "title-items"),
                        _ => await ShowList(Ultima5ThingList.Arms, "title-arms")
                    };
                    continue;
            }
            SelectWindow(MessageWindow);
            key = await ReadCommandKey(Ultima5Input.List, PageKeys);
        }
        LeaveList();
        PrintText("stats-done");
    }

    /// <summary>The party's window as it was before a list.</summary>
    internal void LeaveList()
    {
        ClearLowerMark();
        ClearTitle();
        DrawMiddleEdge();
        ShowParty();
    }
}
