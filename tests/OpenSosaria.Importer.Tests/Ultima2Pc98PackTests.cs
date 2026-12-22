using OpenSosaria.Data;

namespace OpenSosaria.Importer.Tests;

public class Ultima2Pc98PackTests
{
    [Fact]
    public void PlanarTileSeparatesMaskFromBlueRedAndGreen()
    {
        var encoded = new byte[512];
        encoded[0] = 0x80;
        encoded[128] = 0x40;
        encoded[256] = 0x20;
        encoded[384] = 0x10;
        encoded[129] = 0x80;
        var tile = Assert.Single(Ultima2Pc98Pack.DecodeTiles(encoded, 1));
        Assert.Equal(new byte[] { 1, 0, 0, 0 }, tile.PreserveMask[..4]);
        Assert.Equal(new byte[] { 0, 1, 2, 4 }, tile.Pixels[..4]);
        Assert.Equal(1, tile.Pixels[8]);
    }

    [Fact]
    public void ArrowCellsCombineTheBluePlaneWithTheSharedRedAndGreenPlane()
    {
        var encoded = new byte[64];
        encoded[0] = 0xA0;
        encoded[32] = 0x60;
        var cell = Ultima2Pc98Pack.DecodeCell(encoded, 0, 32);
        Assert.Equal(new byte[] { 1, 6, 7, 0 }, cell[..4]);
        Assert.Equal(256, cell.Length);
    }

    [Fact]
    public void ImageRunsDecodeLiteralsAndFullCountAndEndAtPlaneBoundary()
    {
        byte[] encoded = [1, 2, 2, 0, 3, 3, 2, 4];
        var offset = 0;
        var pixels = new byte[259];
        Ultima2Pc98Pack.ExpandRuns(encoded, ref offset, pixels);
        Assert.Equal(1, pixels[0]);
        Assert.All(pixels[1..257], pixel => Assert.Equal(2, pixel));
        Assert.Equal(new byte[] { 3, 3 }, pixels[257..]);
        Assert.Equal(7, offset);
        Ultima2Pc98Pack.ExpandRuns(encoded, ref offset, pixels.AsSpan(0, 1));
        Assert.Equal(4, pixels[0]);
        Assert.Equal(encoded.Length, offset);
    }

    [Theory]
    [InlineData(new byte[] { 9, 9 })]
    [InlineData(new byte[] { 9, 9, 3 })]
    [InlineData(new byte[] { 9 })]
    public void ImageRunsRejectTruncationAndOversizedRuns(byte[] encoded)
    {
        var offset = 0;
        Assert.Throws<InvalidDataException>(() => Ultima2Pc98Pack.ExpandRuns(encoded, ref offset, new byte[2]));
    }

    [Fact]
    public void TitleFramesApplyEachPatchWithoutClearingEarlierPixels()
    {
        var planes = new byte[96000];
        planes[0] = 0x80;
        var patches = new List<byte>();
        for (var frame = 0; frame < 6; frame++)
        for (var color = 0; color < 3; color++)
        {
            patches.AddRange([(byte)(frame + 1), 0, 0, 0, 1, 0, 1, 0, (byte)(0x80 >> color)]);
        }
        var frames = Ultima2Pc98Pack.DecodeTitleFrames(planes, patches.ToArray());
        Assert.Equal(7, frames.Length);
        Assert.Equal(0, frames[0][8]);
        Assert.Equal(new byte[] { 1, 2, 4 }, frames[1][8..11]);
        Assert.Equal(new byte[] { 1, 2, 4 }, frames[6][8..11]);
        Assert.Equal(new byte[] { 1, 2, 4 }, frames[6][48..51]);
        Assert.Equal(1, frames[6][0]);
    }

    [Fact]
    public void InteriorSideDoorsStandWithinTheirWall()
    {
        var program = new byte[83310];
        (program[0], program[1]) = ((byte)'M', (byte)'Z');
        Words(0x1326, 0, 40, 60, 72, 80, 84); // horizontal insets
        Words(0x1338, 0, 20, 32, 40, 44, 48); // vertical insets
        Words(0x2B67, 0x3000, 0x3000, 0x3000);
        program[0xD9A0 + 0x3000] = 0x7F;
        var depths = Ultima2Pc98Geometry.Decode(program).Depths;
        Assert.Equal([new(18, 146, 18, 28), new(18, 28, 38, 38), new(38, 38, 38, 136)],
            depths[0][Ultima2InteriorFeature.LeftDoor]);
        Assert.Equal([new(301, 146, 301, 28), new(301, 28, 281, 38), new(281, 38, 281, 136)],
            depths[0][Ultima2InteriorFeature.RightDoor]);
        Assert.Empty(depths[4][Ultima2InteriorFeature.LeftDoor]);

        void Words(int offset, params ushort[] values)
        {
            for (var index = 0; index < values.Length; index++)
                BitConverter.TryWriteBytes(program.AsSpan(0xD9A0 + offset + index * 2), values[index]);
        }
    }

    [Fact]
    public void ScoreExpansionRetainsControlsAndNestedRepeats()
    {
        byte[] track = [0xE0, 3, 0xFC, 60, 24, 0xFC, 0x80, 12, 0xFB, 2, 0,
            0xFB, 3, 0, 0xFA, 120, 0xFE];
        var events = Ultima2Pc98Score.DecodeTrack(track);
        Assert.Equal(new Ultima2Pc98MusicEvent(Ultima2Pc98MusicEventKind.Voice, 3, 0), events[0]);
        Assert.Equal(new Ultima2Pc98MusicEvent(Ultima2Pc98MusicEventKind.ControlFA, 120, 0), events[^1]);
        Assert.Equal(3, events.Count(item => item.Kind == Ultima2Pc98MusicEventKind.Note));
        Assert.Equal(6, events.Count(item => item.Kind == Ultima2Pc98MusicEventKind.Rest));
        Assert.Equal(144, events.Sum(item => item.Duration));
    }

    [Theory]
    [InlineData(new byte[] { 0xFB, 2, 0, 0xFE })]
    [InlineData(new byte[] { 0xFC, 0xFE })]
    [InlineData(new byte[] { 0xE0, 16, 0xFE })]
    [InlineData(new byte[] { 0xFC, 60, 24, 0xFB, 2, 1, 0xFE })]
    public void ScoreRejectsInvalidRepeatsAndVoices(byte[] track) =>
        Assert.Throws<InvalidDataException>(() => Ultima2Pc98Score.DecodeTrack(track));

    [Fact]
    public void EndingPagesKeepTheCaptionsTheOriginalLeavesOnTheScreen()
    {
        // A synthetic program whose data is one long run of letters, then short strings.
        var program = new byte[33412];
        program.AsSpan(0x5F00).Fill((byte)'A');
        Assert.Throws<InvalidDataException>(() => Ultima2Pc98Ending.Decode(program));
        (program[0], program[1]) = ((byte)'M', (byte)'Z');
        Assert.Throws<InvalidDataException>(() => Ultima2Pc98Ending.Decode(program)); // No terminators.
        for (var index = 0x5F00 + 8; index < program.Length; index += 8)
            program[index - 1] = 0;
        // The captions that start on one of those terminators.
        foreach (var offset in new[] { 0x87, 0x9F, 0xA7, 0x117, 0x17F, 0x1A7, 0x1CF, 0x1E7, 0x237, 0x2C7, 0x2FF, 0x387, 0x3A7,
                     0x3DF, 0x48F, 0x497, 0x4BF, 0x4D7, 0x4E7, 0x4F7 })
            (program[0x5F00 + offset], program[0x5F00 + offset + 1]) = ((byte)'C', 0);

        var pages = Ultima2Pc98Ending.Decode(program);

        Assert.Equal([0, 1, 2, 3, 4, 4, 4, 4, 4, 4, 4], pages.Select(page => page.PictureIndex));
        Assert.Equal([8, 12, 7, 13, 13, 8, 6, 8, 6, 5, 6], pages.Select(page => page.Captions.Length));
        Assert.Equal(pages[2].Captions, pages[3].Captions[..7]);
        Assert.Equal(pages[3].Captions, pages[4].Captions);
        Assert.Equal(pages[9].Captions, pages[10].Captions[..5]);
        Assert.Equal([368, 368, 368, 368, 368, 360, 368, 360, 368, 368, 368], pages.Select(page => page.Captions[0].X));
    }
}
