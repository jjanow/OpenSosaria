using System.Buffers.Binary;
using OpenSosaria.Core;
using static OpenSosaria.Data.Ultima1ModuleRules;

namespace OpenSosaria.Data;

/// <summary>Decodes the tables in the player's DOS space executable at import.</summary>
internal static class Ultima1DosSpaceLayout
{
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
    // Text printed by the countdown (3a4e) and by the three shield-drain deaths (16d3, 31d7, 350a).
    private const int ShieldDrainedText = 0x0c0f;
    private const int CountdownSeparator = 0x0f5a;
    private const int LiftedOffText = 0x0f5d;
    private const int TextEnd = 0x0f73;

    internal static SpaceTables Decode(ReadOnlySpan<byte> loadImage)
    {
        var data = loadImage.Slice(DataOffset, TextEnd).ToArray();

        var berths = new Point[4][];
        for (var port = 0; port < berths.Length; port++)
        {
            berths[port] = new Point[3];
            for (var ship = 0; ship < berths[port].Length; ship++)
            {
                var offset = (port * 3 + ship) * sizeof(short);
                berths[port][ship] = new(ReadWord(BerthColumns + offset), ReadWord(BerthRows + offset));
            }
        }

        var aims = new Ultima1SpaceAimBounds[7];
        for (var stage = 0; stage < aims.Length; stage++)
        {
            var offset = stage * sizeof(short);
            aims[stage] = new(ReadWord(ShotLeft + offset), ReadWord(ShotRight + offset),
                ReadWord(ShotTop + offset), ReadWord(ShotBottom + offset));
        }

        return new(berths, aims,
            ReadShape(PlanetPixels, 21, 18, [0, 1, 1, 2, 3]),
            ReadShape(StarPixels, 19, 18, [0, 3, 2]),
            ReadShape(StationPixels, 20, 20, [0, 3]))
        {
            Text = new(ReadString(LiftedOffText), ReadString(CountdownSeparator), ReadString(ShieldDrainedText))
        };

        string ReadString(int offset)
        {
            var length = data.AsSpan(offset).IndexOf((byte)0);
            if (length < 0)
                throw new InvalidDataException("An Ultima I space string has no terminator.");
            return Ultima1CharacterCreation.NameEncoding.GetString(data.AsSpan(offset, length));
        }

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
