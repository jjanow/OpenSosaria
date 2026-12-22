namespace OpenSosaria.Core;

/// <summary>The program's own strings, imported from the player's files and looked up by a name we give them.</summary>
public sealed class Ultima4Text(IReadOnlyDictionary<string, string> strings)
{
    public string this[string name] => strings.TryGetValue(name, out var value) ? value :
        throw new InvalidDataException($"The module has no Ultima IV text '{name}'.");

    /// <summary>An entry of a list, named "name-0" and on.</summary>
    public string this[string list, int index] => this[$"{list}-{index}"];
}

/// <summary>
/// The program's own rule tables, imported from the player's files and looked up by a name we give them. Named
/// properties for each topic are in Ultima4Rules.*.cs.
/// </summary>
public sealed partial class Ultima4Rules(IReadOnlyDictionary<string, byte[]> tables)
{
    private ReadOnlySpan<byte> Table(string name) => tables.TryGetValue(name, out var value) ? value :
        throw new InvalidDataException($"The module has no Ultima IV table '{name}'.");

    private ushort Word(string name, int index)
    {
        var table = Table(name);
        return (ushort)(table[index * 2] | table[index * 2 + 1] << 8);
    }
}

/// <summary>The files a session reads and writes, by their DOS names.</summary>
public interface IUltima4Files
{
    byte[] Read(string name);
    void Write(string name, ReadOnlySpan<byte> content);
}
