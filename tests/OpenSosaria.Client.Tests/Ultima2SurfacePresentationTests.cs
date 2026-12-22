using OpenSosaria.Core;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima2SurfacePresentationTests
{
    [Fact]
    public void Pc98WaterRotatesDownAndPreservesTheSource()
    {
        var input = Enumerable.Range(0, 1024).Select(index => (byte)(index / 32)).ToArray();
        var pixels = Ultima2Pc98Canvas.RotateRows(input, 2);
        Assert.All(pixels[..32], pixel => Assert.Equal(30, pixel));
        Assert.All(pixels[64..96], pixel => Assert.Equal(0, pixel));
        Assert.All(input[..32], pixel => Assert.Equal(0, pixel));
    }

    [Fact]
    public void Pc98TileOverlayUsesThePreserveMaskForEachColorBit()
    {
        byte[] pixels = [1, 2, 3, 4];
        Ultima2Pc98Canvas.Composite(pixels, new([4, 1, 0, 7], [1, 0, 1, 0]));
        Assert.Equal(new byte[] { 5, 1, 3, 7 }, pixels);
    }

    [Fact]
    public void CommandWindowWrapsCharactersAndScrollsAtTheRetailCursor()
    {
        var window = new Ultima2CommandWindow();
        window.Write("CMD: NORTH--CANNOT MOVE\rCMD: ");
        window.Write("TALK-NORTH\rTARGET DOES NOT REPLY\rCMD: ");
        Assert.Equal(new[] { "CMD: NORTH--CANNOT MOVE", "CMD: TALK-NORTH", "TARGET DOES NOT REPLY", "CMD:" },
            window.Lines.Select(line => line.TrimEnd()));
        Assert.Equal(5, window.Column);
        Assert.Equal(3, window.Row);

        window.Write("1234567890123456789012345678901234567890\r");
        Assert.Equal(new[] { "TARGET DOES NOT REPLY", "CMD: 1234567890123456789012345", "678901234567890", "" },
            window.Lines.Select(line => line.TrimEnd()));
        window.Write("A\nB\r");
        Assert.Equal(new[] { "678901234567890", "A", " B", "" }, window.Lines.Select(line => line.TrimEnd()));
        Assert.Equal(0, window.Column);
    }

    [Theory]
    [InlineData(Ultima2SoundCue.Attack, 408.10)]
    [InlineData(Ultima2SoundCue.Impact, 220.25)]
    [InlineData(Ultima2SoundCue.MonsterApproach, 31.57)]
    [InlineData(Ultima2SoundCue.Damage, 126.03)]
    [InlineData(Ultima2SoundCue.Trap, 2106.11)]
    [InlineData(Ultima2SoundCue.Cast, 797.13)]
    [InlineData(Ultima2SoundCue.SpellRefused, 56.06)]
    [InlineData(Ultima2SoundCue.Refused, 123.81)]
    [InlineData(Ultima2SoundCue.Footsteps, 51.35)]
    [InlineData(Ultima2SoundCue.Hoofbeats, 92.9)]
    [InlineData(Ultima2SoundCue.Transition, 1477.3)]
    public void InteriorSoundUsesMeasuredIbmPcDuration(Ultima2SoundCue cue, double milliseconds)
    {
        var periods = Ultima2Speaker.Periods(cue);
        Assert.All(periods, period => Assert.True(period >= 0));
        var duration = periods.Sum() * 1000.0 / OpenSosaria.Data.Ultima1DosAudio.ClockRate;
        Assert.InRange(duration, milliseconds - 1, milliseconds + 1);
    }

    [Theory]
    [InlineData(Ultima2EarthArea.Surface, 20, 20, 63, 0, 71.197)]
    [InlineData(Ultima2EarthArea.Surface, 20, 20, 0, 0, 44.152)]
    [InlineData(Ultima2EarthArea.Surface, 20, 20, 199, 0, 129.610)]
    [InlineData(Ultima2EarthArea.Surface, 20, 20, 0, 199, 129.614)]
    [InlineData(Ultima2EarthArea.Town, 31, 62, 3, 0, 44.224)]
    [InlineData(Ultima2EarthArea.Town, 32, 32, 48, 0, 65.614)]
    public void StationaryRedrawUsesMeasuredSceneTiming(Ultima2EarthArea area, int x, int y,
        int water, int field, double milliseconds)
    {
        var view = Enumerable.Repeat((byte)0, water).Concat(Enumerable.Repeat((byte)0x2E, field))
            .Concat(Enumerable.Repeat((byte)4, 200 - water - field)).ToArray();
        var interval = Ultima2Game.SurfaceRedrawInterval(view, area, (x, y));
        Assert.InRange(interval.TotalMilliseconds, milliseconds - 0.04, milliseconds + 0.04);
    }

    [Theory]
    [InlineData((int)Ultima2Game.Motion.Plane, 4, 31.621)]
    [InlineData((int)Ultima2Game.Motion.Plane, 0, 32.242)]
    [InlineData((int)Ultima2Game.Motion.Plane, 0x2E, 117.100)]
    [InlineData((int)Ultima2Game.Motion.Landing, 4, 21.784)]
    [InlineData((int)Ultima2Game.Motion.Landing, 0, 107.250)]
    [InlineData((int)Ultima2Game.Motion.Flyover, 4, 21.729)]
    public void MovingRedrawUsesTheOriginalCacheRules(int motion, byte tile, double milliseconds)
    {
        var view = Enumerable.Repeat(tile, 200).ToArray();
        view[109] = 0x26;
        var interval = Ultima2Game.MovingRedrawInterval(view, view, (Ultima2Game.Motion)motion, Ultima2EarthArea.Surface, (20, 20));
        Assert.InRange(interval.TotalMilliseconds, milliseconds - 0.1, milliseconds + 0.1);
    }

    [Theory]
    [InlineData(32, 32, 2, 0, 259.042)]
    [InlineData(1, 1, 1, 0, 253.800)]
    [InlineData(32, 32, 2, 197, 343.565)]
    [InlineData(1, 1, 1, 70, 283.765)]
    public void CollapseRedrawWaitIncludesTheMeasuredCueAndMapWork(int x, int y, int changed, int water, double milliseconds)
    {
        var before = Enumerable.Repeat((byte)0, water).Concat(Enumerable.Repeat((byte)4, 200 - water)).ToArray();
        var after = (byte[])before.Clone();
        for (var index = 0; index < changed; index++)
            after[water + index] = 0x3A;
        var interval = Ultima2Game.MovingRedrawInterval(before, after, Ultima2Game.Motion.Collapse,
            Ultima2EarthArea.Castle, (x, y));
        Assert.InRange(interval.TotalMilliseconds, milliseconds - 0.11, milliseconds + 0.11);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(12)]
    [InlineData(15)]
    [InlineData(16)]
    public void AnimatedTilesRotateWholeRowsWithoutChangingTheSource(int rows)
    {
        var source = Enumerable.Range(0, 256).Select(value => (byte)value).ToArray();
        var rotated = Ultima2Canvas.RotateTileRows(source, rows);
        var expected = source.Skip(rows * 16).Concat(source.Take(rows * 16));
        Assert.Equal(expected, rotated);
        Assert.Equal(Enumerable.Range(0, 256).Select(value => (byte)value), source);
    }
}
