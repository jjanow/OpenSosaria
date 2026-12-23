namespace OpenSosaria.Core;

/// <summary>Tables of the title, the story and the making of a character.</summary>
public sealed partial class Ultima5Rules
{
    /// <summary>The widths and heights in pixels of the seven lines of the opening logo (5306, 5314).</summary>
    internal ushort LogoWidth(int line) => Word("logo-widths", line);
    internal ushort LogoHeight(int line) => Word("logo-heights", line);

    /// <summary>The width of each letter of the book's hand, by its character code (50ca).</summary>
    internal ReadOnlySpan<byte> LetterWidths => Table("letter-widths");

    /// <summary>What the story's page shows and where, one entry a page.</summary>
    internal Ultima5StoryPage StoryPage(int page) => new(
        Table("story-lefts")[page * 2], Table("story-lefts")[page * 2 + 1], Word("story-rights", page * 2), Word("story-rights", page * 2 + 1),
        Table("story-tops")[page], Table("story-bottoms")[page], Table("story-pen-x")[page], Table("story-pen-y")[page],
        Table("story-files")[page], Table("story-parts")[page], Table("story-x")[page], Table("story-y")[page], Table("story-kinds")[page],
        Word("story-offsets", page));

    /// <summary>What a virtue adds to intelligence, dexterity and strength (5164, 516c, 5174).</summary>
    internal ReadOnlySpan<byte> VirtueIntelligence => Table("virtue-intelligence");
    internal ReadOnlySpan<byte> VirtueDexterity => Table("virtue-dexterity");
    internal ReadOnlySpan<byte> VirtueStrength => Table("virtue-strength");
    /// <summary>Where the question between two virtues lies in QUESTION.DAT (517c).</summary>
    internal ushort QuestionOffset(int first, int second) => Word("question-offsets", first * 8 + second);
    /// <summary>The place of a virtue's picture on its card (51fc, 5204).</summary>
    internal ReadOnlySpan<byte> CardX => Table("card-x");
    internal ReadOnlySpan<byte> CardY => Table("card-y");

    /// <summary>Where a figure of the show goes for a direction (24d6, 24de), as signed words.</summary>
    internal (int X, int Y) ShowStep(int direction) => ((short)Word("show-step-x", direction), (short)Word("show-step-y", direction));
}

/// <param name="Left">The left edge of the text, and the one it has between the rows of <paramref name="Top"/> and <paramref name="Bottom"/>.</param>
internal readonly record struct Ultima5StoryPage(int Left, int InnerLeft, int Right, int InnerRight, int Top, int Bottom, int PenX, int PenY,
    int File, int Part, int X, int Y, int Kind, int Offset);
