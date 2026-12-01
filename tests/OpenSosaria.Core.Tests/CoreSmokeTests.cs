using System.Reflection;

namespace OpenSosaria.Core.Tests;

public sealed class CoreSmokeTests
{
    [Fact]
    public void CoreLoadsHeadlessly()
    {
        Assert.Equal("OpenSosaria.Core", Assembly.Load("OpenSosaria.Core").GetName().Name);
        Assert.False(File.Exists(Path.Combine(AppContext.BaseDirectory, "MonoGame.Framework.dll")));
    }
}
