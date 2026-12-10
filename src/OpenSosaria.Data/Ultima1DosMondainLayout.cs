using System.Buffers.Binary;
using OpenSosaria.Core;
using static OpenSosaria.Data.Ultima1ModuleRules;

namespace OpenSosaria.Data;

internal static class Ultima1DosMondainLayout
{
    private const int DataOffset = 0x5970;
    private const int PlayerPosition = 0x0126;
    private const int MondainPosition = 0x012a;
    private const int MondainHitPoints = 0x012e;
    private const int GraphicsLengthSuffix = 0x018b;
    private const int GraphicsLengthSuffixSize = 5;
    private const int Chamber = 0x0194;
    private const int WeaponRanges = 0x0cd2;
    private const int AttackNames = 0x0df8;
    private const int Directions = 0x1dc8;
    private const int TextEnd = 0x1dd2;

    private static readonly int[] TextOffsets =
    [
        0x24c, 0x251, 0x256, 0x25d, 0x260, 0x264, 0x26d, 0x276, 0x27f, 0x287,
        0x295, 0x29d, 0x2aa, 0x2ac, 0x2c2, 0x305, 0x30d, 0x313, 0x32e, 0x338,
        0x34d, 0x352, 0x368, 0x3fe, 0x405, 0x40b, 0x412, 0x418, 0x423, 0x42a,
        0x430, 0x447, 0x45e, 0x475, 0x48d, 0x49c, 0x4a4, 0x4aa, 0x4fa, 0x570,
        0x576, 0x58b, 0x59a, 0x5a9, 0x5b7, 0x5d0, 0x5df, 0x5fc, 0x60d, 0x8c3,
        0x8e0, 0xa82
    ];

    internal static (ChamberTables Tables, ChamberText Text) Decode(ReadOnlySpan<byte> loadImage)
    {
        var data = loadImage.Slice(DataOffset, TextEnd).ToArray();

        const int cellCount = Ultima1MondainRules.Width * Ultima1MondainRules.Height;
        var cells = data.AsSpan(Chamber, cellCount).ToArray();
        var arrival = ReadPosition(PlayerPosition);
        var mondain = ReadPosition(MondainPosition);
        var ranges = Enumerable.Range(0, Ultima1DosSave.WeaponCount)
            .Select(index => ReadWord(WeaponRanges + index * sizeof(ushort))).ToArray();

        Ultima1MondainLine[][] panels =
        [
            Lines((5, 3, 0x61a), (5, 4, 0x638), (12, 6, 0x657), (4, 9, 0x668), (5, 11, 0x68a),
                (11, 12, 0x6a9), (4, 14, 0x6bd), (6, 15, 0x6de), (6, 16, 0x6fb)),
            Lines((4, 4, 0x717), (4, 5, 0x738), (4, 6, 0x759), (16, 7, 0x777), (4, 9, 0x780),
                (12, 10, 0x7a1), (4, 12, 0x7b3), (8, 13, 0x7d5), (9, 14, 0x7ef)),
            Lines((4, 8, 0x806), (4, 9, 0x828), (12, 10, 0x849)),
            Lines((11, 6, 0x85b), (9, 7, 0x86e), (4, 8, 0x884), (9, 13, 0x8a4))
        ];
        var tables = new ChamberTables(cells, data.AsSpan(GraphicsLengthSuffix, GraphicsLengthSuffixSize).ToArray(),
            arrival, mondain, (short)ReadWord(MondainHitPoints), ranges);
        var text = new ChamberText(
            Enum.GetValues<Ultima1MondainText>().ToDictionary(id => id, id => ReadString(TextOffsets[(int)id])),
            ReadNames(AttackNames, Ultima1DosSave.WeaponCount), ReadNames(Directions, 5),
            panels, Lines((5, 6, 0x509), (5, 7, 0x527), (5, 12, 0x541)),
            Strings(0x3cf, 0x3db, 0x3f9), Strings(0x37a, 0x396, 0x3b4))
        {
            KillStrengthened = Strings(0x2c8, 0x2db, 0x2ef)
        };
        return (tables, text);

        ushort ReadWord(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset));

        Point ReadPosition(int offset)
        {
            var x = ReadWord(offset);
            var y = ReadWord(offset + sizeof(ushort));
            if (x >= Ultima1MondainRules.Width || y >= Ultima1MondainRules.Height)
                throw new InvalidDataException("An initial Ultima I chamber position is outside the map.");
            return new(x, y);
        }

        string ReadString(int offset)
        {
            if (offset >= data.Length)
                throw new InvalidDataException("An Ultima I chamber string points outside its data table.");
            var bytes = data.AsSpan(offset);
            var length = bytes.IndexOf((byte)0);
            if (length < 0)
                throw new InvalidDataException("An Ultima I chamber string has no terminator.");
            return Ultima1CharacterCreation.NameEncoding.GetString(bytes[..length]);
        }

        string[] ReadNames(int offset, int count) => Enumerable.Range(0, count)
            .Select(index => ReadString(ReadWord(offset + index * sizeof(ushort)))).ToArray();

        string[] Strings(params int[] offsets) => Array.ConvertAll(offsets, ReadString);

        Ultima1MondainLine[] Lines(params (int X, int Y, int Text)[] entries) =>
            Array.ConvertAll(entries, entry => new Ultima1MondainLine(entry.X, entry.Y, ReadString(entry.Text)));
    }
}

/// <summary>An inclusive rectangle in the DOS 320 by 200 screen's pixels.</summary>
public readonly record struct Ultima1DosScreenRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left + 1;
    public int Height => Bottom - Top + 1;
}

/// <summary>A DOS text box drawn over the view: an area cleared to black and a one-pixel outline inside it.</summary>
public readonly record struct Ultima1DosTextBox(Ultima1DosScreenRect Cleared, Ultima1DosScreenRect Outline);

/// <summary>
/// How MONDAIN.EXE boxes its narrative text over the map (load offsets). Text uses the 40 by 25 cells of the
/// adapter's 8 by 8 font, so a line at column c and row r starts at pixel (8c, 8r).
/// </summary>
public static class Ultima1DosChamberScreen
{
    /// <summary>The four time-machine panels (047d clears, 0423 outlines).</summary>
    public static readonly Ultima1DosTextBox PanelBox = new(new(22, 15, 300, 143), new(25, 18, 297, 140));
    /// <summary>The defeat and victory notices (0518 clears, 04be outlines).</summary>
    public static readonly Ultima1DosTextBox NoticeBox = new(new(31, 23, 287, 127), new(34, 26, 284, 124));
    public const int CellSize = 8;
    /// <summary>Colour word 2042, which the video setup (3f58) sets to 1 on EGA and Tandy: the box outline.</summary>
    public const int OutlineColor = 1;
    /// <summary>Colour word 2046, set to 11 on EGA and Tandy: every narrative line and the restart line.</summary>
    public const int TextColor = Ultima1DosStatus.NormalColor;
    /// <summary>The craft panel's gem marks (1b9b), the adapter's diamond (character 4), sit on this text row.</summary>
    public const int GemRow = 7;
    public const int FirstGemColumn = 12;
    public const int GemColumnStep = 5;
    /// <summary>Red, green, blue and white gems in EGA and Tandy colours.</summary>
    public static readonly int[] GemColors = [12, 10, 9, 15];

    public static int GemColumn(int gem) => FirstGemColumn + gem * GemColumnStep;
}
