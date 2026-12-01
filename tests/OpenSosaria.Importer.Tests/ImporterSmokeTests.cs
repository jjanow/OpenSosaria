using System.Reflection;

namespace OpenSosaria.Importer.Tests;

public sealed class ImporterSmokeTests
{
    [Fact]
    public void ImporterAssemblyLoads()
    {
        Assert.Equal("OpenSosaria.Importer", Assembly.Load("OpenSosaria.Importer").GetName().Name);
    }
}
