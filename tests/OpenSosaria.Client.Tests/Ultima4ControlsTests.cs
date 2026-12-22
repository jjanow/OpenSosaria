using Microsoft.Xna.Framework;
using OpenSosaria.Client;
using OpenSosaria.Core;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima4ControlsTests
{
    private static ushort[] Keys(Ultima4Wait wait, Ultima4Input input, string keys = "", bool endsDelay = false) =>
        [.. Ultima4Choices.For(wait, input, keys, endsDelay, capitals: true).Select(choice => choice.Key)];

    [Theory]
    [InlineData(Ultima4Wait.Command, Ultima4Input.Command, "AZ", new ushort[] { 0x1E61, 0x2C7A, 0x4800, 0x5000, 0x4D00, 0x4B00, 0x3920 })]
    [InlineData(Ultima4Wait.Key, Ultima4Input.Direction, "", new ushort[] { 0x4800, 0x5000, 0x4D00, 0x4B00, 0x011B })]
    [InlineData(Ultima4Wait.Key, Ultima4Input.Choice, "02", new ushort[] { 0x0B30, 0x0332, 0x1C0D, 0x011B })]
    [InlineData(Ultima4Wait.Key, Ultima4Input.YesNo, "YN", new ushort[] { 0x1579, 0x316E, 0x1C0D, 0x011B })]
    [InlineData(Ultima4Wait.AnyKey, Ultima4Input.AnyKey, "", new ushort[] { 0x3920 })]
    public void Choices_AreTheKeysThatThePromptTakes(object wait, object input, string keys, ushort[] expected) =>
        Assert.Equal(expected, Keys((Ultima4Wait)wait, (Ultima4Input)input, keys));

    [Fact]
    public void Choices_ForWritingAndNumbers_HaveAllCharactersAndAWayToEndAndErase()
    {
        var text = Keys(Ultima4Wait.Key, Ultima4Input.Text);
        Assert.Equal(26 + 10 + 3, text.Length);
        foreach (var keys in new[] { text, Keys(Ultima4Wait.Key, Ultima4Input.Number) })
        {
            Assert.Contains(Ultima3Keys.Enter, keys);
            Assert.Contains(Ultima3Keys.Backspace, keys);
            Assert.Equal(10, keys.Count(key => (byte)key is >= (byte)'0' and <= (byte)'9'));
        }
    }

    [Fact]
    public void Choices_InADelay_AreOfferedOnlyIfAKeyEndsIt()
    {
        Assert.Empty(Keys(Ultima4Wait.Delay, Ultima4Input.AnyKey));
        Assert.Equal([Ultima3Keys.Space], Keys(Ultima4Wait.Delay, Ultima4Input.AnyKey, endsDelay: true));
    }

    [Fact]
    public void Choices_OfTheTitle_AnswerEachOfItsPrompts()
    {
        foreach (var input in Enum.GetValues<Ultima4TitleInput>())
            Assert.NotEmpty(Ultima4Choices.For(input, capitals: true));
    }

    /// <summary>Places are pixels of the original's screen; the view is 11 tiles of 16 pixels from 8, 8.</summary>
    [Theory]
    [InlineData(96, 20, 5, 5, 0x4800)]
    [InlineData(96, 180, 5, 5, 0x5000)]
    [InlineData(20, 96, 5, 5, 0x4B00)]
    [InlineData(180, 96, 5, 5, 0x4D00)]
    [InlineData(96, 96, 5, 5, null)]
    [InlineData(300, 96, 5, 5, null)]
    [InlineData(96, 180, 10, 0, 0x4D00)]
    public void DirectionAt_IsFromTheCellOfTheOneWhoMoves(int x, int y, int row, int column, int? expected) =>
        Assert.Equal((ushort?)expected, Ultima4Game.DirectionAt(new Point(x, y), (row, column)));
}
