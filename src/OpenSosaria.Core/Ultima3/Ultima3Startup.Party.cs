namespace OpenSosaria.Core;

/// <summary>The register of twenty characters and the party of four.</summary>
public sealed partial class Ultima3Startup
{
    internal const int RosterEntries = 20;
    /// <summary>The manual's limit, which the record has room for. The program stops at nine letters.</summary>
    private const int MaximumNameLength = 13;
    /// <summary>The longest name that leaves the register's two columns apart.</summary>
    private const int ColumnNameLength = 9;
    private const byte InUse = 0xFF;

    // The party header's fields that this program reads or writes.
    private const int VehicleOffset = 0, PlaceOffset = 2, CountOffset = 7, XOffset = 8, YOffset = 9, SlotsOffset = 10;
    private const byte OnFoot = 0x3F, StartX = 44, StartY = 20;
    /// <summary>What the program keeps in the place byte while it runs. Dispersing a party leaves it in the file.</summary>
    private const byte StartupPlace = 1;

    // Attribute points, in packed decimal.
    private const byte Points = 0x50;
    private const int MinimumAttribute = 5, MaximumAttribute = 25;
    /// <summary>The start value of hit points, food and gold.</summary>
    private const ushort StartAmount = 0x150;
    private const int Dagger = 1, Cloth = 1;

    private int PartyCount
    {
        get => party[CountOffset];
        set => party[CountOffset] = (byte)value;
    }

    private Span<byte> Entry(int number) => roster.AsSpan((number - 1) * Ultima3Character.Length, Ultima3Character.Length);
    private Span<byte> Member(int index) =>
        party.AsSpan(Ultima3Party.HeaderLength + index * Ultima3Character.Length, Ultima3Character.Length);
    private Span<byte> Slots => party.AsSpan(SlotsOffset, Ultima3Party.MaximumMembers);
    private bool AnyMemberActive => Enumerable.Range(0, Ultima3Party.MaximumMembers)
        .Any(index => new Ultima3Character(Member(index)).IsActive);

    private static int FromPacked(byte value) => Ultima3Bcd.ToInt(value);
    private static bool IsEntry(int number) => number is >= 1 and <= RosterEntries;
    private bool IsVacant(int number) => Entry(number)[0] == 0;
    private bool IsInParty(int number) => new Ultima3Character(Entry(number)).InParty == InUse;

    private async Task ExamineRegister()
    {
        // Names too long for two columns get a page for each ten entries instead.
        var paged = Enumerable.Range(1, RosterEntries)
            .Any(number => NameOf(new Ultima3Character(Entry(number))).Length > ColumnNameLength);
        const int half = RosterEntries / 2, top = 13, pageColumn = 8;
        for (var first = 1; first <= RosterEntries; first += half)
        {
            var second = first > half;
            if (paged || !second)
            {
                ClearWindow();
                Screen.Write(11, 16, text["register-title"]);
            }
            for (var row = 0; row < half; row++)
                WriteEntry(first + row, top + row, paged ? pageColumn : second ? 20 : 1);
            if (paged || second)
                await WaitForSpace();
        }
    }

    private void WriteEntry(int number, int row, int column)
    {
        Screen.Write(row, column, $"{number:00}");
        if (IsVacant(number))
            return;
        var character = new Ultima3Character(Entry(number));
        if (IsInParty(number))
        {
            // The manual's diamond. The program prints an asterisk.
            Screen[row, column + 2] = Ultima3TextScreen.Diamond;
            Screen.Cursor = (row, column + 3);
        }
        else
            Screen.Write("-");
        Screen.Write(" " + (char)character.Sex + (char)character.Race + (char)character.Profession +
            (char)character.Status + " " + NameOf(character));
    }

    private static string NameOf(Ultima3Character character)
    {
        var end = character.Record[..14].IndexOf((byte)0);
        return System.Text.Encoding.Latin1.GetString(character.Record[..(end < 0 ? 14 : end)]);
    }

    private async Task TerminateCharacter()
    {
        ClearWindow();
        Screen.Write(15, 15, text["terminate-title"]);
        Screen.Write(18, 16, text["entry"]);
        var number = FromPacked(await ReadNumber());
        if (!IsEntry(number))
            Screen.Write(21, 14, text["entry-range"]);
        else if (IsVacant(number))
            Screen.Write(20, 13, text["no-one-there"]);
        else if (IsInParty(number))
            Screen.Write(21, 13, text["with-a-party"]);
        else if (await IsTerminationConfirmed(NameOf(new Ultima3Character(Entry(number)))))
        {
            Entry(number).Clear();
            Screen.Write(21, 14, text["terminated"]);
            files.Write("ROSTER.ULT", roster);
        }
        await WaitForSpace();
    }

    /// <summary>Asks before a character is lost, as the manual describes. The program does not ask.</summary>
    private async Task<bool> IsTerminationConfirmed(string name)
    {
        const int nameRow = 20, promptRow = 21;
        Screen.Write(nameRow, (Ultima3TextScreen.Columns - name.Length) / 2, name);
        Screen.Write(promptRow, 14, text["confirm"]);
        var confirmed = await IsConfirmed();
        foreach (var row in new[] { nameRow, promptRow })
            Screen.Write(row, 1, new string(' ', Ultima3TextScreen.Columns - 2));
        return confirmed;
    }

    private async Task CreateCharacter()
    {
        ClearWindow();
        Screen.Write(15, 17, text["create-title"]);
        Screen.Write(18, 16, text["entry"]);
        var typed = await ReadNumber();
        var number = FromPacked(typed);
        if (!IsEntry(number))
            Screen.Write(21, 14, text["entry-range"]);
        else if (!IsVacant(number))
            Screen.Write(21, 14, text["not-empty"]);
        else
        {
            var character = new Ultima3Character(new byte[Ultima3Character.Length]);
            ShowCreationForm(typed);
            if (await DescribeCharacter(character) && await IsConfirmed())
            {
                character.Status = Ultima3Character.Good;
                character.HitPoints = character.MaximumHitPoints = StartAmount;
                character.Food = character.Gold = StartAmount;
                character.Weapons[Dagger] = 1;
                character.Armour[Cloth] = 1;
                character.ToRecord().CopyTo(Entry(number));
                files.Write("ROSTER.ULT", roster);
            }
            else
                Entry(number).Clear();
        }
        await WaitForSpace();
    }

    private void ShowCreationForm(byte number)
    {
        ClearWindow();
        Screen.Write(11, 11, text["entry"]);
        Screen.Write(11, 20, text["points"]);
        Screen.Write(13, 14, text["name"]);
        Screen.Write(14, 14, text["sex"]);
        Screen.Write(15, 14, text["race"]);
        Screen.Write(16, 14, text["profession"]);
        Screen.Write(17, 11, text["allot-strength"]);
        Screen.Write(18, 11, text["allot-dexterity"]);
        Screen.Write(19, 11, text["allot-intelligence"]);
        Screen.Write(20, 11, text["allot-wisdom"]);
        Screen.Write(21, 14, text["confirm"]);
        Screen.Write(11, 17, Packed(number));
    }

    /// <summary>Fills in the form. False when no name was given.</summary>
    private async Task<bool> DescribeCharacter(Ultima3Character character)
    {
        var name = new byte[MaximumNameLength + 1];
        Screen.Cursor = (13, 19);
        var length = await ReadLine(name.AsMemory(0, MaximumNameLength));
        name[length] = 0;
        name.CopyTo(character.Record);
        if (length == 0)
            return false;
        character.Sex = (byte)await Choose(14, 19, "sex-choice");
        character.Race = (byte)await Choose(15, 19, "race-choice");
        character.Profession = (byte)await Choose(16, 19, "profession-choice");
        // Any race may take up any profession with any attributes. Points left over are lost.
        var left = FromPacked(Points);
        character.Strength = await Allot(17, 0);
        character.Dexterity = await Allot(18, 2 * MinimumAttribute);
        character.Intelligence = await Allot(19, MinimumAttribute);
        character.Wisdom = await Allot(20, 0);
        return true;

        async Task<byte> Allot(int row, int reserved)
        {
            while (true)
            {
                Screen.Cursor = (row, 27);
                var typed = await ReadNumber();
                var value = FromPacked(typed);
                if (value is < MinimumAttribute or > MaximumAttribute || left - value < reserved)
                    continue;
                left -= value;
                Screen.Write(11, 27, Packed(Ultima3Bcd.ToByte(left)));
                return typed;
            }
        }
    }

    private async Task<bool> IsConfirmed() => await Choose(21, 19, "confirm-choice") == 'Y';

    private async Task FormParty()
    {
        ClearWindow();
        Screen.Write(13, 13, text["form-title"]);
        if (PartyCount != 0)
            Screen.Write(16, 13, text["party-in-use"]);
        else
        {
            for (var player = Ultima3Party.MaximumMembers; player > 0; player--)
                Screen.Write(15 + player, 15, $"{text["player"]}{player}-");
            await ChooseMembers();
        }
        await WaitForSpace();
    }

    private async Task ChooseMembers()
    {
        while (PartyCount < Ultima3Party.MaximumMembers)
        {
            Screen.Cursor = (16 + PartyCount, 24);
            var number = FromPacked(await ReadNumber());
            if (number == 0)
                break;
            if (number > RosterEntries)
            {
                Refuse("no-one-there", 13);
                return;
            }
            // The slot is written before the entry is checked, and stays written after a refusal.
            Slots[PartyCount] = (byte)number;
            if (IsVacant(number))
            {
                Refuse("no-one-there", 13);
                return;
            }
            if (IsInParty(number))
            {
                Refuse("already-selected", 13);
                return;
            }
            SetInParty(number, true);
            PartyCount++;
        }
        if (PartyCount == 0)
        {
            Refuse("no-one-there", 13);
            return;
        }
        // The program looks for active members in the party it loaded, not in the one just chosen, and refuses if it
        // finds one. An empty party has none, so a party that is all dead can be formed.
        if (AnyMemberActive)
        {
            Refuse("no-active-players", 9);
            return;
        }
        party[PlaceOffset] = (byte)Ultima3Place.Sosaria;
        party[VehicleOffset] = OnFoot;
        party[XOffset] = StartX;
        party[YOffset] = StartY;
        for (var index = 0; index < PartyCount; index++)
            Entry(Slots[index]).CopyTo(Member(index));
        files.Write("PARTY.ULT", party);
        files.Write("ROSTER.ULT", roster);
        BeginAutomap(new(party));
        party[PlaceOffset] = StartupPlace;
        Screen.Write(21, 16, text["formed"]);

        void Refuse(string reason, int column)
        {
            Screen.Write(21, column, text[reason]);
            ReleaseMembers();
        }
    }

    /// <summary>A party of nobody but new characters knows nothing of the land.</summary>
    private void BeginAutomap(Ultima3Party formed)
    {
        if (formed.Members.Take(PartyCount).All(member => member is { Experience: 0, HitPoints: StartAmount, Food: StartAmount, Gold: StartAmount }))
            Automap?.Begin("", Ultima3Session.AutomapOwners(formed));
    }

    private async Task DisperseParty()
    {
        ClearWindow();
        Screen.Write(17, 11, text["disperse-title"]);
        if (PartyCount == 0)
            Screen.Write(20, 15, text["no-party"]);
        else
        {
            for (var index = 0; index < PartyCount; index++)
                Member(index).CopyTo(Entry(Slots[index]));
            ReleaseMembers();
            party.AsSpan(Ultima3Party.HeaderLength).Clear();
            party[PlaceOffset] = StartupPlace;
            files.Write("PARTY.ULT", party);
            files.Write("ROSTER.ULT", roster);
            Screen.Write(19, 14, text["dispersed"]);
        }
        await WaitForSpace();
    }

    private void ReleaseMembers()
    {
        for (; PartyCount > 0; PartyCount--)
        {
            SetInParty(Slots[PartyCount - 1], false);
            Slots[PartyCount - 1] = 0;
        }
    }

    private void SetInParty(int number, bool value)
    {
        var character = new Ultima3Character(Entry(number)) { InParty = value ? InUse : (byte)0 };
        character.ToRecord().CopyTo(Entry(number));
    }

    private async Task LookAtCharacter()
    {
        ClearWindow();
        Screen.Write(15, 10, text["look-title"]);
        Screen.Write(18, 16, text["entry"]);
        var typed = await ReadNumber();
        var number = FromPacked(typed);
        if (!IsEntry(number))
            Screen.Write(21, 14, text["entry-range"]);
        else if (IsVacant(number))
            Screen.Write(21, 13, text["no-one-there"]);
        else
            ShowCharacter(typed, IsInParty(number) ? PartyCopy(number) : new(Entry(number)));
        await WaitForSpace();

        // The copy in the party is the current one. The last slot serves when no slot holds the number.
        Ultima3Character PartyCopy(int entry)
        {
            var slot = Slots.IndexOf((byte)entry);
            return new(Member(slot < 0 ? Ultima3Party.MaximumMembers - 1 : slot));
        }
    }

    private void ShowCharacter(byte number, Ultima3Character character)
    {
        ClearWindow();
        Screen.Write(11, 15, text["entry"] + Packed(number));
        Show(13, 3, "name", ZeroTerminated(character));
        Show(14, 3, "sex", Word("sex-choice", character.Sex));
        Show(15, 3, "race", Word("race-choice", character.Race));
        Show(16, 3, "profession", Word("profession-choice", character.Profession));
        Show(17, 1, "status", Word("status-choice", character.Status));
        Show(19, 1, "weapon", Equipment("weapon-name", character.Weapons[0], character.Weapons.Length));
        Show(20, 1, "armour", Equipment("armour-name", character.Armour[0], character.Armour.Length));
        Show(13, 27, "strength", Packed(character.Strength));
        Show(14, 26, "dexterity", Packed(character.Dexterity));
        Show(15, 23, "intelligence", Packed(character.Intelligence));
        Show(16, 29, "wisdom", Packed(character.Wisdom));
        Show(18, 23, "hit-points", PackedWord(character.HitPoints));
        Show(19, 23, "experience", PackedWord(character.Experience));
        Show(20, 29, "food", PackedWord(character.Food));
        Show(21, 29, "gold", PackedWord(character.Gold));

        void Show(int row, int column, string label, string value) => Screen.Write(row, column, text[label] + value);

        // A letter outside the list prints its last word. Ashes depends on that: the list holds P in its place.
        string Word(string list, byte value)
        {
            var keys = text[list + "-keys"];
            var index = keys.IndexOf((char)value);
            return text[$"{list}-{(index < 0 ? keys.Length - 1 : index)}"];
        }

        string Equipment(string list, byte value, int count) => value < count ? text[$"{list}-{value}"] : "";

        static string ZeroTerminated(Ultima3Character shown)
        {
            var end = shown.Record.IndexOf((byte)0);
            return System.Text.Encoding.Latin1.GetString(end < 0 ? shown.Record : shown.Record[..end]);
        }
    }

    private static string Packed(byte value) => value.ToString("X2", System.Globalization.CultureInfo.InvariantCulture);
    private static string PackedWord(ushort value) =>
        value.ToString("X4", System.Globalization.CultureInfo.InvariantCulture);
}
