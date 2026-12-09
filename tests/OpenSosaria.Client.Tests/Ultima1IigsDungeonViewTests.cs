using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public class Ultima1IigsDungeonViewTests
{
    private const int Width = Ultima1IigsDungeon.ScreenWidth;
    private const int Rat = 3;

    // A north-south corridor three cells long, closed at the north end; x, y index the rows below.
    private static readonly string[] Corridor =
    [
        "###",
        "#.#",
        "#.#",
        "#.#",
        "###"
    ];

    [Fact]
    public void TheEndWallIsDrawnAtItsProjectedDistance()
    {
        var screen = Draw(Corridor, 1, 3, []);

        // The wall face three cells ahead spans x 112-143 and y 56-71 in the viewport.
        for (var x = 112; x <= 143; x++)
        {
            Assert.Equal(Ultima1IigsDungeon.LineColour, Pixel(screen, x, 56));
            Assert.Equal(Ultima1IigsDungeon.LineColour, Pixel(screen, x, 71));
        }
        Assert.Equal(0, Pixel(screen, 128, 64));
        Assert.Equal(0, Pixel(screen, 100, 64));
    }

    [Fact]
    public void SideWallsStepTheShorterAxisWhenTheRemainderReachesTheLongerLength()
    {
        var screen = Draw(Corridor, 1, 3, []);

        // The near left wall's top edge runs from (0, 0) to (64, 32): x walks, y follows every second step.
        (int X, int Y)[] expected = [(0, 0), (1, 1), (2, 1), (3, 2), (4, 2), (63, 32), (64, 32)];
        Assert.All(expected, point => Assert.Equal(Ultima1IigsDungeon.LineColour, Pixel(screen, point.X, point.Y)));
        Assert.Equal(0, Pixel(screen, 1, 0));
        Assert.Equal(0, Pixel(screen, 2, 2));
    }

    [Fact]
    public void AVisibleCreatureIsDrawnOverTheLinesAndEndsTheView()
    {
        var pictures = Pictures();
        var screen = new byte[Width * Ultima1IigsDungeon.ScreenHeight];
        var view = Ultima1IigsDungeonView.Draw(screen, Reader(Corridor, (1, 2, Rat)), 1, 3, 0, -1, pictures);

        Assert.Equal(Rat, view.Palette);
        Assert.Equal(7, Pixel(screen, 1, 1)); // the creature's opaque pixel covers the side wall
        Assert.Equal(Ultima1IigsDungeon.LineColour, Pixel(screen, 2, 1)); // its untouched pixel keeps the line
        Assert.Equal(0, Pixel(screen, 128, 56)); // the end wall behind the creature is not drawn
    }

    [Fact]
    public void TheInvisibleSeekerIsLookedPast()
    {
        var screen = new byte[Width * Ultima1IigsDungeon.ScreenHeight];
        var view = Ultima1IigsDungeonView.Draw(screen,
            Reader(Corridor, (1, 2, Ultima1IigsDungeon.InvisibleSeeker)), 1, 3, 0, -1, Pictures());

        Assert.Equal(-1, view.Palette);
        Assert.Equal(Ultima1IigsDungeon.LineColour, Pixel(screen, 128, 56));
    }

    [Fact]
    public void ALadderSeenEdgeOnIsOneUprightAtTheCentre()
    {
        string[] hall =
        [
            "#####",
            "#.v.#",
            "#####"
        ];
        var screen = new byte[Width * Ultima1IigsDungeon.ScreenHeight];
        Ultima1IigsDungeonView.Draw(screen, Reader(hall), 1, 1, 1, 0, null);

        // The ladder one cell east spans the near floor row 91 up to its ceiling mirror, 36.
        for (var y = 36; y <= 91; y++)
            Assert.Equal(Ultima1IigsDungeon.LineColour, Pixel(screen, 127, y));
    }

    private static byte Pixel(byte[] screen, int x, int y) =>
        screen[(y + Ultima1IigsDungeon.ViewTop) * Width + x + Ultima1IigsDungeon.ViewLeft];

    private static byte[] Draw(string[] rows, int x, int y, IReadOnlyList<IReadOnlyList<Ultima1IigsDungeonFrame>>? pictures)
    {
        var screen = new byte[Width * Ultima1IigsDungeon.ScreenHeight];
        Ultima1IigsDungeonView.Draw(screen, Reader(rows), x, y, 0, -1, pictures);
        return screen;
    }

    private static Func<int, int, Ultima1IigsDungeonCell> Reader(string[] rows, (int X, int Y, int Type)? creature = null) =>
        (x, y) =>
        {
            if (y < 0 || y >= rows.Length || x < 0 || x >= rows[y].Length)
                return new(Ultima1IigsDungeon.Wall, -1);
            var code = rows[y][x] switch
            {
                '#' => Ultima1IigsDungeon.Wall,
                'v' => Ultima1IigsDungeon.LadderDown,
                _ => Ultima1IigsDungeon.Open
            };
            return new(code, creature is { } c && c.X == x && c.Y == y ? c.Type : -1);
        };

    // Every picture is a two-pixel frame at screen (33, 17), on the near left wall's top edge:
    // one opaque pixel and one left untouched.
    private static IReadOnlyList<IReadOnlyList<Ultima1IigsDungeonFrame>> Pictures() =>
        Enumerable.Range(0, Ultima1IigsDungeon.SpriteCount).Select(_ =>
            (IReadOnlyList<Ultima1IigsDungeonFrame>)Enumerable.Range(0, Ultima1IigsDungeon.SpriteDistances)
                .Select(_ => new Ultima1IigsDungeonFrame(33, 17, 2, 1, new byte[] { 7, Ultima1IigsDungeon.Untouched }))
                .ToArray()).ToArray();
}
