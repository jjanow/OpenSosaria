using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using OpenSosaria.Core;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima5ControlsTests
{
    [Theory]
    [InlineData(Keys.A, false, false, false, 0x61)]
    [InlineData(Keys.A, true, false, false, 0x41)]
    [InlineData(Keys.A, false, true, false, 1)]
    [InlineData(Keys.D7, false, false, false, 0x37)]
    [InlineData(Keys.NumPad7, false, false, true, 0x37)]
    [InlineData(Keys.NumPad7, false, false, false, 0x1D3)]
    [InlineData(Keys.NumPad8, true, false, true, 0x103)]
    [InlineData(Keys.NumPad5, false, false, false, null)]
    [InlineData(Keys.PageDown, false, false, false, 0x1D6)]
    [InlineData(Keys.F1, false, false, false, null)]
    public void Keys_are_those_of_the_program(Keys key, bool shift, bool control, bool numLock, int? expected) =>
        Assert.Equal((ushort?)expected, Ultima5ClientKeys.ForKey(key, shift, control, alt: false, capsLock: false, numLock));

    [Theory]
    [InlineData(96, 20, 0x103)]
    [InlineData(96, 170, 0x104)]
    [InlineData(20, 90, 0x101)]
    [InlineData(170, 100, 0x102)]
    [InlineData(96, 96, null)]
    [InlineData(200, 96, null)]
    public void A_click_on_the_view_gives_a_direction(int x, int y, int? expected) =>
        Assert.Equal((ushort?)expected, Ultima5Game.DirectionAt(new Point(x, y), (5, 5)));

    /// <summary>Every wait can be answered with the prompts alone, whatever it expects.</summary>
    [Fact]
    public void Each_wait_offers_what_answers_it()
    {
        foreach (var input in Enum.GetValues<Ultima5Input>())
        {
            var offered = Ultima5Choices.For(Ultima5Wait.Key, input, "yn", members: 2, capitals: false);
            Assert.NotEmpty(offered);
            Assert.Equal(offered.Length, offered.Select(choice => choice.Label).Distinct().Count());
            if (input is not (Ultima5Input.AnyKey or Ultima5Input.Command))
                Assert.Contains(offered, choice => choice.Key == Ultima5Keys.Escape);
        }
        Assert.Contains(Ultima5Choices.For(Ultima5Wait.Key, Ultima5Input.Command, "", 2, false), choice => choice.Key == 'z');
        Assert.Contains(Ultima5Choices.For(Ultima5Wait.Key, Ultima5Input.YesNo, "", 2, false), choice => choice.Key == 'n');
        Assert.Contains(Ultima5Choices.For(Ultima5Wait.Key, Ultima5Input.Command, "", 2, false, inCorridor: true), choice => choice is { Label: "left", Key: Ultima5Keys.Left });
        Assert.Empty(Ultima5Choices.For(Ultima5Wait.None, Ultima5Input.Command, "", 2, false));
    }

    [Fact]
    public void A_tone_has_its_frequency_and_goes_on_between_passages()
    {
        var wave = new Ultima5SquareWave();
        Ultima5Sound[] half = [new(Ultima5Speaker.ClocksOf(1000), 0.25)];
        byte[] samples = [.. Ultima5Speaker.Synthesize(half, wave), .. Ultima5Speaker.Synthesize(half, wave)];
        var levels = Enumerable.Range(0, samples.Length / 2).Select(i => BitConverter.ToInt16(samples, i * 2)).ToArray();
        var middle = levels.Max() / 2;
        var rises = levels.Zip(levels.Skip(1)).Count(pair => pair.First < middle && pair.Second >= middle);
        Assert.InRange(rises, 498, 502);
    }

    [Theory]
    [InlineData(new string[0], 0, null)]
    [InlineData(new[] { "--cga-presentation" }, 2, null)]
    [InlineData(new[] { "--ultima4", "saves" }, 0, "saves")]
    [InlineData(new[] { "--ultima4", "saves", "--tandy-presentation" }, 3, "saves")]
    public void Options_are_read(string[] options, int presentation, string? folder)
    {
        Assert.True(Program.TryReadUltima5Options(options, out var read, out var ultima4Folder));
        Assert.Equal(((Ultima5PresentationChoice)presentation, folder), (read, ultima4Folder));
    }
}
