namespace OpenSosaria.Importer;

internal static partial class Ultima3DosText
{
    /// <summary>The labels of the status boxes.</summary>
    private static readonly (string Name, int Address)[] HudText =
        [("status-magic", 0x6ADE), ("status-level", 0x6AE2), ("status-hit-points", 0x6AE6), ("status-food", 0x6AE9)];
}
