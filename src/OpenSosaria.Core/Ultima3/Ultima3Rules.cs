namespace OpenSosaria.Core;

/// <summary>
/// The program's own rule tables, imported from the player's files and looked up by a name we give them. Named
/// properties for each topic are in Ultima3Rules.*.cs.
/// </summary>
public sealed partial class Ultima3Rules(IReadOnlyDictionary<string, byte[]> tables)
{
    private ReadOnlySpan<byte> Table(string name) => tables.TryGetValue(name, out var value) ? value :
        throw new InvalidDataException($"The module has no Ultima III table '{name}'.");
}
