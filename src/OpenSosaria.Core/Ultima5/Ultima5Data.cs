namespace OpenSosaria.Core;

/// <summary>The program's own strings, imported from the player's files and looked up by a name we give them.</summary>
public sealed class Ultima5Text(IReadOnlyDictionary<string, string> strings)
{
    public string this[string name] => strings.TryGetValue(name, out var value) ? value :
        throw new InvalidDataException($"The module has no Ultima V text '{name}'.");

    /// <summary>An entry of a list, named "name-0" and on.</summary>
    public string this[string list, int index] => this[$"{list}-{index}"];
}

/// <summary>
/// The program's own rule tables, imported from the player's files and looked up by a name we give them. Named
/// properties for each topic are in Ultima5Rules.*.cs.
/// </summary>
public sealed partial class Ultima5Rules(IReadOnlyDictionary<string, byte[]> tables)
{
    /// <summary>
    /// Leaves out the rules that were decided for the manual and against the program, and the corrections of the program's mistakes, so that a
    /// replay of the program can be compared. See docs/differences/ultima5.md and docs/re/ultima5/original-bugs.md.
    /// </summary>
    internal bool PlaysAsProgram { get; init; }

    /// <summary>
    /// Where the program's texts before the table of lit cells begin (8d00). At the edge of the world it takes them for light. Only a replay has them.
    /// </summary>
    internal const int TextsTakenForLightStart = 0x8D00;
    internal ReadOnlySpan<byte> TextsTakenForLight => tables.TryGetValue("texts-taken-for-light", out var texts) ? texts : [];

    private ReadOnlySpan<byte> Table(string name) => tables.TryGetValue(name, out var value) ? value :
        throw new InvalidDataException($"The module has no Ultima V table '{name}'.");

    private ushort Word(string name, int index)
    {
        var table = Table(name);
        return (ushort)(table[index * 2] | table[index * 2 + 1] << 8);
    }

    /// <summary>Where one of the texts that the program finds by a number of its own begins in its file.</summary>
    internal int FilePlace(string name) => Word("place-" + name, 0);
}

/// <summary>The files a session reads and writes, by their DOS names.</summary>
public interface IUltima5Files
{
    byte[] Read(string name);
    void Write(string name, ReadOnlySpan<byte> content);
}

/// <summary>The Origin DOS edition's generator of one word (routine 2092).</summary>
public sealed class Ultima5Random(ushort seed)
{
    private const ushort Added = 0x9248;
    internal ushort State { get; set; } = seed;

    /// <summary>A number from the lowest to the highest, both included.</summary>
    public int Next(int highest, int lowest = 0)
    {
        State = Stir(State);
        return (State & 0x7FFF) % (highest - lowest + 1) + lowest;
    }

    public static ushort Stir(ushort value)
    {
        value += Added;
        value = (ushort)(value >> 3 | value << 13);
        return (ushort)((value ^ Added) + 0x11);
    }
}
