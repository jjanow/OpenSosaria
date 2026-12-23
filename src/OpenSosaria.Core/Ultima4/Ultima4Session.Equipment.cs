namespace OpenSosaria.Core;

/// <summary>Weapons and armour, and the pages about the party. See docs/re/ultima4/equipment.md.</summary>
public sealed partial class Ultima4Session
{
    private const int StatsPages = 14, WeaponsPage = 8, LastPageRow = 8;

    /// <summary>Changes a character's weapon (routine 7631). In a fight it is the one whose turn it is.</summary>
    private async Task ReadyWeapon()
    {
        var fights = Scene >= Ultima4Scene.Combat;
        await Say(fights ? "ready-in-fight" : "ready");
        var member = fights ? Active : await ReadMember(text["ready-member"]);
        if (member < 0)
            return;
        ClearParty();
        await DrawWeapons();
        var letter = await ChooseEquipment('P', "ready-weapon");
        if (letter < 0)
            return;
        var (weapon, character) = (letter - 'A', Party.Members[member]);
        if (weapon != 0 && Party.Weapons[weapon] == 0)
            await Say("none-left");
        else if (weapon != 0 && !CanReady(weapon, character.Profession))
            await RefuseEquipment(text["weapon", weapon], true, character);
        else
        {
            Exchange(Party.Weapons, character.Weapon, weapon);
            character.Weapon = (ushort)weapon;
            await Print(text["weapon", weapon]);
            NewLine();
        }
    }

    /// <summary>Changes a character's armour (routine 7732).</summary>
    private async Task WearArmour()
    {
        await Say("wear");
        var member = await ReadMember(text["wear-member"]);
        if (member < 0)
            return;
        ClearParty();
        await DrawArmour();
        var letter = await ChooseEquipment('H', "wear-armour");
        if (letter < 0)
            return;
        var (armour, character) = (letter - 'A', Party.Members[member]);
        if (armour != 0 && Party.Armours[armour] == 0)
            await Say("none-left");
        else if (armour != 0 && !CanWear(armour, character.Profession))
            await RefuseEquipment(text["armour", armour], false, character);
        else
        {
            Exchange(Party.Armours, character.Armour, armour);
            character.Armour = (ushort)armour;
            await Print(text["armour", armour]);
            NewLine();
        }
    }

    /// <summary>The program's table, and what the manual promises beyond it: a fighter uses everything, a tinker and a paladin any weapon.</summary>
    private bool CanReady(int weapon, Ultima4Profession profession) => rules.CanReady(weapon, profession) ||
        !PlaysAsProgram && (profession == Ultima4Profession.Fighter ||
            weapon == MagicWand && profession is Ultima4Profession.Tinker or Ultima4Profession.Paladin);

    private bool CanWear(int armour, Ultima4Profession profession) =>
        rules.CanWear(armour, profession) || !PlaysAsProgram && profession == Ultima4Profession.Fighter;

    private async Task<int> ChooseEquipment(char last, string prompt)
    {
        (Row, Column) = (WindowRow, WindowColumn);
        var letter = await ReadChoice(text[prompt], 'A', last);
        ClearParty();
        DrawPartyBorder();
        ShowParty();
        if (Scene >= Ultima4Scene.Combat)
            InvertMember(Active, isTurn: true);
        return letter;
    }

    /// <summary>What was worn goes back to the party's stock, of which it keeps 99 at most.</summary>
    private static void Exchange(Ultima4Words stock, int old, int chosen)
    {
        if (old != 0)
            stock[old] = (ushort)Math.Min(stock[old] + 1, MaximumStock);
        if (chosen != 0)
            stock[chosen]--;
    }

    // Routine 75dc
    private async Task RefuseEquipment(string name, bool withArticle, Ultima4Character character)
    {
        await Say("equipment-a");
        await Print(text["person", (int)character.Profession]);
        await Say("equipment-refused");
        if (withArticle)
            Put('a');
        NewLine();
        await Print(name);
        NewLine();
        Sound(Refused);
    }

    /// <summary>The pages about each character and the party's things (routine 4e45).</summary>
    private async Task ShowStats()
    {
        if (Scene >= Ultima4Scene.Combat)
        {
            await Say("ztats");
            InvertMember(Active, isTurn: true);
            await TurnPages(Active);
            InvertMember(Active, isTurn: true);
            return;
        }
        var member = await ReadMember(text["ztats-member"]);
        if (member != -1)
            await TurnPages(member == -2 ? WeaponsPage : member);
    }

    /// <summary>
    /// Shows pages until a key that is not for turning them (routine 4cc1). The characters are first, then six pages from
    /// weapons to mixtures.
    /// </summary>
    private async Task TurnPages(int page)
    {
        const ushort home = 0x4700, pageUp = 0x4900, end = 0x4F00, pageDown = 0x5100;
        var (row, column) = (Row, Column);
        while (page >= 0)
        {
            ClearParty();
            DrawPartyBorder();
            await DrawPage(page);
            var key = await ReadKeyQuietly();
            switch (key)
            {
                case home: page = 0; break;
                case end: page = StatsPages - 1; break;
                case pageUp:
                    page = page switch { 0 => StatsPages - 1, <= WeaponsPage => 0, _ => WeaponsPage };
                    break;
                case pageDown:
                    page = page switch { < WeaponsPage => WeaponsPage, < StatsPages - 1 => StatsPages - 1, _ => 0 };
                    break;
                case Up or Left:
                    page = page == WeaponsPage ? Party.Size - 1 : (page + StatsPages - 1) % StatsPages;
                    break;
                case Down or Right:
                    page = (page + 1) % StatsPages;
                    if (page == Party.Size)
                        page = WeaponsPage;
                    break;
                default:
                    var digit = (char)(byte)key;
                    if (digit is < '0' or > '8' || digit == '0' && key != 0x0B30)
                        page = -1;
                    else if (digit == '0')
                        page = WeaponsPage;
                    else if (digit - '0' > Party.Size)
                        Sound(Refused);
                    else
                        page = digit - '1';
                    break;
            }
        }
        DrawPartyBorder();
        ClearParty();
        ShowParty();
        (Row, Column) = (row, column);
    }

    private Task DrawPage(int page) => page switch
    {
        < WeaponsPage => DrawCharacter(page),
        WeaponsPage => DrawWeapons(),
        9 => DrawArmour(),
        10 => DrawEquipment(),
        11 => DrawItems(),
        12 => DrawReagents(),
        _ => DrawMixtures()
    };

    private Task DrawPageTitle(Ultima4Page page, string title, int shift = 0, int member = 0, string profession = "")
    {
        Report(new Ultima4PageEvent(page, title, member, profession));
        Row = 0;
        return DrawTitle(title, shift);
    }

    /// <summary>A title in the middle of the window, in the frame when it is on the top line (routine 45d6).</summary>
    private async Task DrawTitle(string title, int shift = 0)
    {
        const char left = (char)0x10, right = (char)0x11;
        const int width = 12;
        var length = Math.Min(title.Length, width) & ~1;
        Column = (length > 7 ? 1 : 0) + (width - length) / 2 + shift + WindowColumn + 1;
        if (Row == 0)
        {
            Column--;
            Put(left);
        }
        await Print(title);
        if (Row == 0)
            Put(right);
    }

    private async Task DrawLabel(int row, int column, string label, int value, int width)
    {
        await PrintAt(row, column, text[label]);
        PutNumber(value, width);
    }

    // Routine 4689
    private async Task DrawCharacter(int member)
    {
        const int second = 32;
        var character = Party.Members[member];
        await DrawPageTitle(Ultima4Page.Member, character.Name, member: member, profession: text["person", (int)character.Profession]);
        (Row, Column) = (1, WindowColumn);
        Put((char)character.Sex);
        Row = 1;
        await DrawTitle(text["person", (int)character.Profession]);
        Column = 38;
        Put((char)character.Status);
        await DrawLabel(3, WindowColumn + 1, "ztats-magic", character.MagicPoints, 2);
        Column = second;
        await Say("ztats-level");
        Put((char)('0' + character.MaximumHitPoints / 100));
        await DrawLabel(4, WindowColumn, "ztats-strength", character.Strength, 2);
        await DrawLabel(4, second, "ztats-hit-points", character.HitPoints, 4);
        await DrawLabel(5, WindowColumn, "ztats-dexterity", character.Dexterity, 2);
        await DrawLabel(5, second, "ztats-maximum", character.MaximumHitPoints, 4);
        await DrawLabel(6, WindowColumn, "ztats-intelligence", character.Intelligence, 2);
        await DrawLabel(6, second, "ztats-experience", character.Experience, 4);
        await PrintAt(7, WindowColumn, text["ztats-weapon"]);
        await Print(text["weapon", character.Weapon]);
        await PrintAt(8, WindowColumn, text["ztats-armour"]);
        await Print(text["armour", character.Armour]);
    }

    // Routine 4832
    private async Task DrawWeapons()
    {
        const int half = 8;
        await DrawPageTitle(Ultima4Page.Weapons, text["ztats-weapons"]);
        await PrintAt(1, WindowColumn, text["ztats-hands"]);
        (Row, Column) = (2, WindowColumn);
        for (var i = 1; i < Party.Weapons.Count; i++)
        {
            if (Party.Weapons[i] == 0)
                continue;
            Put((char)('A' + i));
            PutNumber(Party.Weapons[i], 2, '-');
            Put('-');
            await Print(text["weapon-short", i]);
            NextPlace();
        }
        while (Column <= LastColumn)
        {
            await Say("ztats-half-blank");
            NextPlace();
        }

        void NextPlace()
        {
            Column = Column - 1 & ~7;
            if (++Row <= LastPageRow)
                return;
            Row = 1;
            Column += half;
        }
    }

    // Routine 48f8
    private async Task DrawArmour()
    {
        await DrawPageTitle(Ultima4Page.Armour, text["ztats-armours"]);
        await PrintAt(1, WindowColumn, text["ztats-no-armour"]);
        Row = 2;
        for (var i = 1; i < Party.Armours.Count; i++)
            if (Party.Armours[i] != 0)
                await DrawStock(i, Party.Armours[i], text["armour", i]);
        await BlankPage();
    }

    private async Task DrawStock(int index, int count, string name)
    {
        Column = WindowColumn;
        Put((char)('A' + index));
        PutNumber(count, 2, '-');
        Put('-');
        await Print(name);
        while (Column != LastColumn)
            Put(' ');
        Row++;
    }

    // Routine 45b5
    private async Task BlankPage()
    {
        for (; Row <= LastPageRow; Row++)
        {
            Column = WindowColumn;
            await Say("ztats-blank");
        }
    }

    // Routine 4987
    private async Task DrawEquipment()
    {
        await DrawPageTitle(Ultima4Page.Equipment, text["ztats-equipment"], -1);
        await Line(1, Party.Torches, "ztats-torches");
        await Line(2, Party.Gems, "ztats-gems");
        await Line(3, Party.Keys, "ztats-keys");
        if (Party.Sextants != 0)
            await Line(4, Party.Sextants, "ztats-sextants");
        Row++;
        await BlankPage();

        async Task Line(int row, int count, string name)
        {
            (Row, Column) = (row, WindowColumn);
            PutNumber(count, 2, ' ');
            await Say(name);
        }
    }

    // Routine 4a3d
    private async Task DrawItems()
    {
        await DrawPageTitle(Ultima4Page.Items, text["ztats-items"]);
        Row = 1;
        await Letters(Party.Stones, "ztats-stones", "ztats-stone-letters");
        await Letters(Party.Runes, "ztats-runes", "ztats-rune-letters");
        if (Has(Ultima4Items.AbyssItems))
        {
            Column = WindowColumn;
            if (Has(Ultima4Items.Bell))
                await Say("ztats-bell");
            if (Has(Ultima4Items.Book))
                await Say("ztats-book");
            if (Has(Ultima4Items.Candle))
            {
                await Say("ztats-candle");
                // The last letter has room only without all three.
                if (!Has(Ultima4Items.Book) || !Has(Ultima4Items.Bell))
                    Put('e');
            }
            Row++;
        }
        if (Has(Ultima4Items.AllKeys))
        {
            Column = WindowColumn;
            await Say("ztats-key");
            if (Has(Ultima4Items.TruthKey))
                Put('T');
            if (Has(Ultima4Items.LoveKey))
                Put('L');
            if (Has(Ultima4Items.CourageKey))
                Put('C');
            Row++;
        }
        await Single(Ultima4Items.Horn, "ztats-horn");
        await Single(Ultima4Items.Wheel, "ztats-wheel");
        await Single(Ultima4Items.Skull, "ztats-skull");

        async Task Letters(byte owned, string label, string letters)
        {
            if (owned == 0)
                return;
            Column = WindowColumn;
            await Say(label);
            for (var i = 0; i < Ultima4Party.Virtues; i++)
                if ((owned & 1 << i) != 0)
                    Put(text[letters][i]);
            Row++;
        }

        async Task Single(ushort item, string name)
        {
            if (!Has(item))
                return;
            Column = WindowColumn;
            await Say(name);
            if (item != Ultima4Items.Skull)
                Row++;
        }
    }

    private bool Has(ushort items) => (Party.Items & items) != 0;

    // Routine 4bc7
    private async Task DrawReagents()
    {
        await DrawPageTitle(Ultima4Page.Reagents, text["ztats-reagents"]);
        Row = 1;
        for (var i = 0; i < Party.Reagents.Count; i++)
            if (Party.Reagents[i] != 0)
                await DrawStock(i, Party.Reagents[i], text["herb", i]);
        await BlankPage();
    }

    // Routine 4c42. Three columns: what does not fit is left out.
    private async Task DrawMixtures()
    {
        const int width = 5, lastColumn = 38;
        await DrawPageTitle(Ultima4Page.Mixtures, text["ztats-mixtures"]);
        (Row, Column) = (1, WindowColumn);
        for (var i = 0; i < Party.Mixtures.Count; i++)
        {
            if (Party.Mixtures[i] == 0)
                continue;
            Put((char)('A' + i));
            Put('-');
            PutNumber(Party.Mixtures[i], 2);
            Column -= width - 1;
            if (++Row <= LastPageRow)
                continue;
            Row = 1;
            Column += width;
            if (Column > lastColumn)
                return;
        }
    }
}

public sealed partial class Ultima4Rules
{
    /// <summary>Whether a profession can use a weapon or armour: a bit each, from the highest (2334, 2344).</summary>
    internal bool CanReady(int weapon, Ultima4Profession profession) => (Table("weapon-users")[weapon] & 0x80 >> (int)profession) != 0;
    internal bool CanWear(int armour, Ultima4Profession profession) => (Table("armour-users")[armour] & 0x80 >> (int)profession) != 0;
}
