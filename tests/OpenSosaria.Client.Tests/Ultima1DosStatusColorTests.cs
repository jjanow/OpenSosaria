namespace OpenSosaria.Client.Tests;

public sealed class Ultima1DosStatusColorTests
{
    [Theory]
    [InlineData((ushort)0, true, 12)]
    [InlineData((ushort)99, true, 12)]
    [InlineData((ushort)100, true, 11)]
    [InlineData((ushort)0xfffb, true, 12)] // -5 as the program's signed word
    [InlineData((ushort)0, false, 11)]
    [InlineData((ushort)99, false, 11)]
    public void HitsAndFoodTurnLightRedBelowOneHundred(ushort value, bool lowWarning, int color) =>
        Assert.Equal(color, Ultima1Game.DosCounterColor(value, lowWarning));
}
