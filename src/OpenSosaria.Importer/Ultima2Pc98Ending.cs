using System.Text;
using OpenSosaria.Data;

namespace OpenSosaria.Importer;

internal static class Ultima2Pc98Ending
{
    private const int DataOffset = 0x5F00;
    private static readonly (int Y, int Offset)[][] CaptionLocations =
    [
        [(80,0x4B), (96,0x6A), (112,0x87), (128,0x9C), (144,0xB5), (160,0xC2), (176,0xD5), (192,0xE2)],
        [(80,0x102), (96,0x117), (112,0x136), (128,0x14D), (144,0x168), (160,0x17F), (176,0x192),
            (192,0x1A7), (208,0x1C0), (224,0x1CF), (240,0x1E7), (256,0x1F6)],
        [(80,0x21E), (96,0x237), (112,0x248), (128,0x265), (144,0x27A), (160,0x28D), (176,0x29E)],
        [(208,0x2BE), (224,0x2C7), (240,0x2E0), (256,0x2FF), (272,0x316), (288,0x333)],
        [],
        [(56,0x354), (88,0x360), (104,0x36C), (136,0x37B), (152,0x387), (184,0x398), (200,0x3A7), (216,0x3B6)],
        [(96,0x3C4), (112,0x3D0), (144,0x3DF), (160,0x3E8), (192,0x3F8), (208,0x406)],
        [(72,0x415), (104,0x426), (136,0x434), (168,0x445), (200,0x451), (232,0x460), (264,0x46D), (296,0x475)],
        [(112,0x481), (144,0x48E), (160,0x497), (208,0x4A6), (240,0x4B6), (256,0x4BF)],
        [(128,0x4CC), (144,0x4D7), (160,0x4E7), (192,0x4F7), (208,0x500)],
        [(128,0x4CC), (144,0x4D7), (160,0x4E7), (192,0x4F7), (208,0x500), (304,0x50D)]
    ];

    internal static Ultima2Pc98EndingScene[] Decode(byte[] program)
    {
        if (program.Length != 33412 || program[0] != 'M' || program[1] != 'Z')
            throw new InvalidDataException("Unexpected Pony Canyon ending executable.");
        var encoding = CodePagesEncodingProvider.Instance.GetEncoding(932, EncoderFallback.ExceptionFallback,
            DecoderFallback.ExceptionFallback)!;
        return CaptionLocations.Select((locations, index) => new Ultima2Pc98EndingScene(Math.Min(index, 4),
            locations.Select(location =>
            {
                var text = program.AsSpan(DataOffset + location.Offset, 64);
                var end = text.IndexOf((byte)0);
                if (end <= 0)
                    throw new InvalidDataException("Invalid PC-9801 ending caption.");
                return new Ultima2Pc98EndingCaption(location.Y, encoding.GetString(text[..end]));
            }).ToArray())).ToArray();
    }
}
