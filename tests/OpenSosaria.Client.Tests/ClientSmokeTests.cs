using Microsoft.Xna.Framework;

namespace OpenSosaria.Client.Tests;

public sealed class ClientSmokeTests
{
    [Fact]
    public void ClientGameTypeLoadsWithoutOpeningAWindow()
    {
        Assert.True(typeof(Game).IsAssignableFrom(typeof(SosariaGame)));
    }
}
