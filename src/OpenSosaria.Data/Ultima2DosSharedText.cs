using System.Globalization;
using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>Imported DOS status and character labels, in their original ID order.</summary>
public sealed record Ultima2DosSharedText(Dictionary<string, string> Lines, Dictionary<string, string> Status,
    Dictionary<string, string> Startup,
    string[] Weapons, string[] Armour, string[] Spells, string[] Items, string[] Attributes,
    string[] Races, string[] Professions)
{
    internal static readonly string[] TitleCardKeys = ["Presents1", "Presents2", "Credits1", "Credits2", "Credits3", "Credits4"];
    internal static readonly string[] HudKeys = ["HitPoints", "Food", "Experience", "Gold", "Command"];
    internal static readonly string[] CommandWindowKeys = ["North", "South", "East", "West", "Pass", "InvalidMove",
        "UnlockDirection", "Fuel", "Xeno", "Yako", "Zabo"];
    internal static readonly string[] EventKeys = Enum.GetNames<Ultima2EventMessage>();
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasTitleCards => TitleCardKeys.All(key => !string.IsNullOrEmpty(Startup.GetValueOrDefault(key)));
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasHudText => HudKeys.All(key => !string.IsNullOrEmpty(Status.GetValueOrDefault(key)));
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasCommandWindowText => CommandWindowKeys.All(key => !string.IsNullOrEmpty(Status.GetValueOrDefault(key)));
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasEventText => EventKeys.All(key => !string.IsNullOrEmpty(Lines.GetValueOrDefault(key)));

    internal void Validate()
    {
        if (Lines is null || Enum.GetValues<Ultima2SharedMessage>().Any(message =>
                string.IsNullOrEmpty(Lines.GetValueOrDefault(message.ToString()))) ||
            Status is null || new[] { "Level", "Male", "Female", "Weapon", "Armour", "Spell", "Torches", "Keys",
                "Tools", "Weapons", "Armours", "Spells", "Items", "Plural", "Separator" }
                .Any(key => string.IsNullOrEmpty(Status.GetValueOrDefault(key))) ||
            Startup is null || new[] { "Title", "Title1", "Title2", "Title3", "Copyright", "Publisher", "Type",
                "Demo", "Play", "Create", "Choice", "Generation", "Points", "Demo1a", "Demo1b", "Demo2a", "Demo2b",
                "Demo3a", "Demo3b", "Demo4a", "Demo4b", "Demo5a", "Demo5b", "Demo6a", "Demo6b" }
                .Any(key => string.IsNullOrEmpty(Startup.GetValueOrDefault(key))) ||
            EventKeys.Any(Lines.ContainsKey) && !HasEventText ||
            TitleCardKeys.Any(Startup.ContainsKey) && !HasTitleCards ||
            HudKeys.Any(Status.ContainsKey) && !HasHudText ||
            CommandWindowKeys.Any(Status.ContainsKey) && !HasCommandWindowText ||
            !Valid(Weapons, 10) || !Valid(Armour, 7) || !Valid(Spells, 10) || !Valid(Items, 16) ||
            !Valid(Attributes, 6) || !Valid(Races, 4) || !Valid(Professions, 4))
            throw new InvalidDataException("Invalid Ultima II DOS shared command and status text.");

        static bool Valid(string[] labels, int count) =>
            labels is not null && labels.Length == count && labels.All(label => !string.IsNullOrEmpty(label));
    }

    internal string Message(Ultima2SharedMessage message) => Lines[message.ToString()];

    /// <summary>The line for an event, or null in a module imported before these lines were read.</summary>
    internal string? Message(Ultima2EventMessage message) => Lines.GetValueOrDefault(message.ToString());

    /// <summary>Formats the live character, equipment and nonzero inventory counts for the status screen.</summary>
    public IReadOnlyList<string> StatusLines(Ultima2DosSave character)
    {
        var rows = new List<string>
        {
            " " + character.Name,
            " " + Status["Level"].Trim() + " " + Number(character.Level) + " " +
                Status[character.Sex == 'M' ? "Male" : "Female"] + " " +
                Label(Races, character.Race) + " " + Label(Professions, character.Profession),
            "",
            Pair(" " + Status["Weapon"] + Label(Weapons, character.Weapon), 29, Status["Torches"] + Number(character.Torches)),
            Pair(" " + Status["Armour"] + Label(Armour, character.Armour), 32, Status["Keys"] + Number(character.Keys)),
            Pair("    " + Status["Spell"] + Label(Spells, character.Spell), 31, Status["Tools"] + Number(character.Tools)),
            Pair(Pair(" " + Attribute(0, character.Strength), 16, Attribute(2, character.Stamina)), 30, Attribute(4, character.Wisdom)),
            Pair(Pair("  " + Attribute(1, character.Agility), 15, Attribute(3, character.Charisma)), 29, Attribute(5, character.Intelligence)),
            ""
        };
        Stock(9, Status["Weapons"], Weapons, character.WeaponAmount, 1, plural: true);
        Stock(12, Status["Armours"], Armour, character.ArmourAmount, 1, plural: false);
        Stock(14, Status["Spells"], Spells, character.SpellAmount, 1, plural: true);
        Stock(18, Status["Items"], Items, character.ItemAmount, 0, plural: true, singularId: 3);
        return rows;

        string Attribute(int id, int value) => Attributes[id] + "-" + Number(value);

        void Stock(int startRow, string heading, string[] labels, Func<int, int> amount, int first, bool plural, int singularId = -1)
        {
            while (rows.Count < startRow)
                rows.Add("");
            var line = " " + heading;
            for (var id = first; id < labels.Length; id++)
            {
                var quantity = amount(id);
                if (quantity == 0)
                    continue;
                var entry = labels[id] + (plural && id != singularId ? Status["Plural"] : "") +
                    Status["Separator"] + Number(quantity) + " ";
                line += entry;
            }
            // Column 38 is the last printable column. The original continues at column 1,
            // even when that splits an inventory label in the middle of a word.
            while (line.Length > 39)
            {
                rows.Add(line[..39].TrimEnd());
                line = " " + line[39..];
            }
            rows.Add(line.TrimEnd());
        }
    }

    private static string Number(int value) => value.ToString("D2", CultureInfo.InvariantCulture);
    private static string Label(string[] labels, int index) =>
        (uint)index < labels.Length ? labels[index] : "?";
    private static string Pair(string left, int column, string right) =>
        left.PadRight(Math.Max(left.Length, column)) + right;
}
