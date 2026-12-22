namespace OpenSosaria.Core;

/// <summary>Typed words, amounts and one-letter choices. See docs/re/ultima3/world-turns.md, "Typed input".</summary>
public sealed partial class Ultima3Session
{
    private const ushort Enter = 0x1C0D, Backspace = 0x0E08, ControlBackspace = 0x0E7F;
    private const string ItemQuit = "Q\u001b";

    /// <summary>Erases the last character. The host moves back one place and blanks it.</summary>
    private const string Erase = "\b";

    /// <summary>One entry of a choice: its letter and the name shown for it.</summary>
    private readonly record struct Option(char Letter, string Label);

    private async Task<string> ReadLine(int length, Ultima3Input input = Ultima3Input.Text)
    {
        var typed = new System.Text.StringBuilder();
        while (true)
        {
            var key = await ReadKey(input);
            if (key is Backspace or ControlBackspace or Left)
            {
                if (typed.Length > 0)
                {
                    typed.Length--;
                    Write(Erase);
                    continue;
                }
            }
            else if (key == Enter)
                return typed.ToString();
            else if ((byte)key is >= 0x20 and < 0x80 && typed.Length < length)
            {
                typed.Append((char)(byte)key);
                Write(((char)(byte)key).ToString());
                continue;
            }
            Sound(Refused);
        }
    }

    /// <summary>
    /// A number of up to four digits, read twice over: as packed decimal and as a value. Letters A to F are taken as
    /// digits too, and leave no value. Reading stops at anything else; without one digit the entry is refused.
    /// </summary>
    private async Task<(ushort Packed, int? Value)> ReadNumber(int length)
    {
        while (true)
        {
            Report(new Ultima3BlankEvent(length));
            var typed = await ReadLine(length, Ultima3Input.Number);
            if (ParseNumber(typed) is { } number)
                return number;
            Sound(Refused);
            Write(string.Concat(Enumerable.Repeat(Erase, typed.Length)));
        }
    }

    internal static (ushort Packed, int? Value)? ParseNumber(string typed)
    {
        var digits = typed.TrimStart(' ').TakeWhile(char.IsAsciiHexDigit).Select(digit => Convert.ToInt32(digit.ToString(), 16)).ToArray();
        if (digits.Length == 0)
            return null;
        ushort packed = 0;
        int? value = 0;
        foreach (var digit in digits)
        {
            packed = (ushort)(packed << 4 | digit);
            value = digit > 9 ? null : value * 10 + digit;
        }
        return (packed, value);
    }

    /// <summary>A two-digit count. Null when letters were typed.</summary>
    private async Task<byte?> ReadCount()
    {
        var (packed, value) = await ReadNumber(2);
        return value is null ? null : (byte)packed;
    }

    /// <summary>A four-digit sum. An entry with letters is refused like an empty one.</summary>
    private async Task<ushort> ReadSum()
    {
        while (true)
        {
            Report(new Ultima3BlankEvent(4));
            var typed = await ReadLine(4, Ultima3Input.Number);
            if (ParseNumber(typed) is (var packed, not null))
                return packed;
            Sound(Refused);
            Write(string.Concat(Enumerable.Repeat(Erase, typed.Length)));
        }
    }

    /// <summary>One letter from a list. Its name is shown and must be confirmed with Enter; Left or Backspace takes it back.</summary>
    private async Task<char> ReadChoice(params Option[] options)
    {
        var keys = string.Concat(options.Select(option => option.Letter));
        while (true)
        {
            var letter = (char)(byte)UpperCase(await ReadKey(Ultima3Input.Choice, keys));
            var index = letter == '\0' ? -1 : Array.FindIndex(options, option => option.Letter == letter);
            if (index < 0)
            {
                Sound(Refused);
                continue;
            }
            var label = options[index].Label;
            Write(label);
            while (true)
            {
                var key = await ReadKey(Ultima3Input.Confirm);
                if (key == Enter)
                    return letter;
                if (key is Left or Backspace)
                    break;
                Sound(Refused);
            }
            Write(string.Concat(Enumerable.Repeat(Erase, label.Length)));
            Report(new Ultima3BlankEvent(label.Length));
        }
    }

    /// <summary>Two letters and Escape that all leave a choice.</summary>
    private static bool IsQuit(char letter) => ItemQuit.Contains(letter);

    private Option[] WithQuit(params Option[] options) =>
        [.. options, new('Q', text["choice-quit"]), new((char)27, text["choice-quit"])];

    private async Task<bool> ReadYesNo()
    {
        var no = text["choice-no"];
        var letter = await ReadChoice(new('Y', text["choice-yes"]), new('N', no), new('Q', no), new((char)27, no));
        Write("\n");
        return letter == 'Y';
    }

    /// <summary>Waits at the end of a line of a long list. False when Escape ends the list.</summary>
    private async Task<bool> ReadMore()
    {
        while (true)
            switch (await ReadKey(Ultima3Input.More, showsPointer: false))
            {
                case Enter or Down or IdleKey:
                    return true;
                case Escape:
                    Write("\n");
                    return false;
            }
    }

    private async Task<Ultima3Character?> ReadMember() =>
        await ReadPlayer() is > 0 and var player ? Party.Members[player - 1] : null;

    private int IndexOf(Ultima3Character member)
    {
        for (var i = 0; i < Party.Members.Count; i++)
            if (ReferenceEquals(Party.Members[i], member))
                return i;
        throw new ArgumentException("Not in the party.", nameof(member));
    }

    /// <summary>Two digits as the program prints a packed decimal byte.</summary>
    private static string Digits(byte value) => value.ToString("X2");
    private static string Digits(ushort value) => value.ToString("X4");
}
