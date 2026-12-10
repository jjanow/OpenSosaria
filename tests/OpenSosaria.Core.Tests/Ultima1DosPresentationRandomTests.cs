namespace OpenSosaria.Core.Tests;

public sealed class Ultima1DosPresentationRandomTests
{
    // The generator's cycle through state 0 is 63,331 states long (docs/re/ultima1/dos-title.md, "Castle").
    private const int CycleLength = 63_331;

    [Fact]
    public void PennantFramesFollowTheProgramsRangeRule()
    {
        // The first castle intervals' (left, right) pairs, as DOSBox-X showed them: (1,1), (2,1), (0,2), (2,1).
        var random = new Ultima1DosPresentationRandom(0);
        Assert.Equal([1, 1, 2, 1, 0, 2, 2, 1], Enumerable.Range(0, 8).Select(_ => random.PennantFrame()));

        var counts = new int[3];
        random = new Ultima1DosPresentationRandom(0);
        for (var i = 0; i < CycleLength; i++)
            counts[random.PennantFrame()]++;

        // Frame 0 takes 384 of every 1,024 generator values, not a third.
        Assert.Equal([23_759, 19_774, 19_798], counts);
    }

    [Fact]
    public void CreatureFlickerFollowsTheProgramsRangeRule()
    {
        var random = new Ultima1DosPresentationRandom(0);
        Assert.Equal([true, false, false, false, true, false, false, true],
            Enumerable.Range(0, 8).Select(_ => random.CreatureFlicker()));

        random = new Ultima1DosPresentationRandom(0);
        var flickers = Enumerable.Range(0, CycleLength).Count(_ => random.CreatureFlicker());
        Assert.Equal(31_349, flickers);
    }
}
