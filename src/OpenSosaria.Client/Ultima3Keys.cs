using Microsoft.Xna.Framework.Input;

namespace OpenSosaria.Client;

/// <summary>Turns today's keys into the words the BIOS gave a DOS program: scan code above character.</summary>
internal static class Ultima3Keys
{
    internal const ushort Enter = 0x1C0D, Backspace = 0x0E08, Escape = 0x011B, Space = 0x3920;
    internal const ushort Up = 0x4800, Down = 0x5000, Left = 0x4B00, Right = 0x4D00;
    // The rows of the PC keyboard, plain and shifted, and the scan code of the first key of each.
    private static readonly (string Plain, string Shifted, int FirstScan)[] rows =
    [
        ("1234567890-=", "!@#$%^&*()_+", 0x02), ("qwertyuiop[]", "QWERTYUIOP{}", 0x10),
        ("asdfghjkl;'`", "ASDFGHJKL:\"~", 0x1E), ("\\zxcvbnm,./", "|ZXCVBNM<>?", 0x2B)
    ];

    private static readonly Dictionary<Keys, char> marks = new()
    {
        [Keys.OemMinus] = '-', [Keys.OemPlus] = '=', [Keys.OemOpenBrackets] = '[', [Keys.OemCloseBrackets] = ']',
        [Keys.OemSemicolon] = ';', [Keys.OemQuotes] = '\'', [Keys.OemTilde] = '`', [Keys.OemPipe] = '\\',
        [Keys.OemComma] = ',', [Keys.OemPeriod] = '.', [Keys.OemQuestion] = '/'
    };

    /// <summary>The key word of a character that the PC keyboard can type, or null.</summary>
    internal static ushort? ForCharacter(char character)
    {
        switch (character)
        {
            case ' ': return Space;
            case '\r': return Enter;
            case '\x1b': return Escape;
            case '\b': return Backspace;
        }
        foreach (var (plain, shifted, firstScan) in rows)
        {
            var index = plain.IndexOf(character);
            if (index < 0)
                index = shifted.IndexOf(character);
            if (index >= 0)
                return (ushort)(firstScan + index << 8 | character);
        }
        return null;
    }

    /// <summary>The key word of a letter, digit or mark, or null for the keys the action layer handles.</summary>
    internal static ushort? ForKey(Keys key, bool shift, bool alt, bool capsLock)
    {
        char plain;
        if (key is >= Keys.A and <= Keys.Z)
        {
            plain = (char)('a' + (key - Keys.A));
            shift ^= capsLock;
        }
        else if (key is >= Keys.D0 and <= Keys.D9)
            plain = (char)('0' + (key - Keys.D0));
        else if (key is >= Keys.NumPad0 and <= Keys.NumPad9)
            (plain, shift) = ((char)('0' + (key - Keys.NumPad0)), false);
        else if (!marks.TryGetValue(key, out plain))
            return null;
        foreach (var (row, shifted, firstScan) in rows)
            if (row.IndexOf(plain) is >= 0 and var index)
                // With Alt the BIOS gives letters no character, and digits a scan code of their own.
                return alt ? char.IsAsciiDigit(plain) ? (ushort)(0x7800 + (index << 8)) : (ushort)(firstScan + index << 8) :
                    (ushort)(firstScan + index << 8 | (shift ? shifted[index] : plain));
        return null;
    }
}
