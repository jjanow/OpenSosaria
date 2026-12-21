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
}
