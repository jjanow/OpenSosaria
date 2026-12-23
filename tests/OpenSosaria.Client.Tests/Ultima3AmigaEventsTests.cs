using OpenSosaria.Core;

namespace OpenSosaria.Client.Tests;

/// <summary>See docs/re/ultima3/amiga-overlays.md.</summary>
public sealed class Ultima3AmigaEventsTests
{
    private const byte Transition = 0xFC, Blast = 0xFB;
    private const int DosPatterns = 21;

    /// <summary>What the session reports for a healer's treatment, a shrine's blessing or the ending.</summary>
    internal static Ultima3Event[]? Reported(string name, int member, bool sound = true)
    {
        Ultima3Event[]? all = name switch
        {
            "treatment" =>
            [
                new Ultima3InvertViewEvent(), new Ultima3FlashMemberEvent(member),
                new Ultima3SoundEvent(Transition, 0, Ultima3Occasion.Treated),
                new Ultima3FlashMemberEvent(member), new Ultima3InvertViewEvent()
            ],
            "shrine" =>
            [
                new Ultima3FlashMemberEvent(member), new Ultima3InvertViewEvent(),
                new Ultima3SoundEvent(Transition, 0, Ultima3Occasion.Blessed),
                new Ultima3InvertViewEvent(), new Ultima3FlashMemberEvent(member)
            ],
            "ending" =>
            [
                .. Enumerable.Range(0, DosPatterns).SelectMany(_ => new Ultima3Event[] { new Ultima3SoundEvent(Blast), new Ultima3ViewPatternEvent(1, 2) }),
                new Ultima3ClearViewEvent()
            ],
            _ => null
        };
        return sound ? all : all?.Where(value => value is not Ultima3SoundEvent).ToArray();
    }

    [Fact]
    public void AShrineSoundsBeforeAndAfterTheViewTurnsOver()
    {
        var shown = Ultima3AmigaEvents.Translate(Reported("shrine", 1)!).ToArray();
        Assert.Collection(shown,
            value => Assert.IsType<Ultima3FlashMemberEvent>(value),
            value => Assert.Equal(0x0D, Ultima3AmigaSound.EffectFor(Assert.IsType<Ultima3SoundEvent>(value))),
            value => Assert.IsType<Ultima3InvertViewEvent>(value),
            value => Assert.Equal(new Ultima3AmigaEffectEvent(0x11), value),
            value => Assert.IsType<Ultima3InvertViewEvent>(value),
            value => Assert.IsType<Ultima3FlashMemberEvent>(value));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATreatmentLeavesTheViewUpright(bool sound) =>
        Assert.Single(Ultima3AmigaEvents.Translate(Reported("treatment", 2, sound)!).OfType<Ultima3InvertViewEvent>());

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheEndingTurnsTheViewOverTwentyTimes(bool sound)
    {
        var shown = Ultima3AmigaEvents.Translate(Reported("ending", 0, sound)!).ToArray();
        Assert.Equal(20, shown.OfType<Ultima3InvertViewEvent>().Count());
        Assert.Empty(shown.OfType<Ultima3ViewPatternEvent>());
        Assert.Equal(sound ? 20 : 0, shown.OfType<Ultima3AmigaEffectEvent>().Count());
        Assert.IsType<Ultima3ClearViewEvent>(shown[^1]);
    }

    [Fact]
    public void OtherEventsStayAsTheyAre()
    {
        Ultima3Event[] trap = [new Ultima3FlashMemberEvent(0), new Ultima3SoundEvent(Blast), new Ultima3FlashMemberEvent(0), new Ultima3InvertViewEvent()];
        Assert.Equal(trap, Ultima3AmigaEvents.Translate(trap));
    }
}
