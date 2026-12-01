namespace OpenSosaria.Importer.Cli.Tests;

public sealed class ImporterCliSmokeTests
{
    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    public void HelpExitsSuccessfully(string flag)
    {
        Assert.Equal(0, Program.Main([flag]));
    }

    [Fact]
    public void ImportRequestDoesNotReportSuccess()
    {
        Assert.Equal(2, Program.Main(["game-directory"]));
    }
}
