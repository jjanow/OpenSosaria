using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

/// <summary>Where magic departs from the DOS program, which hangs or damages the saved game there. On invented data.</summary>
public class Ultima5MagicTests
{
    private const int Sleep = 1, InFight = 0xFF, Violet = 5;

    private static Ultima5Session Begin(byte location, params string[] texts)
    {
        var session = new Ultima5Session(new Ultima5MemoryFiles([]), new(texts.ToDictionary(name => name, name => name[..1])), new(new Dictionary<string, byte[]>()), new Ultima5Random(1));
        session.State.Location = location;
        return session;
    }

    [Fact]
    public void CloudWithoutDirectionEnds()
    {
        // A turn of the waiting loop would draw the view, which needs tables. The key comes at once.
        var session = Begin(InFight, "cast-direction", "cast-pass");
        session.State.Acting = 0;
        session.Start(async () => await session.RunMagic("cloud", [Violet, Sleep, 0]));
        session.Press(' ');
        Assert.Equal(Ultima5Wait.None, session.Waiting);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void SceptreLeavesSavedGameAloneOutsideDungeons(byte location)
    {
        var session = Begin(location);
        session.State.Dungeon.Fill(0x81);
        var before = session.State.Save.ToArray();
        session.Start(async () => Assert.Equal((int)Ultima5Session.MagicResult.Failed, await session.RunMagic("dispel", [0])));
        Assert.Equal(before, session.State.Save);
    }
}
