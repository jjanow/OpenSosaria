namespace OpenSosaria.Client.Tests;

public sealed class Ultima3AmigaPaulaTests
{
    [Fact]
    public void TheFiltersFollowThePartsOfAnA500()
    {
        Assert.Equal(4_421, Ultima3AmigaPaula.FixedCutoff, 0.5);
        Assert.Equal(3_090.5, Ultima3AmigaPaula.LightCutoff, 0.5);
        Assert.Equal(0.660, Ultima3AmigaPaula.LightQuality, 0.001);
    }

    /// <summary>A sine that the chip plays comes out as much weaker as the two circuits make it.</summary>
    [Theory]
    [InlineData(224)]
    [InlineData(1_000)]
    [InlineData(3_090)]
    public void ASineIsWeakenedByBothFilters(double wanted)
    {
        const int length = 32;
        var period = (int)Math.Round(Ultima3AmigaPaula.Clock / (length * wanted));
        var pitch = Ultima3AmigaPaula.Clock / (length * period);
        var paula = new Ultima3AmigaPaula();
        paula.PlayOnce(0, [.. Enumerable.Range(0, length * 8_000).Select(at => (sbyte)Math.Round(100 * Math.Sin(2 * Math.PI * at / length)))], period, 64);
        var output = new short[Ultima3AmigaPaula.SampleRate];
        paula.Render(output);
        var left = output.Where((_, at) => at % 2 == 0).Skip(2_000).Select(value => (double)value).ToArray();
        var strength = Math.Sqrt(left.Average(value => value * value) * 2);

        var first = pitch / Ultima3AmigaPaula.FixedCutoff;
        var second = pitch / Ultima3AmigaPaula.LightCutoff;
        var expected = 100 * 64 * (short.MaxValue / (2.0 * 128 * 64)) / Math.Sqrt(1 + first * first) /
            Math.Sqrt(Math.Pow(1 - second * second, 2) + Math.Pow(second / Ultima3AmigaPaula.LightQuality, 2));
        Assert.InRange(strength / expected, 0.95, 1.05);
    }
}
