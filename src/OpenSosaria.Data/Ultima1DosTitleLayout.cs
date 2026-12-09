using System.Buffers.Binary;
using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>Reads the logo, pennants and captions from the load image of the DOS title program.</summary>
internal static class Ultima1DosTitleLayout
{
    // The runtime entry at load offset 0 loads this paragraph into DS ("mov ax, 03ed").
    private const int DataSegmentParagraph = 0x03ed;
    private const int DataOffset = DataSegmentParagraph * 16;
    private static readonly byte[] DataSegmentLoad = [0xb8, 0xed, 0x03];

    private const int LogoLeftRows = 0x3262;
    private const int LogoRightRows = 0x4320;
    private const int LogoLeftColumns = 199;
    private const int LogoRightColumns = 77;
    private const int LogoPixel = (byte)'*';
    private const int DissolveTapTable = 0x43a0;
    private const int CastlePaletteRegisters = 0x49bc;
    private static readonly int[] PennantFrames = [0x0124, 0x0164, 0x01a4];
    private const int PennantStride = 8;

    private const int TitleWhite = 15;
    private const int CaptionCyan = 11;

    private const int Presents = 0x453e;
    private const int ReleaseLines = 0x44b2;
    private const int SellingLine = 0x44cf;
    private const int AdventureLine = 0x44ec;
    private const int OriginalLine = 0x4509;
    private const int MasterpieceLine = 0x4524;
    private const int TrademarkLine = 0x43c0;
    private const int TrademarkOwnersLine = 0x43e7;
    private const int PublisherLine = 0x440a;
    private const int ConversionLine = 0x441f;

    internal static (byte[] Logo, byte[] Pennants, Ultima1DosTitlePanels Panels) Decode(ReadOnlySpan<byte> loadImage)
    {
        if (!loadImage[..DataSegmentLoad.Length].SequenceEqual(DataSegmentLoad))
            throw new InvalidDataException("ULTIMA.EXE does not start with the expected data segment load.");
        var data = loadImage[DataOffset..];
        var strings = loadImage[DataOffset..].ToArray();

        var logo = new byte[Ultima1DosTitle.LogoWidth * Ultima1DosTitle.LogoHeight];
        for (var row = 0; row < Ultima1DosTitle.LogoHeight; row++)
        {
            var left = data[Word(data, LogoLeftRows + row * 2)..];
            var right = data[Word(data, LogoRightRows + row * 2)..];
            for (var column = 0; column < LogoLeftColumns; column++)
                logo[row * Ultima1DosTitle.LogoWidth + column] = Lit(left[column]);
            for (var column = 0; column < LogoRightColumns; column++)
                logo[row * Ultima1DosTitle.LogoWidth + LogoLeftColumns + column] = Lit(right[column]);
        }

        var size = Ultima1DosTitle.PennantSize;
        var pennants = new byte[size * size * PennantFrames.Length];
        for (var frame = 0; frame < PennantFrames.Length; frame++)
            for (var row = 0; row < size; row++)
                for (var column = 0; column < size; column++)
                    pennants[(frame * size + row) * size + column] =
                        (byte)(data[PennantFrames[frame] + row * PennantStride + column] != 0 ? 1 : 0);

        var bits = 0;
        for (var value = Ultima1DosTitle.DissolveCells - 1; value != 0; value >>= 1)
            bits++;
        var taps = Word(data, DissolveTapTable + (bits - 2) * 2);

        var panels = new Ultima1DosTitlePanels(
            [Line(14, 13, CaptionCyan, Presents)],
            [Line(5, 12, CaptionCyan, ReleaseLines), Line(5, 13, CaptionCyan, SellingLine),
                Line(5, 14, CaptionCyan, AdventureLine)],
            [Line(6, 12, CaptionCyan, OriginalLine), Line(6, 13, CaptionCyan, MasterpieceLine)],
            [Line(1, 17, TitleWhite, TrademarkLine), Line(2, 18, TitleWhite, TrademarkOwnersLine),
                Line(11, 19, TitleWhite, PublisherLine), Line(6, 23, TitleWhite, ConversionLine)],
            taps, data.Slice(CastlePaletteRegisters, 16).ToArray().Select(register => (int)register).ToArray());
        return (logo, pennants, panels);

        Ultima1DosTitleLine Line(int column, int row, int color, int offset)
        {
            var span = strings.AsSpan(offset);
            var end = span.IndexOf((byte)0);
            if (end <= 0)
                throw new InvalidDataException($"ULTIMA.EXE has no title string at data offset {offset:x4}.");
            return new(column, row, color, Ultima1CharacterCreation.NameEncoding.GetString(span[..end]));
        }
    }

    private static int Word(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(data[offset..]);

    private static byte Lit(byte value) => (byte)(value == LogoPixel ? 1 : 0);
}
