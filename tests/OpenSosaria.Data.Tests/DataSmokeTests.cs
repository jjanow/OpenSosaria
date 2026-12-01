using System.Reflection;

namespace OpenSosaria.Data.Tests;

public sealed class DataSmokeTests
{
    [Fact]
    public void DataAssemblyLoads()
    {
        Assert.Equal("OpenSosaria.Data", Assembly.Load("OpenSosaria.Data").GetName().Name);
    }
}
