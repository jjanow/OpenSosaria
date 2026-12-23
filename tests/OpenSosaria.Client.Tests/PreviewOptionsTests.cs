namespace OpenSosaria.Client.Tests;

public sealed class PreviewOptionsTests
{
    [Fact]
    public void ClockOptionFreezesTheLocalTime()
    {
        Assert.True(Program.TryReadPreviewOptions(["--dos-presentation", "--clock", "00:20:00.01"], out var dos,
            out var clock, out var font));
        Assert.Null(font);
        Assert.True(dos);
        var now = clock!.GetLocalNow();
        Assert.Equal((0, 20, 0, 10), (now.Hour, now.Minute, now.Second, now.Millisecond));
        Assert.Equal(now, clock.GetLocalNow());
    }

    [Theory]
    [InlineData]
    [InlineData("--clock", "00:20:00.01")]
    public void OptionsAreOptional(params string[] options)
    {
        Assert.True(Program.TryReadPreviewOptions(options, out var dos, out _, out _));
        Assert.False(dos);
    }

    [Theory]
    [InlineData("--clock")]
    [InlineData("--clock", "noon")]
    [InlineData("--dos-presentation", "--dos-presentation")]
    [InlineData("--other")]
    [InlineData("--adapter-font")]
    [InlineData("--adapter-font", "a.bin", "--adapter-font", "b.bin")]
    public void RejectsUnknownOrMalformedOptions(params string[] options) =>
        Assert.False(Program.TryReadPreviewOptions(options, out _, out _, out _));

    [Fact]
    public void AdapterFontOptionNamesTheFontFile()
    {
        Assert.True(Program.TryReadPreviewOptions(["--adapter-font", "font.bin", "--dos-presentation"], out var dos,
            out _, out var font));
        Assert.True(dos);
        Assert.Equal("font.bin", font);
    }

    [Fact]
    public void Pc98FontOptionNeedsThePc98Presentation()
    {
        Assert.True(Program.TryReadUltima2Options(["--pc98-font", "font.rom", "--pc98-presentation"], out var presentation,
            out var adapterFont, out var font));
        Assert.Equal(Ultima2PresentationChoice.Pc98, presentation);
        Assert.Null(adapterFont);
        Assert.Equal("font.rom", font);
        Assert.True(Program.TryReadUltima2Options([], out presentation, out _, out _));
        Assert.Equal(Ultima2PresentationChoice.Automatic, presentation);
        Assert.True(Program.TryReadUltima2Options(["--pc98-font", "font.rom"], out presentation, out _, out _));
        Assert.Equal(Ultima2PresentationChoice.Automatic, presentation);
        Assert.True(Program.TryReadUltima2Options(["--dos-presentation"], out presentation, out _, out _));
        Assert.Equal(Ultima2PresentationChoice.Dos, presentation);
        Assert.False(Program.TryReadUltima2Options(["--dos-presentation", "--pc98-font", "font.rom"], out _, out _, out _));
        Assert.False(Program.TryReadUltima2Options(["--dos-presentation", "--pc98-presentation"], out _, out _, out _));
        Assert.False(Program.TryReadUltima2Options(["--pc98-presentation", "--pc98-font"], out _, out _, out _));
    }

    [Fact]
    public void Ultima3OptionsSelectOnePresentation()
    {
        Assert.True(Program.TryReadUltima3Options([], out var presentation));
        Assert.Equal(Ultima3PresentationChoice.Automatic, presentation);
        Assert.True(Program.TryReadUltima3Options(["--dos-presentation"], out presentation));
        Assert.Equal(Ultima3PresentationChoice.Dos, presentation);
        Assert.True(Program.TryReadUltima3Options(["--amiga-presentation"], out presentation));
        Assert.Equal(Ultima3PresentationChoice.Amiga, presentation);
        Assert.False(Program.TryReadUltima3Options(["--dos-presentation", "--amiga-presentation"], out _));
        Assert.False(Program.TryReadUltima3Options(["--pc98-presentation"], out _));
    }

    [Fact]
    public void Ultima4_OptionsSelectOnePresentation()
    {
        Assert.True(Ultima4Graphics.TryRead([], out var presentation));
        Assert.Equal(Ultima4PresentationChoice.Automatic, presentation);
        Assert.True(Ultima4Graphics.TryRead(["--dos-presentation"], out presentation));
        Assert.Equal(Ultima4PresentationChoice.Dos, presentation);
        Assert.True(Ultima4Graphics.TryRead(["--cga-presentation"], out presentation));
        Assert.Equal(Ultima4PresentationChoice.Cga, presentation);
        Assert.True(Ultima4Graphics.TryRead(["--tandy-presentation"], out presentation));
        Assert.Equal(Ultima4PresentationChoice.Tandy, presentation);
        Assert.False(Ultima4Graphics.TryRead(["--cga-presentation", "--tandy-presentation"], out _));
        Assert.True(Ultima4Graphics.TryRead(["--amiga-presentation"], out presentation));
        Assert.Equal(Ultima4PresentationChoice.Amiga, presentation);
        Assert.False(Ultima4Graphics.TryRead(["--amiga-presentation", "--dos-presentation"], out _));
        Assert.False(Ultima4Graphics.TryRead(["--other"], out _));
    }
}
