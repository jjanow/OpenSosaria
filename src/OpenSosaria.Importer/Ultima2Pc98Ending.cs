using System.Text;
using OpenSosaria.Data;

namespace OpenSosaria.Importer;

internal static class Ultima2Pc98Ending
{
    private const int DataOffset = 0x5F00;
    private const int CollapseMessageOffset = 0xF6BC;
    private const int ContinuePromptOffset = 0xEB24;
    private const int LongestText = 64;
    private const int MinaxSightOffset = 0xEBFD;
    private const int LongestMinaxSight = 128;

    // The program positions captions by text cell: full rows start at double-width column 23, and the pages it
    // positions with its half-cell routine start one single-width cell to the left.
    private const int Column = 368;
    private const int HalfCell = 360;

    // The fourth and fifth pictures appear without a text clear, so the preceding captions stay on the screen.
    private static readonly (int Y, int Offset)[] PeaceCaptions =
        [(80,0x21E), (96,0x237), (112,0x248), (128,0x265), (144,0x27A), (160,0x28D), (176,0x29E)];
    private static readonly (int Y, int Offset)[] WarningCaptions =
        [.. PeaceCaptions, (208,0x2BE), (224,0x2C7), (240,0x2E0), (256,0x2FF), (272,0x316), (288,0x333)];
    private static readonly (int Y, int Offset)[] TrademarkCaptions =
        [(128,0x4CC), (144,0x4D7), (160,0x4E7), (192,0x4F7), (208,0x500)];

    private static readonly (int Picture, int X, (int Y, int Offset)[] Captions)[] Scenes =
    [
        (0, Column, [(80,0x4B), (96,0x6A), (112,0x87), (128,0x9C), (144,0xB5), (160,0xC2), (176,0xD5), (192,0xE2)]),
        (1, Column, [(80,0x102), (96,0x117), (112,0x136), (128,0x14D), (144,0x168), (160,0x17F), (176,0x192),
            (192,0x1A7), (208,0x1C0), (224,0x1CF), (240,0x1E7), (256,0x1F6)]),
        (2, Column, PeaceCaptions),
        (3, Column, WarningCaptions),
        (4, Column, WarningCaptions),
        (4, HalfCell, [(64,0x354), (96,0x360), (112,0x36C), (144,0x37B), (160,0x387), (192,0x398), (208,0x3A7), (224,0x3B6)]),
        (4, Column, [(96,0x3C4), (112,0x3D0), (144,0x3DF), (160,0x3E8), (192,0x3F8), (208,0x406)]),
        (4, HalfCell, [(80,0x415), (112,0x426), (144,0x434), (176,0x445), (208,0x451), (240,0x460), (272,0x46D), (304,0x475)]),
        (4, Column, [(112,0x481), (144,0x48E), (160,0x497), (208,0x4A6), (240,0x4B6), (256,0x4BF)]),
        (4, Column, TrademarkCaptions),
        (4, Column, [.. TrademarkCaptions, (304,0x50D)])
    ];

    internal static Ultima2Pc98EndingScene[] Decode(byte[] program)
    {
        if (program.Length != 33412 || program[0] != 'M' || program[1] != 'Z')
            throw new InvalidDataException("Unexpected Pony Canyon ending executable.");
        return Scenes.Select(scene => new Ultima2Pc98EndingScene(scene.Picture, scene.Captions.Select(caption =>
            new Ultima2Pc98EndingCaption(scene.X, caption.Y, ReadText(program, DataOffset + caption.Offset))).ToArray()))
            .ToArray();
    }

    /// <summary>The message window that <c>OUT.EXE</c> opens once Minax is dead, before the castle disappears.</summary>
    internal static Ultima2Pc98CollapseText DecodeCollapse(byte[] program) =>
        new(ReadText(program, CollapseMessageOffset), ReadText(program, ContinuePromptOffset));

    /// <summary>The box that opens when Minax attacks for the first time.</summary>
    internal static string DecodeMinaxSight(byte[] program) => ReadText(program, MinaxSightOffset, LongestMinaxSight);

    private static string ReadText(byte[] program, int offset, int longest = LongestText)
    {
        var encoding = CodePagesEncodingProvider.Instance.GetEncoding(932, EncoderFallback.ExceptionFallback,
            DecoderFallback.ExceptionFallback)!;
        var text = program.AsSpan(offset, longest);
        var end = text.IndexOf((byte)0);
        if (end <= 0)
            throw new InvalidDataException("Invalid PC-9801 ending text.");
        try
        {
            return encoding.GetString(text[..end]);
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException("Invalid PC-9801 ending text.", exception);
        }
    }
}
