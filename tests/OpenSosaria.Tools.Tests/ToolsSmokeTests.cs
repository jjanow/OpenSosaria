using System.Reflection;

namespace OpenSosaria.Tools.Tests;

public sealed class ToolsSmokeTests
{
    [Fact]
    public void ToolsAssemblyLoads()
    {
        Assert.Equal("OpenSosaria.Tools", Assembly.Load("OpenSosaria.Tools").GetName().Name);
    }
}
