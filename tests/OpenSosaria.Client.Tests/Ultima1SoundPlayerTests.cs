namespace OpenSosaria.Client.Tests;

public sealed class Ultima1SoundPlayerTests
{
    [Theory]
    // Nothing playing or waiting: start at once.
    [InlineData(false, false, false, 0, false)]
    [InlineData(true, true, false, 0, false)]
    // A replacing sample cuts off another replacing sample.
    [InlineData(false, false, true, 0, false)]
    // A queued sample waits for the one playing, and a queued sample playing holds the next one back.
    [InlineData(true, false, true, 0, true)]
    [InlineData(false, true, true, 0, true)]
    [InlineData(true, true, true, 0, true)]
    // Anything waits behind samples already waiting, so a waiting hit is never dropped.
    [InlineData(false, false, true, 1, true)]
    [InlineData(false, false, false, 1, true)]
    public void NewSamplesWaitOrReplaceAsTheirQueueFlagsSay(bool queued, bool currentQueued, bool playing, int waiting,
        bool waits) =>
        Assert.Equal(waits, Ultima1CueQueue<int>.Waits(queued, currentQueued, playing, waiting));
}
