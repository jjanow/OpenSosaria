using System.Globalization;
using static OpenSosaria.Core.Ultima1DosSave;
using static OpenSosaria.Core.Ultima1Text;

namespace OpenSosaria.Core;

public enum Ultima1EquipmentKind
{
    Weapon,
    Armour,
    Spell
}

public sealed record Ultima1ReadyChoice(int Index, char Letter, string Name);

public sealed record Ultima1ReadyMenu(Ultima1EquipmentKind Kind, string Heading, string Prompt,
    IReadOnlyList<Ultima1ReadyChoice> Choices);

public sealed record Ultima1ZtatsEntry(string Name, ushort Quantity, bool IsEquipped = false);

public sealed record Ultima1ZtatsPage(string? Heading, string? PlayerLine, string? Description,
    IReadOnlyList<Ultima1ZtatsEntry> Entries, string ContinuePrompt, string? MoreLabel);

internal sealed class Ultima1InventoryRules(Ultima1TextCatalogue text)
{
    private const int EntriesPerPage = 26;
    internal string CategoryPrompt => text.Read(ReadyCategoryPrompt);
    internal string NoSelection => text.Read(ReadyNoSelection);

    internal Ultima1ReadyMenu ReadyMenu(Ultima1DosSave character, Ultima1EquipmentKind kind)
    {
        var (_, _, _, _, prompt) = Equipment(character, kind);
        return new(kind, text.Read(ReadyHeading), text.Read(prompt), Choices(character, kind, first: 0));
    }

    internal IReadOnlyList<Ultima1ReadyChoice> Choices(Ultima1DosSave character, Ultima1EquipmentKind kind, int first)
    {
        var (table, count, quantity, _, _) = Equipment(character, kind);
        var choices = new List<Ultima1ReadyChoice>();
        for (var index = first; index < count; index++)
        {
            if (quantity(index) != 0)
                choices.Add(new(index, (char)('a' + index), text.ReadName(table, index)));
        }
        return choices.AsReadOnly();
    }

    internal (Ultima1DosSave Character, string Message) ReadyItem(Ultima1DosSave character,
        Ultima1EquipmentKind kind, int? index)
    {
        var (table, count, quantity, equipped, _) = Equipment(character, kind);
        var selected = index is int item && item >= 0 && item < count && quantity(item) != 0
            ? item : equipped;
        var message = selected < count ? text.ReadName(table, selected) : NoSelection;
        return (character.WithEquipment(kind, selected), message);
    }

    internal Queue<Ultima1ZtatsPage> Ztats(Ultima1DosSave character, ushort coin, ushort experience, ushort transport)
    {
        var entries = new List<Ultima1ZtatsEntry>();
        ushort[] attributes = [character.HitPoints, character.Strength, character.Agility, character.Stamina,
            character.Charisma, character.Wisdom, character.Intelligence];
        AddRows(entries, Ultima1NameList.Attributes, 0, attributes.Length, index => attributes[index]);

        var balance = (short)coin;
        if (balance % 10 != 0)
            entries.Add(new(text.Read(ZtatsCopper), unchecked((ushort)(balance % 10))));
        if (balance % 100 >= 10)
            entries.Add(new(text.Read(ZtatsSilver), (ushort)(balance % 100 / 10)));
        if (balance >= 100)
            entries.Add(new(text.Read(ZtatsGold), (ushort)(balance / 100)));
        if (character.EnemyVesselsDestroyed != 0)
            entries.Add(new(text.Read(ZtatsEnemyVessels), character.EnemyVesselsDestroyed));

        foreach (var kind in new[] { Ultima1EquipmentKind.Armour, Ultima1EquipmentKind.Weapon, Ultima1EquipmentKind.Spell })
        {
            var (table, count, quantity, equipped, _) = Equipment(character, kind);
            AddRows(entries, table, 1, count, quantity, equipped);
        }
        AddRows(entries, Ultima1NameList.Transports, 1, TransportCount, character.GetTransportQuantity, transport);
        AddRows(entries, Ultima1NameList.Gems, 0, GemCount, character.GetGemQuantity);

        var level = unchecked((ushort)(1 + (short)experience / 1000));
        var description = text.Read(ZtatsLevelPrefix) + level.ToString(CultureInfo.InvariantCulture) +
            text.Read(character.SexIndex == 0 ? ZtatsMale : ZtatsFemale) +
            text.ReadName(Ultima1NameList.Races, character.RaceIndex) + " " +
            text.ReadName(Ultima1NameList.Classes, character.ClassIndex);
        var continuePrompt = text.Read(ContinuePrompt);
        var pages = new Queue<Ultima1ZtatsPage>();
        var pagesOfEntries = entries.Chunk(EntriesPerPage).ToArray();
        for (var index = 0; index < pagesOfEntries.Length; index++)
        {
            var rows = Array.AsReadOnly(pagesOfEntries[index]);
            var more = index + 1 < pagesOfEntries.Length ? text.Read(ZtatsMore) : null;
            pages.Enqueue(index == 0
                ? new(text.Read(ZtatsHeading), text.Read(ZtatsPlayerPrefix) + character.Name, description, rows,
                    continuePrompt, more)
                : new(null, null, null, rows, continuePrompt, more));
        }
        return pages;
    }

    private void AddRows(List<Ultima1ZtatsEntry> entries, Ultima1NameList table, int first, int count,
        Func<int, ushort> quantity, int equipped = -1)
    {
        for (var index = first; index < count; index++)
        {
            var amount = quantity(index);
            if (amount != 0)
                entries.Add(new(text.ReadName(table, index), amount, index == equipped));
        }
    }

    private static (Ultima1NameList Names, int Count, Func<int, ushort> Quantity, int Equipped, Ultima1Text Prompt)
        Equipment(Ultima1DosSave character, Ultima1EquipmentKind kind) => kind switch
        {
            Ultima1EquipmentKind.Weapon => (Ultima1NameList.Weapons, WeaponCount,
                character.GetWeaponQuantity, character.WeaponIndex, ReadyWeaponPrompt),
            Ultima1EquipmentKind.Armour => (Ultima1NameList.Armour, ArmourCount,
                character.GetArmourQuantity, character.ArmourIndex, ReadyArmourPrompt),
            Ultima1EquipmentKind.Spell => (Ultima1NameList.Spells, SpellCount,
                character.GetSpellQuantity, character.SpellIndex, ReadySpellPrompt),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
}
