namespace OpenSosaria.Core.Tests;

public sealed class ApplesoftRandomTests
{
    [Fact]
    public void ZeroReadsColdStateWithoutAdvancing()
    {
        var random = new ApplesoftRandom();

        Assert.Equal(0x804fc752fful, random.State);
        Assert.Equal(Math.ScaleB(0xcfc752ffu, -32), random.Rnd(0));
        Assert.Equal(0x804fc752fful, random.State);

        random.Rnd();
        Assert.Equal(0x80791f8194ul, random.State);
    }

    [Theory]
    [InlineData(-123, 0x6876870000ul, 0x7f4b1ecb5dul)]
    [InlineData(-5.25, 0x6828830000ul, 0x7c7a366ee8ul)]
    [InlineData(-4294967295d, 0x8100000000ul, 0x7f5088f56bul)]
    public void NegativeArgumentRecreatesRomSequence(double seed, ulong seededState, ulong nextState)
    {
        var random = new ApplesoftRandom();

        var first = random.Rnd(seed);
        Assert.Equal(seededState, random.State);
        Assert.Equal(first, random.Rnd(0));
        var next = random.Rnd(2);
        Assert.Equal(nextState, random.State);

        Assert.Equal(first, random.Rnd(seed));
        Assert.Equal(next, random.Rnd());
    }

    [Fact]
    public void ReseedCanRoundUpToOne()
    {
        var random = new ApplesoftRandom();

        Assert.Equal(1, random.Rnd(-4294967295d));
        Assert.Equal(1, new ApplesoftRandom(random.State).Rnd(0));
    }

    [Theory]
    [InlineData(0ul)]
    [InlineData(0x2300000000ul)]
    public void AddendDominatesVerySmallStates(ulong state)
    {
        var random = new ApplesoftRandom(state);

        random.Rnd();
        Assert.Equal(0x7e02c51aa2ul, random.State);
    }

    [Fact]
    public void PackedStateResumesTheRomSequence()
    {
        var random = new ApplesoftRandom();
        random.Rnd(-123);
        for (var draw = 0; draw < 6; draw++)
        {
            random.Rnd();
        }
        Assert.Equal(0x7f262fa36ful, random.State);

        var resumed = new ApplesoftRandom(random.State);
        for (var draw = 6; draw < 1000; draw++)
        {
            resumed.Rnd();
        }
        Assert.Equal(0x7f73ec29a7ul, resumed.State);
    }
}
