using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>The game screen of the Amiga edition. See docs/re/ultima3/amiga-screen.md.</summary>
internal sealed class Ultima3AmigaHud(Ultima3AmigaScreen screen, Ultima3AmigaArt art, Ultima3Text text)
    : Ultima3Hud(screen, text)
{
    private const byte Red = 1, Green = 2, Magenta = 5, Blue = 8, White = 15;
    /// <summary>Where the dungeon view and the plan start.</summary>
    private const int PlanLeft = 30, PlanTop = 32;
    /// <summary>The DOS edition draws the dungeon two pixels further right.</summary>
    private const int DungeonShift = -2;
    /// <summary>Doors have their own entries after the walls. The first is the door the party stands in.</summary>
    private const int DoorEntries = 32;
    /// <summary>The marker of a plan changes about six times a second; the host asks once a frame of the monitor.</summary>
    private const int FramesPerBlink = 10;
    /// <summary>Pieces of the finished title that make the game's frame, and where they go.</summary>
    private static readonly (Ultima3AmigaRectangle From, int Left, int Top)[] frame =
    [
        (new(0, 0, 0x13F, 7), 0, 0), (new(0, 0xC0, 0xB7, 0xC7), 0, 0xC0), (new(0, 8, 7, 0xBF), 0, 8),
        (new(0x138, 8, 0x13F, 0x7F), 0x138, 8), (new(0x138, 7, 0x13F, 0xC7), 0xB8, 7),
        (new(0xBF, 0xC0, 0x13F, 0xC7), 0xBF, 0x80), (new(0xBF, 0xC0, 0x138, 0xC7), 0xBF, 0x60),
        (new(0xBF, 0xC0, 0x138, 0xC7), 0xBF, 0x40), (new(0xBF, 0xC0, 0x138, 0xC7), 0xBF, 0x20)
    ];
    /// <summary>The DOS edition's plan characters 1 to 6: a door, a secret door, a wall and the ladders.</summary>
    private static readonly (int Glyph, uint Ink)[] planGlyphs =
        [(' ', 0), (0x5F, 0x000000FF), (0x5E, 0x0000FFFF), (0x40, 0x0000FFFF), (0x5B, 0x00FF0000), (0x5C, 0x00FF00FF), (0x5D, 0x00FFFF00)];
    private const uint ThingInk = 0x00FFFFFF;
    private byte[]? covered;
    /// <summary>Draws the view again as it was drawn last.</summary>
    private Action redraw = () => { };

    protected override int TextRows => 8;
    protected override int FootRow => 24;

    internal override void DrawFrame()
    {
        Restart();
        foreach (var (from, left, top) in frame)
            screen.CopyRectangle(screen.Title, from, left, top);
        for (var member = 0; member < Ultima3Party.MaximumMembers; member++)
            Write(NumberColumn - 1, member * BoxRows, $"{(char)LeftCap}{member + 1}{(char)RightCap}");
    }

    /// <summary>Everything outside the text window stands in the frame.</summary>
    internal override void Write(int left, int line, string value) => screen.WriteInFrame(left, line, value);

    internal override void DrawStatus(Ultima3Party party)
    {
        screen.Ink = Ultima3AmigaScreen.GreenInk;
        base.DrawStatus(party);
        screen.Ink = Ultima3AmigaScreen.GoldInk;
    }

    /// <summary>The pointer moves on by a row each time it is shown.</summary>
    internal override void ShowCursor(bool shown)
    {
        if (shown)
            screen.TurnPointer();
        base.ShowCursor(shown);
    }

    /// <summary>The program leaves the outermost pixels of a rectangle as they are.</summary>
    internal override void InvertView() =>
        screen.Invert(ViewLeft + 1, screen.ViewTop + 1, ViewPixels - 1, ViewPixels - 1);

    /// <summary>Only the lowest plane changes. The view is drawn anew, which also undoes an inversion.</summary>
    internal override void InvertBox(int member)
    {
        Change(TextColumn * Cell, (member * BoxRows + 1) * Cell, 15 * Cell, 3 * Cell, Red);
        redraw();
    }

    internal override void DrawView(IReadOnlyList<byte> tiles)
    {
        redraw = () => base.DrawView(tiles);
        redraw();
    }

    /// <summary>Only the lowest plane changes.</summary>
    internal override void InvertMark(int member) => Change(NumberColumn * Cell, member * BoxRows * Cell, Cell, Cell, Red);

    private void Change(int left, int top, int width, int height, byte planes)
    {
        for (var y = top; y < top + height; y++)
        for (var x = left; x < left + width; x++)
            screen.Set(x, y, (byte)(screen.Pixels[y * Ultima3Screen.Width + x] ^ planes));
    }

    /// <summary>
    /// Walls are solid: red ahead and blue to the sides, the other way about when the party faces east or west. Doors,
    /// ladders and chests are white.
    /// </summary>
    internal override void DrawDungeon(Ultima3DungeonView? dungeon)
    {
        redraw = () => DrawDungeon(dungeon);
        ClearView();
        if (dungeon is null)
            return;
        foreach (var sight in dungeon.Sights)
        {
            if (sight.Wall is not { } entry)
            {
                for (var index = 0; index < sight.ShapeCount; index++)
                    dungeon.Paint(sight.FirstShape + index, (x, y, _) => screen.Set(x + DungeonShift, y, White));
                continue;
            }
            var row = art.Walls.AsSpan(entry * Ultima3DungeonWall.Length, Ultima3DungeonWall.Length);
            var side = row[^1] != 0 != ((dungeon.Facing & 1) != 0);
            var color = entry > DoorEntries ? White : side ? Blue : Red;
            foreach (var (column, top, foot) in Ultima3DungeonWall.Columns(row, 0))
                // A column has at least one row.
                for (var y = top; y < Math.Max(foot, top + 1); y++)
                {
                    var (left, line) = (PlanLeft + column, PlanTop + y);
                    screen.Set(left, line, entry == DoorEntries ? (byte)0 :
                        (byte)(screen.Pixels[line * Ultima3Screen.Width + left] | color));
                }
        }
    }

    internal override void DrawDungeonHeader(int level, int facing)
    {
        Write(8, 0, $"{(char)LeftCap}{Text["dungeon-level"]}{level + 1}{(char)RightCap}");
        Write(6, FootRow, (char)LeftCap + DungeonHeading(facing));
    }

    internal override void DrawPlan(Ultima3Map map)
    {
        const byte yellow = 11, brown = 4, lime = 10, gray = 14;
        ClearView();
        for (var y = 0; y < Ultima3Map.Width; y++)
        for (var x = 0; x < Ultima3Map.Width; x++)
            switch (map[x, y])
            {
                case 0x00: break;
                case 0x04: Dot(x, y, 1, x & 1, brown); break;
                case 0x08: Dot(x, y, 1, 1, Green); break;
                case 0x0C: Dot(x, y, 1, 0, lime); Dot(x, y, 1, 1, lime); break;
                case 0x10: Square(x, y, White); break;
                case 0x8C: Square(x, y, yellow); break;
                case 0x20: Dot(x, y, 0, 0, gray); Dot(x, y, 0, 1, gray); break;
                case 0x84: Dot(x, y, 0, 0, Red); Dot(x, y, 1, 0, Red); break;
                default: Dot(x, y, 0, 0, yellow); Dot(x, y, 1, 0, yellow); break;
            }
    }

    private void Dot(int x, int y, int right, int down, byte color) =>
        screen.Set(PlanLeft + x * PlanCell + right, PlanTop + y * PlanCell + down, color);

    private void Square(int x, int y, byte color)
    {
        for (var dot = 0; dot < PlanCell * PlanCell; dot++)
            Dot(x, y, dot % PlanCell, dot / PlanCell, color);
    }

    internal override void BlinkOnPlan(byte x, byte y, int turn) =>
        Square(x, y, turn / FramesPerBlink % 2 == 0 ? Magenta : (byte)0);

    internal override void DrawPlan(IReadOnlyList<byte> characters)
    {
        ClearView();
        for (var index = 0; index < characters.Count; index++)
        {
            var (glyph, ink) = characters[index] < planGlyphs.Length ? planGlyphs[characters[index]] : (characters[index], ThingInk);
            screen.Ink = ink;
            screen.Glyph(DungeonPlanColumn + index % Ultima3Dungeon.Size, DungeonPlanRow + index / Ultima3Dungeon.Size, glyph);
        }
        screen.Ink = Ultima3AmigaScreen.GoldInk;
    }

    internal override void BlinkOnDungeonPlan(byte x, byte y, int turn) =>
        base.BlinkOnDungeonPlan(x, y, turn / FramesPerBlink);

    /// <summary>The page about one character, over everything else. Without one, what it covered comes back.</summary>
    internal void ShowPage(Ultima3Character? member)
    {
        if (member is null)
        {
            if (covered is not null)
                screen.Copy(covered);
            covered = null;
            return;
        }
        covered = screen.Pixels.ToArray();
        Ultima3AmigaPageView.Draw(screen, art, member);
    }
}
