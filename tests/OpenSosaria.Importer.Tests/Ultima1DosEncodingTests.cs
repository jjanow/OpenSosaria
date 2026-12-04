using System.Buffers.Binary;
using static OpenSosaria.Importer.Ultima1DosGraphics;

namespace OpenSosaria.Importer.Tests;

public sealed class Ultima1DosEncodingTests
{
    [Fact]
    public void OverworldTakesHighNibbleFirst()
    {
        var layout = new Ultima1DosImporter.MapLayout("test", 4, 2, 1, Packed: true);
        var map = layout.Decode([0x12, 0x34, 0x56, 0x78]);
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, map.Tiles);

        map.Tiles[5] = 10;
        var encoded = new byte[layout.Length];
        layout.Encode(map, encoded);
        Assert.Equal(new byte[] { 0x12, 0x34, 0x5a, 0x78 }, encoded);
    }

    [Fact]
    public void SettlementsTransposeEachLayoutAndRetainInteractionTiles()
    {
        var layout = new Ultima1DosImporter.MapLayout("test", 3, 2, 2, Packed: false);
        byte[] source = [1, 4, 2, 5, 3, 6, 51, 54, 52, 55, 53, 56];
        var map = layout.Decode(source);
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 51, 52, 53, 54, 55, 56 }, map.Tiles);

        map.Tiles[10] = 63;
        var encoded = new byte[layout.Length];
        layout.Encode(map, encoded);
        source[9] = 63;
        Assert.Equal(source, encoded);
    }

    [Fact]
    public void CgaTitleInterleavesBanksAndLeavesPaddingForItsRecipe()
    {
        var layout = new Layout(Storage.CgaTitle, 320, 200);
        var source = new byte[layout.Length];
        source[0] = 0x1b;
        source[8192] = 0xe4;
        source[80] = 0x90;
        source[8000] = 0xff;
        source[16192] = 0xff;

        var pixels = layout.Decode(source);
        Assert.Equal(new byte[] { 0, 1, 2, 3 }, pixels[..4]);
        Assert.Equal(new byte[] { 3, 2, 1, 0 }, pixels[320..324]);
        Assert.Equal(2, pixels[640]);

        var encoded = new byte[layout.Length];
        encoded[8000] = encoded[16192] = 0xff;
        layout.Encode(pixels, encoded);
        Assert.Equal(source, encoded);
    }

    [Fact]
    public void EgaPlanesInterleaveWithinEachRow()
    {
        var layout = new Layout(Storage.Ega, 16, 2);
        byte[] source = [0x80, 0, 0, 0x80, 0, 0, 0x80, 0, 0, 0, 0x40, 0, 0x40, 0, 0, 0];
        var pixels = layout.Decode(source);
        Assert.Equal(9, pixels[0]);
        Assert.Equal(2, pixels[8]);
        Assert.Equal(6, pixels[17]);

        pixels[8] = 4;
        var encoded = new byte[layout.Length];
        layout.Encode(pixels, encoded);
        source[3] = 0;
        source[5] = 0x80;
        Assert.Equal(source, encoded);
    }

    [Fact]
    public void MzHeaderRebuildsRelocationsAndBothPaddingRanges()
    {
        var executable = new byte[96];
        ushort[] words = [0x5a4d, 96, 1, 2, 4, 0, 0, 0, 0, 0, 0, 0, 30, 0];
        for (var i = 0; i < words.Length; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(executable.AsSpan(i * 2), words[i]);
        executable[28] = 0x11;
        executable[30] = 2;
        executable[36] = 1;
        executable[63] = 0x22;
        executable[64] = 0x33;

        var header = DosMzHeader.Decode(executable, 64);
        Assert.Equal(new DosMzHeader.Relocation[] { new(2, 0), new(0, 1) }, header.Relocations);
        var encoded = new byte[64];
        header.Encode(encoded, executable.Length);
        Assert.Equal(executable[..64], encoded);

        executable[24] = 63;
        Assert.Throws<InvalidDataException>(() => DosMzHeader.Decode(executable, 64));
    }
}
