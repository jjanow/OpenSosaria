using System.Text;

namespace OpenSosaria.Importer;

/// <summary>
/// Names the strings of EXODUS.COM that the module keeps. Each list is in its own file, Ultima3DosText.*.cs, and is
/// added to <see cref="All"/>. An address is where the string starts in memory (file offset plus 0x100).
/// </summary>
internal static partial class Ultima3DosText
{
    internal const int LoadAddress = 0x100;

    internal static (string Name, int Address)[] All => [.. HudText, .. World, .. Battle];

    /// <summary>Reads zero-terminated strings. Control characters are kept, since the font has pictures for some.</summary>
    internal static Dictionary<string, string> Read(byte[] program, IEnumerable<(string Name, int Address)> strings)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, address) in strings)
        {
            var start = address - LoadAddress;
            var length = start < 0 || start >= program.Length ? -1 : program.AsSpan(start).IndexOf((byte)0);
            if (length < 0)
                throw new InvalidDataException($"No text '{name}' at {address:X4}.");
            if (!result.TryAdd(name, Encoding.Latin1.GetString(program, start, length)))
                throw new InvalidDataException($"The text name '{name}' is used twice.");
        }
        return result;
    }
}

/// <summary>Names the rule tables of EXODUS.COM that the module keeps, in the same way.</summary>
internal static partial class Ultima3DosTables
{
    internal static (string Name, int Address, int Length)[] All => [.. World, .. Battle];

    internal static Dictionary<string, byte[]> Read(byte[] program,
        IEnumerable<(string Name, int Address, int Length)> tables)
    {
        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (name, address, length) in tables)
        {
            var start = address - Ultima3DosText.LoadAddress;
            if (start < 0 || length <= 0 || start + length > program.Length)
                throw new InvalidDataException($"No table '{name}' at {address:X4}.");
            if (!result.TryAdd(name, program.AsSpan(start, length).ToArray()))
                throw new InvalidDataException($"The table name '{name}' is used twice.");
        }
        return result;
    }
}
