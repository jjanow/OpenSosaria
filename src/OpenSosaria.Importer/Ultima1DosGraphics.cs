namespace OpenSosaria.Importer;

internal static class Ultima1DosGraphics
{
    internal enum Storage { Cga, Tandy, Ega, Mask, CgaTitle }

    internal sealed record Layout(Storage Storage, int Width, int Height, int Frames = 1, int Variants = 1)
    {
        internal int PixelCount => Width * Height * Frames * Variants;
        internal int Length => RowSize * Height * Frames * Variants + (Storage == Storage.CgaTitle ? 384 : 0);
        internal string Encoding => Storage == Storage.Mask ? "mask8" : "indexed8";

        private int Bits => Storage switch
        {
            Storage.Mask => 1,
            Storage.Cga or Storage.CgaTitle => 2,
            _ => 4
        };

        private int RowSize => Width * Bits / 8;

        internal byte[] Decode(ReadOnlySpan<byte> source)
        {
            var pixels = new byte[PixelCount];
            for (var y = 0; y < pixels.Length / Width; y++)
            {
                var row = source.Slice(RowOffset(y), RowSize);
                for (var x = 0; x < Width; x++)
                    pixels[y * Width + x] = ReadPixel(row, x);
            }
            return pixels;
        }

        internal void Encode(ReadOnlySpan<byte> pixels, Span<byte> destination)
        {
            if (pixels.Length != PixelCount)
                throw new InvalidDataException($"Expected {PixelCount} decoded pixels.");

            for (var y = 0; y < pixels.Length / Width; y++)
            {
                var row = destination.Slice(RowOffset(y), RowSize);
                row.Clear();
                for (var x = 0; x < Width; x++)
                {
                    var pixel = pixels[y * Width + x];
                    if (pixel >= 1 << Bits)
                        throw new InvalidDataException($"Pixel ({x}, {y}) exceeds its {Bits}-bit encoding.");
                    WritePixel(row, x, pixel);
                }
            }
        }

        private int RowOffset(int y) => Storage == Storage.CgaTitle
            ? (y & 1) * 8192 + y / 2 * RowSize
            : y * RowSize;

        private byte ReadPixel(ReadOnlySpan<byte> row, int x)
        {
            if (Storage != Storage.Ega)
                return (byte)((row[x * Bits / 8] >> PackedShift(x)) & ((1 << Bits) - 1));

            var pixel = 0;
            for (var plane = 0; plane < 4; plane++)
                pixel |= ((row[plane * (Width / 8) + x / 8] >> (7 - x % 8)) & 1) << plane;
            return (byte)pixel;
        }

        private void WritePixel(Span<byte> row, int x, byte pixel)
        {
            if (Storage != Storage.Ega)
            {
                row[x * Bits / 8] |= (byte)(pixel << PackedShift(x));
                return;
            }

            for (var plane = 0; plane < 4; plane++)
                row[plane * (Width / 8) + x / 8] |= (byte)(((pixel >> plane) & 1) << (7 - x % 8));
        }

        private int PackedShift(int x) => 8 - Bits - x * Bits % 8;
    }
}
