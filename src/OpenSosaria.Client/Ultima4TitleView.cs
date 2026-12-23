using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Shows what the title session reports on the screen, as TITLE.EXE does. See docs/re/ultima4/title.md.</summary>
/// <param name="random">The generator of the flags.</param>
internal sealed class Ultima4TitleView(Ultima4Screen screen, Ultima4DosModule module, Func<byte> random)
{
    private const int ViewRow = 104, ViewWidth = 19;
    private readonly byte[] masks = module.TitleTables()["dissolve-masks"];
    private readonly Dictionary<string, byte[]> pictures = [];
    // The dissolve has a generator of its own, which starts from these.
    private byte dissolveLow = 0x35, dissolveHigh = 0x9B;

    /// <summary>For each byte of the last dissolve, whether it switched the speaker, or was empty.</summary>
    internal List<bool> Hiss { get; } = [];

    /// <summary>Shows an event. False for those that are not drawn.</summary>
    internal bool Show(Ultima4Event value)
    {
        switch (value)
        {
            case Ultima4TextEvent text:
                for (var i = 0; i < text.Text.Length; i++)
                    screen.Character(text.Row, text.Column + i, (byte)text.Text[i]);
                break;
            case Ultima4FlowTileEvent flow: screen.Flow(flow.Tile); break;
            case Ultima4FlickerTilesEvent: screen.Flicker(random); break;
            case Ultima4TitlePictureEvent picture: pictures[picture.File] = [.. screen.Picture(module, picture.File)]; break;
            case Ultima4TitleCopyEvent copy:
                screen.Copy(Picture(copy.File), copy.Width, copy.Rows, copy.FromColumn, copy.FromRow, copy.Column, copy.Row);
                break;
            case Ultima4TitleDissolveEvent copy: Dissolve(copy); break;
            case Ultima4TitlePointEvent point: screen.AddTitlePoint(point.Row, point.Column, point.Colour); break;
            case Ultima4TitleViewEvent { IntoPicture: { } file } view: screen.ViewInto(Picture(file), view.Tiles, ViewWidth, ViewRow); break;
            case Ultima4TitleViewEvent view: screen.View(view.Tiles, ViewWidth, ViewRow); break;
            case Ultima4TitleClearEvent clear:
                var edge = clear.InsideFrame ? Ultima4Screen.CellSize : 0;
                screen.Clear(edge, clear.FirstRow, Ultima4Screen.Width - 2 * edge, clear.EndRow - clear.FirstRow);
                break;
            default: return false;
        }
        return true;
    }

    /// <summary>The picture in memory, which the small view is drawn into.</summary>
    private byte[] Picture(string file) => pictures.TryGetValue(file, out var picture) ? picture :
        pictures[file] = [.. screen.Picture(module, file)];

    private void Dissolve(Ultima4TitleDissolveEvent copy)
    {
        const int step = 0x1D, maskCount = 8, cell = Ultima4Screen.CellSize;
        var size = screen.DissolveWidth;
        var columns = copy.Width * cell / size;
        var picture = Picture(copy.File);
        Hiss.Clear();
        for (var row = copy.Rows - 1; row >= 0; row--)
            for (var i = 0; i < columns; i++)
            {
                var x = (screen.DissolvesFromTheRight ? columns - 1 - i : i) * size;
                var from = picture.AsSpan((copy.FromRow + row) * Ultima4Screen.Width + copy.FromColumn * cell + x, size);
                if (from.IndexOfAnyExcept((byte)0) < 0)
                {
                    Hiss.Add(false);
                    continue;
                }
                var sum = dissolveLow + step;
                var carry = sum >> 8;
                (dissolveLow, dissolveHigh) = ((byte)(sum + dissolveHigh + carry), (byte)sum);
                Hiss.Add(dissolveLow + copy.Step >= 256);
                var mask = (copy.Step + dissolveLow % maskCount) * 2;
                screen.Masked(from, (ushort)(masks[mask] | masks[mask + 1] << 8), copy.Column * cell + x, copy.Row + row);
            }
    }
}
