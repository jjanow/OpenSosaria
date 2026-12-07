using static System.Buffers.Binary.BinaryPrimitives;

namespace OpenSosaria.Importer;

internal static class Ultima1IigsGraphics
{
    private const ushort ArtType = 1;
    private const int Width = 320;
    private const int Height = 200;

    internal sealed record Image(int Width, int Height, int Frames, byte[] Pixels, uint[] Palette);
    internal sealed record Art(Image Publisher, Image Title, Image Credits);

    internal static Art Decode(Apple2GsResourceFork fork) =>
        new(ReadPlate(fork, 1, 7), ReadPlate(fork, 2, 3), ReadPlate(fork, 10, 11));

    private static Image ReadPlate(Apple2GsResourceFork fork, uint imageId, uint paletteId)
    {
        var source = fork.Read(ArtType, imageId).Span;
        var palette = fork.Read(ArtType, paletteId).Span;
        var packed = new byte[Width * Height / 2];
        if (source.Length < 2 || ReadUInt16LittleEndian(source) != packed.Length || palette.Length != 32)
            throw new InvalidDataException("Invalid Vitesse startup image or palette.");

        int input = 2, output = 0;
        while (output < packed.Length)
        {
            if (input == source.Length)
                throw new InvalidDataException("Truncated Vitesse image flags.");
            var flags = source[input++];
            for (var bit = 0; bit < 8 && output < packed.Length; bit++)
            {
                if ((flags & (1 << bit)) != 0)
                {
                    if (input == source.Length)
                        throw new InvalidDataException("Truncated Vitesse image literal.");
                    packed[output++] = source[input++];
                    continue;
                }

                if (source.Length - input < 2)
                    throw new InvalidDataException("Truncated Vitesse image match.");
                var token = ReadUInt16LittleEndian(source[input..]);
                input += 2;
                var distance = 4096 - (token & 4095);
                var length = (token >> 12) + 3;
                if (distance > output || length > packed.Length - output)
                    throw new InvalidDataException("Invalid Vitesse image match.");
                for (var i = 0; i < length; i++, output++)
                    packed[output] = packed[output - distance];
            }
        }
        if (input != source.Length)
            throw new InvalidDataException("Unexpected data after Vitesse image.");

        var pixels = new byte[Width * Height];
        for (var i = 0; i < packed.Length; i++)
        {
            pixels[2 * i] = (byte)(packed[i] >> 4);
            pixels[2 * i + 1] = (byte)(packed[i] & 15);
        }
        var colors = new uint[16];
        for (var i = 0; i < colors.Length; i++)
        {
            var color = ReadUInt16LittleEndian(palette[(i * 2)..]);
            colors[i] = (uint)(((color >> 8 & 15) * 17 << 16) | ((color >> 4 & 15) * 17 << 8) | ((color & 15) * 17));
        }
        return new(Width, Height, 1, pixels, colors);
    }
}
