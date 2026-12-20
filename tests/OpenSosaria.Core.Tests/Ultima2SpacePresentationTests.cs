using System.Security.Cryptography;
using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

public sealed class Ultima2SpacePresentationTests
{
    [Fact]
    public void WarpAndSteeringMatchTheOriginalLitPixelSets()
    {
        var flight = new Ultima2SpaceFlight(new(6, 6, 6), () => 0);
        flight.Warp(1, initialLaunch: true);
        Assert.Equal("7062e819c556290dd166cf3b7655f68043de7cceea47360fd66d6137c5bab6ad", Digest());
        flight.Poll(256);
        Assert.Equal("d7f770e26a4d58bc61df5327a1481b357f7427a3ddfafe61497c0a955f289b7d", Digest());
        flight.Steer(Ultima2SurfaceCommand.West);
        Assert.Equal("bec4ad19fcb3bba15ec7f409e4fa8ae9299747fa3aacb1da84f957e50426554a", Digest());
        flight.Poll(256);
        Assert.Equal("30c46135e6cbe8dd6a594f6732820325c01d166eeb018b24440677907c110104", Digest());
        flight.BeginCoordinates();
        flight.Poll(3);
        flight.Warp(1, initialLaunch: false);
        Assert.Equal("608375f30cf6640e703e2a9fa56f2a22b1fb3fdc683e13c5df7e6442694e40ea", Digest());

        string Digest() => Convert.ToHexStringLower(SHA256.HashData(flight.LitPixels
            .OrderBy(point => point.X).ThenBy(point => point.Y)
            .SelectMany(point => new[] { (byte)point.X, (byte)point.Y }).ToArray()));
    }
}
