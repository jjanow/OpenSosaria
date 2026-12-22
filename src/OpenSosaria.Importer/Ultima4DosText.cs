using System.Text;

namespace OpenSosaria.Importer;

/// <summary>
/// Names the strings of AVATAR.EXE that the module keeps. Each list is in its own file, Ultima4DosText.*.cs, and is
/// added to <see cref="All"/>. An address is an offset in the data segment of the expanded program.
/// </summary>
internal static partial class Ultima4DosText
{
    /// <summary>Where the data segment starts in the expanded AVATAR.EXE.</summary>
    internal const int DataStart = 0xF0D0;

    internal static (string Name, int Address)[] All => [.. Shared, .. World, .. Battle, .. Client];

    private static readonly (string Name, int Address)[] Shared =
    [
        ("lost-eighth", 0x04D0), ("status-ship", 0x04EF), ("status-gold", 0x04F5), ("member-one", 0x0647),
        ("north", 0x064A), ("south", 0x0650), ("east", 0x0656), ("west", 0x065B),
        ("pass", 0x04CA), ("bad-command", 0x0683), ("asleep", 0x0691), ("starving", 0x0698), ("wind", 0x164E),
        ("frame-direction-0", 0x1647), ("frame-direction-1", 0x1632), ("frame-direction-2", 0x1640), ("frame-direction-3", 0x1639)
    ];

    internal static Dictionary<string, string> Read(ReadOnlySpan<byte> data, IEnumerable<(string Name, int Address)> strings)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, address) in strings)
        {
            var length = address < 0 || address >= data.Length ? -1 : data[address..].IndexOf((byte)0);
            if (length < 0)
                throw new InvalidDataException($"No text '{name}' at {address:X4}.");
            if (!result.TryAdd(name, Encoding.Latin1.GetString(data.Slice(address, length))))
                throw new InvalidDataException($"The text name '{name}' is used twice.");
        }
        return result;
    }
}

/// <summary>Names the rule tables of AVATAR.EXE that the module keeps, in the same way.</summary>
internal static partial class Ultima4DosTables
{
    internal static (string Name, int Address, int Length)[] All => [.. SharedTables, .. World, .. Battle, .. Client];

    private static readonly (string Name, int Address, int Length)[] SharedTables =
        [("moon-gate-x", 0x0814, 8), ("moon-gate-y", 0x081C, 8)];

    internal static Dictionary<string, byte[]> Read(ReadOnlySpan<byte> data,
        IEnumerable<(string Name, int Address, int Length)> tables)
    {
        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (name, address, length) in tables)
        {
            if (address < 0 || length <= 0 || address + length > data.Length)
                throw new InvalidDataException($"No table '{name}' at {address:X4}.");
            if (!result.TryAdd(name, data.Slice(address, length).ToArray()))
                throw new InvalidDataException($"The table name '{name}' is used twice.");
        }
        return result;
    }
}
