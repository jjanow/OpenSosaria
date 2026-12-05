using System.Buffers.Binary;
using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>Reads the imported DOS rules and indexed pixels used to resolve spaceflight.</summary>
internal static class Ultima1DosSpaceLayout
{
    private const string LoadImagePath = "sources/rules/space-exe-load-image.bin";
    private const string ShipPixelPath = "packs/dos-retail/cgaspace-bin.bin";
    private const int DataOffset = 0x72d0;
    private const int BerthColumns = 0x0aee;
    private const int BerthRows = 0x0b06;
    private const int ShotRight = 0x01f6;
    private const int ShotBottom = 0x0204;
    private const int ShotLeft = 0x0212;
    private const int ShotTop = 0x0220;
    private const int StarPixels = 0x022e;
    private const int StationPixels = 0x04da;
    private const int PlanetPixels = 0x07fa;

    internal static Ultima1SpaceRules Read(string moduleDirectory)
    {
        using var image = ModulePaths.Open(moduleDirectory, LoadImagePath);
        image.Seek(DataOffset, SeekOrigin.Begin);
        var data = new byte[BerthRows + 24];
        image.ReadExactly(data);

        var berths = new (int, int)[4, 3];
        for (var port = 0; port < 4; port++)
        {
            for (var ship = 0; ship < 3; ship++)
            {
                var offset = (port * 3 + ship) * sizeof(short);
                berths[port, ship] = (ReadWord(BerthColumns + offset), ReadWord(BerthRows + offset));
            }
        }

        var aims = new Ultima1SpaceAimBounds[7];
        for (var stage = 0; stage < aims.Length; stage++)
        {
            var offset = stage * sizeof(short);
            aims[stage] = new(ReadWord(ShotLeft + offset), ReadWord(ShotRight + offset),
                ReadWord(ShotTop + offset), ReadWord(ShotBottom + offset));
        }

        var pixels = new byte[12 * Ultima1SpaceRules.ShipVariants *
            Ultima1SpaceRules.ShipWidth * Ultima1SpaceRules.ShipHeight];
        using var shipPixels = ModulePaths.Open(moduleDirectory, ShipPixelPath);
        shipPixels.ReadExactly(pixels);
        if (shipPixels.ReadByte() != -1 || pixels.Any(value => value > 3))
            throw new InvalidDataException("Invalid Ultima I space ship pixels.");

        return new(berths, aims,
            ReadShape(PlanetPixels, 21, 18, [0, 1, 1, 2, 3]),
            ReadShape(StarPixels, 19, 18, [0, 3, 2]),
            ReadShape(StationPixels, 20, 20, [0, 3]), pixels);

        short ReadWord(int offset) => BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(offset));

        Ultima1SpaceShape ReadShape(int offset, int width, int height, byte[] palette)
        {
            var colors = new byte[width * height];
            for (var i = 0; i < colors.Length; i++)
            {
                var index = ReadWord(offset + i * sizeof(short));
                if (index < 0 || index >= palette.Length)
                    throw new InvalidDataException("Invalid Ultima I space obstacle pixel.");
                colors[i] = palette[index];
            }
            return new(width, height, colors);
        }
    }
}
