using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

/// <summary>One caption placed in a 40 by 25 text cell grid, with its EGA colour index.</summary>
public sealed record Ultima1DosTitleLine(int Column, int Row, int Color, string Text);

/// <summary>The caption lines of each title panel drawn by the DOS title program.</summary>
public sealed record Ultima1DosTitlePanels(Ultima1DosTitleLine[] Publisher, Ultima1DosTitleLine[] Release,
    Ultima1DosTitleLine[] Original, Ultima1DosTitleLine[] Transition, int DissolveTaps, int[] CastlePalette);

/// <summary>The DOS publisher logo, castle pennants and caption panels imported from the title program.</summary>
public sealed record Ultima1DosTitle(Ultima1IndexedArt Logo, Ultima1IndexedArt Pennants, Ultima1DosTitlePanels Panels)
{
    public const string LogoKey = "image/dos/title-logo";
    public const string PennantsKey = "image/dos/title-pennants";
    public const string PanelsKey = "text/dos/title-panels";
    public const int LogoWidth = 276;
    public const int LogoHeight = 64;
    public const int LogoX = 20;
    public const int LogoY = 20;
    public const int LogoColor = 9;
    public const int PennantSize = 7;
    public const int PennantFrames = 3;
    public const int PennantY = 55;
    public const int PennantColor = 10;
    public const int PennantBackground = 11;
    public static readonly int[] PennantX = [123, 196];

    /// <summary>Column of the stored logo that the transition redraw skips (the seam between the two tables).</summary>
    public const int TransitionSkippedColumn = 198;

    /// <summary>The single pixel the dissolve plots after its last step, relative to the screen.</summary>
    public static readonly (int X, int Y) DissolveFinalPixel = (89, 51);

    public const int DissolveColumns = 69;
    public const int DissolveRows = 31;
    public const int DissolveCells = DissolveColumns * DissolveRows;
    public const int DissolveRepeats = 4;

    /// <summary>The EGA colour shown for a castle-screen index while the castle palette is loaded. In the
    /// 200-line mode the adapter reads bits 0-2 of a palette register as blue, green and red and bit 4 as
    /// intensity.</summary>
    public int CastleColor(int index)
    {
        var register = Panels.CastlePalette[index];
        return (register & 7) | ((register & 0x10) != 0 ? 8 : 0);
    }

    /// <summary>Whether the stored logo pixel at (column, row) is lit.</summary>
    public bool LogoPixel(int column, int row) => Logo.Pixels.Span[row * LogoWidth + column] != 0;

    /// <summary>The cell numbers in the order the dissolve draws them; each step of the
    /// shift register is one entry, with -1 for register values that draw nothing.</summary>
    public int[] DissolveSteps()
    {
        var bits = 0;
        for (var value = DissolveCells - 1; value != 0; value >>= 1)
            bits++;
        var period = (1 << bits) - 1;
        var steps = new int[period];
        var register = 1;
        for (var i = 0; i < period; i++)
        {
            steps[i] = register < DissolveCells ? register : -1;
            register = (register & 1) != 0 ? (register >> 1) ^ Panels.DissolveTaps : register >> 1;
        }
        if (register != 1)
            throw new InvalidDataException("The title dissolve taps do not give a full-period register.");
        return steps;
    }

    /// <summary>The screen pixels lit by one dissolve cell, in stored-logo coordinates.</summary>
    public IEnumerable<(int Column, int Row)> DissolveCellPixels(int cell)
    {
        var (row, column) = (cell / DissolveColumns, cell % DissolveColumns);
        for (var repeat = 0; repeat < DissolveRepeats; repeat++)
        {
            var x = column + repeat * DissolveColumns;
            if (LogoPixel(x, row))
                yield return (x, row);
            if (LogoPixel(x, row + DissolveRows))
                yield return (x, row + DissolveRows);
        }
    }

    internal static Ultima1DosTitle? Load(ModuleResources resources, Func<string, int, int, int, Ultima1IndexedArt> readMask)
    {
        if (!resources.Contains(LogoKey) || !resources.Contains(PennantsKey) || !resources.Contains(PanelsKey))
            return null;
        return new(readMask(LogoKey, LogoWidth, LogoHeight, 1), readMask(PennantsKey, PennantSize, PennantSize, PennantFrames),
            resources.Read(PanelsKey, ReadPanels));
    }

    internal static Ultima1DosTitlePanels ReadPanels(JsonElement table)
    {
        ValidateFields(table, "title panels", "publisher", "release", "original", "transition", "dissolveTaps",
            "castlePalette");
        if (!RequiredProperty(table, "dissolveTaps", JsonValueKind.Number).TryGetInt32(out var taps) || taps <= 0)
            throw new InvalidDataException("Title dissolve taps must be a positive integer.");
        var palette = RequiredProperty(table, "castlePalette", JsonValueKind.Array).EnumerateArray()
            .Select(entry => entry.TryGetInt32(out var value) && value is >= 0 and <= 63
                ? value : throw new InvalidDataException("Castle palette registers must be from 0 through 63."))
            .ToArray();
        if (palette.Length != 16)
            throw new InvalidDataException("The castle palette must have 16 registers.");
        return new(Lines("publisher"), Lines("release"), Lines("original"), Lines("transition"), taps, palette);

        Ultima1DosTitleLine[] Lines(string name) => RequiredProperty(table, name, JsonValueKind.Array).EnumerateArray()
            .Select(line =>
            {
                ValidateFields(line, "title line", "column", "row", "color", "text");
                var column = Number(line, "column", 39);
                var row = Number(line, "row", 24);
                var color = Number(line, "color", 15);
                var text = ReadString(line, "text");
                if (column + text.Length > 40)
                    throw new InvalidDataException("A title line runs past the 40-column text grid.");
                return new Ultima1DosTitleLine(column, row, color, text);
            }).ToArray();

        static int Number(JsonElement line, string name, int maximum) =>
            RequiredProperty(line, name, JsonValueKind.Number).TryGetInt32(out var value) && value >= 0 && value <= maximum
                ? value : throw new InvalidDataException($"Title line '{name}' is out of range.");
    }
}
