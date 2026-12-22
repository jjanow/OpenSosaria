namespace OpenSosaria.Core;

/// <summary>The tables of TITLE.EXE, imported from the player's files. See docs/re/ultima4/title.md.</summary>
public sealed class Ultima4TitleRules(IReadOnlyDictionary<string, byte[]> tables)
{
    internal ReadOnlySpan<byte> Table(string name) => tables.TryGetValue(name, out var value) ? value :
        throw new InvalidDataException($"The module has no Ultima IV title table '{name}'.");

    /// <summary>The number of the question that sets two virtues against each other. The first has the lower number.</summary>
    internal int Question(int first, int second) => Table("question-base")[first] + second - 1;

    /// <summary>What choosing a virtue adds to strength, dexterity and intelligence.</summary>
    internal (byte Strength, byte Dexterity, byte Intelligence) Gain(int virtue) =>
        (Table("strength")[virtue], Table("dexterity")[virtue], Table("intelligence")[virtue]);

    /// <summary>Where in Britannia the follower of a virtue starts.</summary>
    internal (byte X, byte Y) Start(int virtue) => (Table("start-x")[virtue], Table("start-y")[virtue]);

    /// <summary>The row of the abacus for the beads of an answer.</summary>
    internal int BeadRow(int answer) => Table("bead-rows")[answer * 2];
}
