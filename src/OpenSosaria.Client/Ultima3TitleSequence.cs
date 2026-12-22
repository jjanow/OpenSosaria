using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>What the title has just done: how long until the next change, and what the speaker plays meanwhile.</summary>
internal readonly record struct Ultima3TitleStep(long Clocks, int[]? Sound = null, Ultima3AmigaNoise? Noise = null, int? Effect = null);

/// <summary>A title that plays step by step on the screen, or appears finished.</summary>
internal interface IUltima3Title
{
    IEnumerable<Ultima3TitleStep> Play();
    void Finish();
}

/// <summary>
/// The title of ULTIMA.COM, drawn step by step on the screen. A key skips what is left of each part, though the name
/// and the copyright line still appear at once. See docs/re/ultima3/title.md.
/// </summary>
internal sealed class Ultima3TitleSequence(Ultima3Screen screen, Ultima3TitleArt art, Func<bool> keyPending, Func<byte> random) : IUltima3Title
{
    /// <summary>65,536 turns of a loop instruction on the 4.77 MHz PC with memory refresh.</summary>
    private const long WaitUnit = 1_179_732;
    private const int LoopClocks = 18;
    // The dissolve's measured cost: every word, a word that is copied, and each row.
    private const int WordClocks = 215, CopyClocks = 36, RowClocks = 291, PlainRowClocks = 3426;
    private const int PointClocks = 720 + 0x9FF * LoopClocks, WalkClocks = 9574 + 0x9000 * LoopClocks;
    private const int PixelsPerWord = 8;
    private const byte White = 3;
    // Measures of the picture, in bytes of four pixels across and rows down.
    private const int NameColumn = 7, NameWidth = 66, ExodusRow = 8, ExodusRows = 77, UltimaRow = 85, UltimaRows = 43;
    private const int WalkLeft = 0x14, WalkRow = 168, WalkRows = 16, WalkWidth = 92, WalkPitch = 2;
    private const int BattleColumn = 29, BattleSource = 152;
    private byte low = art.DissolveSeed[0], high = art.DissolveSeed[1];

    public IEnumerable<Ultima3TitleStep> Play()
    {
        screen.Copy(art.Blank);
        foreach (var step in Dissolve(ExodusRow, ExodusRows))
            yield return step;
        yield return Wait(2);
        foreach (var step in Dissolve(UltimaRow, UltimaRows))
            yield return step;
        yield return Wait(5);
        if (!keyPending())
            yield return Copy(17, 8, 132, 132, 9);
        yield return Wait(3);
        foreach (var step in Sign())
            yield return step;
        yield return Wait(2);
        yield return Copy(5, 64, 146, 146, 5);
        yield return Wait(6);
        foreach (var step in Walk())
            yield return step;
        yield return Wait(4);
        if (!keyPending())
            yield return Copy(BattleColumn, 22, WalkRow, WalkRow, WalkRows);
        if (!keyPending())
        {
            const int toggles = 0x400;
            var noise = Ultima3Speaker.TitleNoise(toggles, random);
            yield return new(noise.Sum(period => (long)period), noise);
        }
        if (!keyPending())
            yield return Copy(BattleColumn, 24, BattleSource, WalkRow, WalkRows);
        yield return Wait(5);
    }

    /// <summary>The finished picture, as the party program finds it when no key was pressed.</summary>
    public void Finish()
    {
        foreach (var _ in new Ultima3TitleSequence(screen, art, () => false, () => 0).Play()) { }
    }

    private Ultima3TitleStep Wait(int units) => new(keyPending() ? 0 : units * WaitUnit);

    private Ultima3TitleStep Copy(int column, int width, int source, int target, int rows)
    {
        screen.Copy(art.Exodus, column, width, source, target, rows);
        return new(rows * PlainRowClocks * width / NameWidth);
    }

    /// <summary>
    /// Sixty-four passes that copy more and more words and black out the others, then a plain copy. The speaker
    /// changes level at each word copied.
    /// </summary>
    private IEnumerable<Ultima3TitleStep> Dissolve(int row, int rows)
    {
        for (var pass = 0; pass < 64 && !keyPending(); pass++)
            yield return DissolvePass(row, rows, (byte)(pass * 4 & 0xF8));
        yield return Copy(NameColumn, NameWidth, row, row, rows);
    }

    private Ultima3TitleStep DissolvePass(int top, int rows, byte threshold)
    {
        const int words = NameWidth / 2;
        var sound = new List<int> { 0 };
        for (var row = top; row < top + rows; row++)
        {
            for (var word = 0; word < words; word++)
            {
                var left = NameColumn * 4 + word * PixelsPerWord;
                low += 0x1D;
                (low, high) = ((byte)(low + high), low);
                sound[^1] += WordClocks;
                if (low > threshold)
                {
                    screen.Clear(left, row, PixelsPerWord, 1);
                    continue;
                }
                screen.Copy(art.Exodus, left / 4, PixelsPerWord / 4, row, row, 1);
                sound.Add(CopyClocks);
            }
            sound[^1] += RowClocks;
        }
        // The copying ends with the line at either level. The next pass goes on from it, here from low.
        return new(sound.Sum(period => (long)period), [.. sound]);
    }

    /// <summary>The signature, written as a pen would. Each point is two pixels wide.</summary>
    private IEnumerable<Ultima3TitleStep> Sign()
    {
        const int left = 0x14, bottom = 0xC0;
        for (var at = 0; at + 1 < art.Signature.Length && art.Signature[at] != 0 && !keyPending(); at += 2)
        {
            var (x, y) = (left + art.Signature[at], bottom - art.Signature[at + 1]);
            screen.Set(x, y, White);
            screen.Set(x + 1, y, White);
            yield return new(PointClocks);
        }
    }

    /// <summary>The figures walk out, turn back and come on again, as four tables of three legs say.</summary>
    private IEnumerable<Ultima3TitleStep> Walk()
    {
        const int legs = 3, start = 0x2A;
        var steps = art.WalkSteps;
        byte position = start;
        for (var leg = legs - 1; leg >= 0; leg--)
            do
            {
                if (keyPending())
                    yield break;
                var pose = steps[3 * legs + leg];
                do
                {
                    DrawFigures(position, pose);
                    yield return new(WalkClocks);
                    pose += steps[leg];
                }
                while (pose != steps[legs + leg]);
                position += steps[leg];
            }
            while (position != steps[2 * legs + leg]);
    }

    private void DrawFigures(byte position, byte pose)
    {
        const int frameLength = WalkWidth * WalkRows, offsets = 4;
        var x = position * WalkPitch + WalkLeft;
        var left = x / 4 * 4;
        // A byte of black on each side wipes the last frame's edges.
        screen.Clear(left - 4, WalkRow, WalkWidth + 8, WalkRows);
        screen.Place(art.Figures.AsSpan((pose * offsets + x % 4) * frameLength, frameLength), WalkWidth, left, WalkRow);
    }
}

/// <summary>The files and tables the title draws from.</summary>
internal sealed record Ultima3TitleArt(byte[] Blank, byte[] Exodus, byte[] Figures, byte[] Signature, byte[] DissolveSeed,
    byte[] WalkSteps)
{
    internal static Ultima3TitleArt Load(Ultima3DosModule module) => new(module.Picture("BLANK.IBM"),
        module.Picture("EXOD.IBM"), module.WalkFrames(), module.Signature(), module.TitleTable("dissolve-seed"),
        module.TitleTable("walk-steps"));
}
