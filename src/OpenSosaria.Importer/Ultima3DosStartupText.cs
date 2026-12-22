namespace OpenSosaria.Importer;

/// <summary>Names the strings and choice lists of BOOTUP.COM and the title tables of ULTIMA.COM.</summary>
internal static class Ultima3DosStartupText
{
    private static readonly (string Name, int Address)[] Strings =
    [
        ("insert-disk", 0xC90), ("banner", 0xCA9), ("press-space", 0xCB6),
        ("credit-first", 0xCC6), ("credit-second", 0xCE9), ("omen-first", 0xD0E), ("omen-second", 0xD29),
        ("entry", 0xCFA), ("entry-range", 0xD01),
        ("main-option", 0xE2F), ("main-view", 0xE38), ("main-organize", 0xE4B), ("main-journey", 0xE5C),
        ("party-title", 0xE8F), ("party-option", 0xEA2), ("party-examine", 0xEAA), ("party-create", 0xEBF),
        ("party-form", 0xED2), ("party-disperse", 0xEE1), ("party-terminate", 0xEF4), ("party-look", 0xF14),
        ("party-main", 0xF0A),
        ("register-title", 0xF74), ("terminate-title", 0xF7D), ("no-one-there", 0xF88), ("with-a-party", 0xF97),
        ("terminated", 0xFA6), ("create-title", 0xFB3), ("not-empty", 0xFBA), ("points", 0xFC7),
        ("name", 0xFD1), ("sex", 0xFD7), ("race", 0xFDD), ("profession", 0xFE3),
        ("allot-strength", 0xFE9), ("allot-dexterity", 0xFFA), ("allot-intelligence", 0x100B),
        ("allot-wisdom", 0x101C), ("confirm", 0x102D),
        ("look-title", 0x10FE), ("status", 0x1112), ("weapon", 0x111A), ("armour", 0x1122), ("strength", 0x112A),
        ("dexterity", 0x1134), ("intelligence", 0x113F), ("wisdom", 0x114D), ("hit-points", 0x1155),
        ("experience", 0x1161), ("food", 0x116D), ("gold", 0x1173),
        ("player", 0x1179), ("form-title", 0x1181), ("party-in-use", 0x1190), ("already-selected", 0x119F),
        ("formed", 0x11B0), ("no-active-players", 0x11B9), ("strange-disk", 0x11CD), ("no-party", 0x11DC),
        ("dispersed", 0x11E7), ("disperse-title", 0x11F4)
    ];

    // A choice list is its keys, then the addresses of the words they print, in the same order.
    private static readonly (string Name, int Keys, int Count)[] Choices =
    [
        ("main-choice", 0xE83, 4), ("party-choice", 0xF59, 9), ("sex-choice", 0x1045, 3), ("race-choice", 0x106B, 5),
        ("profession-choice", 0x10D0, 11), ("confirm-choice", 0x10F8, 2), ("status-choice", 0xD5D, 4)
    ];

    // Words chosen by a number in the record.
    private static readonly (string Name, int Words, int Count)[] Lists =
        [("weapon-name", 0xDFF, 16), ("armour-name", 0xE1F, 8)];

    internal static readonly (string Name, int Address, int Length)[] TitleTables =
        [("dissolve-seed", 0x5A2D, 2), ("walk-steps", 0x5FE7, 12)];

    internal static Dictionary<string, string> Read(byte[] program)
    {
        var strings = Strings.ToList();
        foreach (var (name, keys, count) in Choices)
            AddWords(name, keys + count, count);
        foreach (var (name, words, count) in Lists)
            AddWords(name, words, count);
        var result = Ultima3DosText.Read(program, strings);
        foreach (var (name, keys, count) in Choices)
            result.Add(name + "-keys", System.Text.Encoding.Latin1.GetString(program, keys - Ultima3DosText.LoadAddress, count));
        return result;

        void AddWords(string name, int words, int count)
        {
            for (var i = 0; i < count; i++)
                strings.Add(($"{name}-{i}", Word(words + 2 * i)));
        }

        int Word(int address) => program[address - Ultima3DosText.LoadAddress] |
            program[address + 1 - Ultima3DosText.LoadAddress] << 8;
    }
}
