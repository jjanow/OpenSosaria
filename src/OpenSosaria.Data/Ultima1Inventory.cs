using System.Globalization;
using static OpenSosaria.Data.Ultima1DosSave;

namespace OpenSosaria.Data;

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

internal sealed class Ultima1InventoryRules(Ultima1DosText text)
{
    private const int EntriesPerPage = 26;
    internal string CategoryPrompt => text.Read(0x26a3);
    internal string NoSelection => text.Read(0x26be);

    internal Ultima1ReadyMenu ReadyMenu(Ultima1DosSave character, Ultima1EquipmentKind kind)
    {
        var (table, count, quantity, _, prompt) = Equipment(character, kind);
        var choices = new List<Ultima1ReadyChoice>();
        for (var index = 0; index < count; index++)
        {
            if (quantity(index) != 0)
                choices.Add(new(index, (char)('a' + index), text.ReadName(table, index)));
        }
        return new(kind, text.Read(0x267e), text.Read(prompt), choices.AsReadOnly());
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
        AddRows(entries, 0x28aa, 0, attributes.Length, index => attributes[index]);

        var balance = (short)coin;
        if (balance % 10 != 0)
            entries.Add(new(text.Read(0x399d), unchecked((ushort)(balance % 10))));
        if (balance % 100 >= 10)
            entries.Add(new(text.Read(0x39ab), (ushort)(balance % 100 / 10)));
        if (balance >= 100)
            entries.Add(new(text.Read(0x39b9), (ushort)(balance / 100)));
        if (character.EnemyVesselsDestroyed != 0)
            entries.Add(new(text.Read(0x39c7), character.EnemyVesselsDestroyed));

        foreach (var kind in new[] { Ultima1EquipmentKind.Armour, Ultima1EquipmentKind.Weapon, Ultima1EquipmentKind.Spell })
        {
            var (table, count, quantity, equipped, _) = Equipment(character, kind);
            AddRows(entries, table, 1, count, quantity, equipped);
        }
        AddRows(entries, 0x29ae, 1, TransportCount, character.GetTransportQuantity, transport);
        AddRows(entries, 0x29e4, 0, GemCount, character.GetGemQuantity);

        var level = unchecked((ushort)(1 + (short)experience / 1000));
        var description = text.Read(0x3984) + level.ToString(CultureInfo.InvariantCulture) +
            text.Read(character.SexIndex == 0 ? 0x398d : 0x3994) +
            text.ReadName(0x283c, character.RaceIndex) + " " + text.ReadName(0x2860, character.ClassIndex);
        var continuePrompt = text.Read(0x19d2);
        var pages = new Queue<Ultima1ZtatsPage>();
        var pagesOfEntries = entries.Chunk(EntriesPerPage).ToArray();
        for (var index = 0; index < pagesOfEntries.Length; index++)
        {
            var rows = Array.AsReadOnly(pagesOfEntries[index]);
            var more = index + 1 < pagesOfEntries.Length ? text.Read(0x3962) : null;
            pages.Enqueue(index == 0
                ? new(text.Read(0x396f), text.Read(0x397b) + character.Name, description, rows, continuePrompt, more)
                : new(null, null, null, rows, continuePrompt, more));
        }
        return pages;
    }

    private void AddRows(List<Ultima1ZtatsEntry> entries, int table, int first, int count,
        Func<int, ushort> quantity, int equipped = -1)
    {
        for (var index = first; index < count; index++)
        {
            var amount = quantity(index);
            if (amount != 0)
                entries.Add(new(text.ReadName(table, index), amount, index == equipped));
        }
    }

    private static (int NameTable, int Count, Func<int, ushort> Quantity, int Equipped, int Prompt)
        Equipment(Ultima1DosSave character, Ultima1EquipmentKind kind) => kind switch
        {
            Ultima1EquipmentKind.Weapon => (0x277e, WeaponCount, character.GetWeaponQuantity, character.WeaponIndex, 0x2689),
            Ultima1EquipmentKind.Armour => (0x2968, ArmourCount, character.GetArmourQuantity, character.ArmourIndex, 0x2692),
            Ultima1EquipmentKind.Spell => (0x2910, SpellCount, character.GetSpellQuantity, character.SpellIndex, 0x269b),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
}
