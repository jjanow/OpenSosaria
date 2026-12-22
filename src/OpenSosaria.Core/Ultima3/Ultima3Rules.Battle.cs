namespace OpenSosaria.Core;

/// <summary>The rule tables of combat and the ending.</summary>
public sealed partial class Ultima3Rules
{
    /// <summary>One entry for each creature tile, by its low four bits.</summary>
    internal const int FoeKinds = 16;
    internal ReadOnlySpan<byte> FoeStrength => Table("foe-strength");
    /// <summary>Packed decimal experience for each creature killed.</summary>
    internal ReadOnlySpan<byte> FoeExperience => Table("foe-experience");
    /// <summary>The combat tile of each profession, in the order of <see cref="FigureProfessions"/>.</summary>
    internal ReadOnlySpan<byte> FigureTiles => Table("figure-tiles");
    internal ReadOnlySpan<byte> FigureProfessions => Table("figure-professions");
    /// <summary>The CGA patterns, as words, that the view is combined with as the castle falls.</summary>
    internal ReadOnlySpan<byte> EndingPatterns => Table("ending-patterns");
}
