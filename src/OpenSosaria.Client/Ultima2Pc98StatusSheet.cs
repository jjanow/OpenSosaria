using System.Globalization;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal readonly record struct Ultima2Pc98TextSpan(int Column, int Row, string Text, byte Color);

/// <summary>Lays out the PC-9801 inventory list: two columns of thirteen dotted entries on each page.</summary>
internal static class Ultima2Pc98StatusSheet
{
    private const int EntryRows = 13;
    private const int PageEntries = EntryRows * 2;
    private const int FirstRow = 5;
    private const int LeftColumn = 2;
    private const int ColumnStep = 19;
    private const int EquippedWidth = 17;
    private const int LabelWidth = 13;
    private const byte White = 7;
    private const byte Red = 2;

    internal static IReadOnlyList<Ultima2Pc98TextSpan> Heading(Ultima2DosSharedText text, Ultima2DosSave character, string player) =>
    [
        new(LeftColumn, 2, player + character.Name, White),
        new(LeftColumn, 3, $"{Label(text.Status["Level"])} {character.Level,2} " +
            $"{text.Status[character.Sex == 'M' ? "Male" : "Female"]} {Name(text.Races, character.Race)} " +
            Name(text.Professions, character.Profession), White)
    ];

    internal static IReadOnlyList<IReadOnlyList<Ultima2Pc98TextSpan>> Pages(Ultima2DosSharedText text, Ultima2DosSave character)
    {
        List<List<Ultima2Pc98TextSpan>> pages = [[]];
        var entry = 0;
        Equipped("Weapon", text.Weapons, character.Weapon);
        Equipped("Armour", text.Armour, character.Armour);
        Equipped("Spell", text.Spells, character.Spell);
        entry++;
        Counted(Label(text.Status["Torches"]), character.Torches);
        Counted(Label(text.Status["Keys"]), character.Keys);
        Counted(Label(text.Status["Tools"]), character.Tools);
        int[] attributes = [character.Strength, character.Agility, character.Stamina, character.Charisma,
            character.Wisdom, character.Intelligence];
        Stock(text.Attributes, id => attributes[id], 0);
        Stock(text.Weapons, character.WeaponAmount, 1);
        entry++;
        Stock(text.Armour, character.ArmourAmount, 1);
        entry++;
        Stock(text.Spells, character.SpellAmount, 1);
        entry++;
        Stock(text.Items, character.ItemAmount, 0);
        return pages;

        void Equipped(string key, string[] names, int id)
        {
            var label = Label(text.Status[key]);
            var name = Name(names, id);
            Add(label + new string('.', Math.Max(0, EquippedWidth - label.Length - name.Length)) + name, Red);
        }

        void Counted(string label, int amount) => Add(label.PadRight(LabelWidth, '.') +
            amount.ToString(CultureInfo.InvariantCulture).PadLeft(4, '.'), White);

        void Stock(string[] names, Func<int, int> amount, int first)
        {
            for (var id = first; id < names.Length; id++)
            {
                if (amount(id) == 0)
                    continue;
                if (entry >= PageEntries)
                {
                    pages.Add([]);
                    entry = 0;
                }
                Counted(names[id], amount(id));
            }
        }

        void Add(string line, byte color)
        {
            pages[^1].Add(new(LeftColumn + entry / EntryRows * ColumnStep, FirstRow + entry % EntryRows, line, color));
            entry++;
        }
    }

    private static string Label(string text) => text.Trim(' ', '\r', '-', ':');
    private static string Name(string[] names, int id) => (uint)id < names.Length ? names[id] : "?";
}
