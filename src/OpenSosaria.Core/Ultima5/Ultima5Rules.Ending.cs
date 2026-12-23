namespace OpenSosaria.Core;

/// <summary>Tables of the shrines and the ending.</summary>
public sealed partial class Ultima5Rules
{
    /// <summary>Where the pattern for each number of urns begins (4b95) in the lists of their places (4b9e, 4bc2).</summary>
    internal ReadOnlySpan<byte> UrnPatterns => Table("urn-patterns");
    internal ReadOnlySpan<byte> UrnX => Table("urn-x");
    internal ReadOnlySpan<byte> UrnY => Table("urn-y");
    /// <summary>Which attributes grow at each shrine (4b7e, 4b86, 4b8e).</summary>
    internal ReadOnlySpan<byte> ShrineStrength => Table("shrine-strength");
    internal ReadOnlySpan<byte> ShrineDexterity => Table("shrine-dexterity");
    internal ReadOnlySpan<byte> ShrineIntelligence => Table("shrine-intelligence");
    internal const int ShrineTones = 7;
    /// <summary>The sweeps when a task begins, as step, start, count and what is added (4be6).</summary>
    internal (int Step, int Start, int Count, int Added) ShrineTone(int number) => (Word("shrine-tones", 3 * ShrineTones + number),
        Word("shrine-tones", 2 * ShrineTones + number), Word("shrine-tones", ShrineTones + number), Word("shrine-tones", number));

    /// <summary>Where each member stands before the king (3e5a, 3e60).</summary>
    internal ReadOnlySpan<byte> EndingColumns => Table("ending-columns");
    internal ReadOnlySpan<byte> EndingRows => Table("ending-rows");

    /// <summary>What a page of the ending shows and where (3da6 to 3e06), in the form of the story's pages.</summary>
    internal Ultima5StoryPage EndingPage(int page) => new(
        Table("ending-lefts")[page * 2], Table("ending-lefts")[page * 2 + 1], Word("ending-rights", page * 2), Word("ending-rights", page * 2 + 1),
        Table("ending-tops")[page], Table("ending-bottoms")[page], Table("ending-pen-x")[page], Table("ending-pen-y")[page],
        Table("ending-files")[page], Table("ending-parts")[page], Table("ending-x")[page], Table("ending-y")[page], Table("ending-kinds")[page],
        Word("ending-offsets", page));
}
