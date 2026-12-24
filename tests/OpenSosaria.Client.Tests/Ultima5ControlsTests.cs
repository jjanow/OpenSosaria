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
            if (input is not (Ultima5Input.AnyKey or Ultima5Input.Choice or Ultima5Input.YesNo))
                Assert.Contains(offered, choice => choice.Key is Ultima5Keys.Escape or Ultima5Keys.Space);
        }
        Assert.Contains(Ultima5Choices.For(Ultima5Wait.Key, Ultima5Input.Command, "", 2, false), choice => choice.Key == 'z');
        Assert.Contains(Ultima5Choices.For(Ultima5Wait.Key, Ultima5Input.YesNo, "", 2, false), choice => choice.Key == 'n');
        Assert.Contains(Ultima5Choices.For(Ultima5Wait.Key, Ultima5Input.Command, "", 2, false, inCorridor: true), choice => choice is { Label: "left", Key: Ultima5Keys.Left });
        Assert.Empty(Ultima5Choices.For(Ultima5Wait.None, Ultima5Input.Command, "", 2, false));
    }

    /// <summary>A choice offers what its question takes and nothing else, so that one can leave and no prompt is dead.</summary>
    [Theory]
    [InlineData(Ultima5Input.Choice, "BS ", "b,s,space")]
    [InlineData(Ultima5Input.Choice, "FS\u001b", "f,s,escape")]
    [InlineData(Ultima5Input.YesNo, "", "y,n")]
    [InlineData(Ultima5Input.YesNo, "YN ", "y,n,space")]
    [InlineData(Ultima5Input.List, "\u0101\u0102", "to-left,to-right,up,down,page-up,page-down,space,escape")]
    [InlineData(Ultima5Input.List, "", "up,down,page-up,page-down,enter,space,escape")]
    [InlineData(Ultima5Input.Direction, "", "north,south,east,west,space")]
    public void A_question_offers_the_keys_it_takes(Ultima5Input input, string keys, string expected) =>
        Assert.Equal(expected, string.Join(',', Ultima5Choices.For(Ultima5Wait.Key, input, keys, members: 2, capitals: false).Select(choice => choice.Label)));

    /// <summary>While the cross moves a mark, the gamepad's button takes what is marked and not the first prompt.</summary>
    [Fact]
    public void The_button_takes_what_is_marked()
    {
        foreach (var input in (Ultima5Input[])[Ultima5Input.List, Ultima5Input.Member, Ultima5Input.Aim])
        {
            Assert.Equal(Ultima5Keys.Enter, Ultima5Choices.FirstKey(input, ""));
            Assert.Contains(Ultima5Choices.For(Ultima5Wait.Key, input, "", members: 2, capitals: false), choice => choice.Key == Ultima5Keys.Enter);
        }
        Assert.Null(Ultima5Choices.FirstKey(Ultima5Input.YesNo, ""));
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

    /// <summary>However a sound is cut into passages, no part of a sample is lost where two of them meet.</summary>
    [Fact]
    public void Passages_join_without_loss()
    {
        const int parts = 1000;
        const double length = 0.0123456 / 7;
        var (wave, clocks) = (new Ultima5SquareWave(), Ultima5Speaker.ClocksOf(440));
        byte[] joined = [.. Enumerable.Range(0, parts).SelectMany(_ => Ultima5Speaker.Synthesize([new(clocks, length)], wave))];
        var whole = Ultima5Speaker.Synthesize([new(clocks, length * parts)], new());
        Assert.InRange(joined.Length - whole.Length, -2, 2);
        for (var i = 0; i + 1 < Math.Min(joined.Length, whole.Length); i += 2)
            Assert.InRange(BitConverter.ToInt16(joined, i) - BitConverter.ToInt16(whole, i), -8, 8);
    }

    /// <summary>A noise switches the speaker on before it sets its first count, so half a wave of the sound before comes first.</summary>
    [Fact]
    public void A_noise_begins_with_half_a_wave_of_the_last_count()
    {
        var wave = new Ultima5SquareWave();
        Ultima5Sound[] sounds = [new(2000, 0.01), new(Ultima5Sound.Off, 0.01), new(Ultima5Sound.Last, 0), new(200, 0.01)];
        Ultima5Speaker.Synthesize(sounds[..2], wave);
        var samples = Ultima5Speaker.Synthesize(sounds[2..], wave);
        var levels = Enumerable.Range(0, samples.Length / 2).Select(i => BitConverter.ToInt16(samples, i * 2)).ToArray();
        const double half = 1000.0 / 1193182 * PcSpeaker.SampleRate;
        Assert.InRange(levels.TakeWhile(level => level == levels[0]).Count(), (int)half - 2, (int)half + 1);
    }

    [Theory]
    [InlineData(new string[0], 0, null)]
    [InlineData(new[] { "--cga-presentation" }, 2, null)]
    [InlineData(new[] { "--ultima4", "saves" }, 0, "saves")]
    [InlineData(new[] { "--ultima4", "saves", "--tandy-presentation" }, 3, "saves")]
    [InlineData(new[] { "--fmtowns-presentation" }, 4, null)]
    [InlineData(new[] { "--fmtowns-font", "font" }, 0, null, "font")]
    [InlineData(new[] { "--ultima4", "saves", "--fmtowns-presentation", "--fmtowns-font", "font" }, 4, "saves", "font")]
    public void Options_are_read(string[] options, int presentation, string? folder, string? font = null)
    {
        Assert.True(Program.TryReadUltima5Options(options, out var read, out var ultima4Folder, out var townsFont));
        Assert.Equal(((Ultima5PresentationChoice)presentation, folder, font), (read, ultima4Folder, townsFont));
    }
}
