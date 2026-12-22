namespace OpenSosaria.Importer;

/// <summary>The strings that only the screen uses.</summary>
internal static partial class Ultima4DosText
{
    internal static readonly (string Name, int Address)[] Client = [("no-party", 0x30F0)];
}

/// <summary>The tables that only the screen uses.</summary>
internal static partial class Ultima4DosTables
{
    internal static readonly (string Name, int Address, int Length)[] Client = [("peer-kinds", 0x2F72, 128)];
}
