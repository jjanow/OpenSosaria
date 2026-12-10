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
}
