using OpenSosaria.Core;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima2Pc98SurfaceTests
{
    private const byte Grass = 0x08;
    private const byte Floor = 0x70;
    private const byte LetterI = 0xA0;
    private const byte LetterA = 0x80;
    private const byte Guard = 0x60;
    private const byte Merchant = 0x68;

    [Fact]
    public void EverySecondPassAnimatesStartingWithTheFirst()
    {
        var animation = new Ultima2Pc98SurfaceAnimation(() => true);
        var view = View([]);
        Assert.Equal(0, animation.Rotation);
        int[] expected = [1, 1, 2, 2, 3];
        Assert.Equal(expected, expected.Select(_ => { animation.Poll(view); return animation.Rotation; }));
        for (var pass = 0; pass < 58; pass++)
            animation.Poll(view);
        Assert.Equal(0, animation.Rotation);
    }

    [Fact]
    public void GuardsAlternateOthersRollAndATurnRestoresTheFirstFrame()
    {
        var roll = false;
        var animation = new Ultima2Pc98SurfaceAnimation(() => roll);
        var view = View([(30, 32, Guard), (34, 32, Merchant)], actors: [Actor(30, 32, Guard, 3), Actor(34, 32, Merchant, 3)]);
        animation.Poll(view);
        Assert.True(animation.SecondFrame(7, 4));
        Assert.False(animation.SecondFrame(11, 4));
        Assert.False(animation.SecondFrame(9, 4));
        roll = true;
        animation.Poll(view);
        Assert.False(animation.SecondFrame(11, 4));
        animation.Poll(view);
        Assert.False(animation.SecondFrame(7, 4));
        Assert.True(animation.SecondFrame(11, 4));
        Assert.True(animation.SecondFrame(9, 4)); // The player's own figure moves too.
        animation.Redraw(view);
        Assert.False(animation.SecondFrame(11, 4));
    }

    [Fact]
    public void AFigureOutsideTheActorTableStaysStill()
    {
        var animation = new Ultima2Pc98SurfaceAnimation(() => true);
        var view = View([(34, 32, Merchant), (34, 31, Floor)]);
        animation.Poll(view);
        Assert.False(animation.SecondFrame(11, 4));
        Assert.Equal(new Ultima2Pc98SurfaceCell(6, 0, 68, true), Ultima2Pc98SurfaceTiles.At(view, 11, 4));
    }

    [Fact]
    public void LiveMeasurementsMatchTheTimeOfAnAnimatedPass()
    {
        // MAME PC-9801RS: 160 plain and 9 shore cells and the player took about 60 ms.
        var animation = new Ultima2Pc98SurfaceAnimation(() => false);
        var time = animation.Poll(View([], fill: 0));
        Assert.InRange(time.TotalMilliseconds, 53, 56); // 170 plain, one masked, the player.
        Assert.Equal(TimeSpan.Zero, animation.Poll(View([], fill: 0)));
        Assert.InRange(Ultima2Pc98SurfaceAnimation.InputWait.TotalMilliseconds, 165.2, 165.5);
    }

    [Fact]
    public void TheLetterIWithoutASignBesideItIsALockedDoor()
    {
        var view = View([(30, 32, LetterI), (34, 32, LetterI), (35, 32, LetterA), (34, 33, LetterA)]);
        Assert.Equal(51, Ultima2Pc98SurfaceTiles.At(view, 7, 4).Ground);
        Assert.Equal(24, Ultima2Pc98SurfaceTiles.At(view, 11, 4).Ground);
    }

    [Theory]
    [InlineData(0, 72)]
    [InlineData(132, 70)]
    public void TheRulerPictureFollowsTheActorSelector(byte selector, int record)
    {
        var view = View([(34, 32, 0x6C)], actors: [Actor(34, 32, 0x6C, selector)]);
        Assert.Equal(record, Ultima2Pc98SurfaceTiles.At(view, 11, 4).Actor);
    }

    [Theory]
    [InlineData(0x54, 45)] // Armour is a shield.
    [InlineData(0x58, 44)] // Weapons are a sword.
    [InlineData(0xC0, 43)] // A time door replaces its ground.
    public void PicturesWithoutGroundAreDrawnAlone(byte tile, int record) =>
        Assert.Equal(new Ultima2Pc98SurfaceCell(record, 0, 0),
            Ultima2Pc98SurfaceTiles.At(View([(34, 32, tile)], doorGround: 0), 11, 4));

    [Fact]
    public void ThePlayerShowsTheProfessionTheVehicleOrSleep()
    {
        Assert.Equal(78, Ultima2Pc98SurfaceTiles.At(View([], profession: 2), 9, 4).Actor);
        Assert.Equal(47, Ultima2Pc98SurfaceTiles.At(View([], center: 0x24, profession: 2), 9, 4).Actor);
        Assert.Equal(50, Ultima2Pc98SurfaceTiles.At(View([], asleep: true), 9, 4).Actor);
    }

    [Fact]
    public void ASettlementShowsGrassBeyondItsEdgeAndNoShoreThere()
    {
        var view = View([], fill: 0, x: 0, y: 0);
        Assert.Equal(new Ultima2Pc98SurfaceCell(2, 0, 0), Ultima2Pc98SurfaceTiles.At(view, 8, 4));
        Assert.Equal(0, Ultima2Pc98SurfaceTiles.At(view, 9, 4).Coast);
        var outdoors = View([(63, 0, Grass)], fill: 0, x: 0, y: 0, wraps: true);
        Assert.NotEqual(0, Ultima2Pc98SurfaceTiles.At(outdoors, 9, 4).Coast);
    }

    private static Ultima2SurfaceActor Actor(byte x, byte y, byte tile, byte selector) =>
        new(x, y, 10, tile, Grass, selector, 0, 0);

    private static Ultima2SurfaceView View((int X, int Y, byte Tile)[] cells, byte fill = Grass, int x = 32, int y = 32,
        bool wraps = false, byte center = 0x78, byte doorGround = Grass, int profession = 0, bool asleep = false,
        Ultima2SurfaceActor[]? actors = null)
    {
        var map = Enumerable.Repeat(fill, 4096).ToArray();
        foreach (var cell in cells)
            map[cell.Y * 64 + cell.X] = cell.Tile;
        return Ultima2SurfaceView.Build(map, (x, y), wraps, center, doorGround, actors ?? [], 0, profession, asleep);
    }
}
