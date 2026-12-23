using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>
/// The screen of EXODUS.COM: the frame, the eleven by eleven view, four status boxes and the text window. See
/// docs/re/ultima3/game-screen.md.
/// </summary>
internal class Ultima3Hud(Ultima3Screen screen, Ultima3Text text)
{
    internal const int ViewSize = 11, ViewLeft = 8, ViewPixels = ViewSize * Ultima3Tiles.Size;
    protected const int Cell = Ultima3Screen.CellSize;
    private const int FrameColumns = 24, FrameRows = 24, LastColumn = 39, BoxLastRow = 16;
    protected const int BoxRows = 4, TextColumn = 24, TextRow = 17, NumberColumn = 31;
    private const int TextColumns = 16;
    protected const byte Cursor = 0x1E, LeftCap = 0x10, RightCap = 0x11, Blank = (byte)' ';
    protected const int PlanCell = 2;
    private const int PlanLeft = 32, PlanTop = 32;
    protected const int DungeonPlanColumn = 4, DungeonPlanRow = 4;
    private static readonly string[] facings = ["dungeon-north", "dungeon-east", "dungeon-south", "dungeon-west"];
    private int column, row;

    protected Ultima3Screen Screen => screen;
    protected Ultima3Text Text => text;
    protected int CursorColumn => column;
    protected int CursorRow => row;
    /// <summary>The rows of the text window. The original's last row is left black.</summary>
    protected virtual int TextRows => 7;
    private int TextLine => TextRow + TextRows - 1;
    /// <summary>The row of the frame's foot, with the wind or the facing.</summary>
    protected virtual int FootRow => FrameRows - 1;

    /// <summary>Clears the screen and draws the frame and the box numbers. The next text starts on a new line.</summary>
    internal virtual void DrawFrame()
    {
        Restart();
        for (var index = 0; index < FrameRows; index++)
        {
            screen.FrameCell(0, index);
            screen.FrameCell(FrameColumns - 1, index);
            screen.FrameCell(index, 0);
            screen.FrameCell(index, FrameRows - 1);
        }
        for (var line = 0; line <= BoxLastRow; line++)
            screen.FrameCell(LastColumn, line);
        for (var line = 0; line <= BoxLastRow; line += BoxRows)
            for (var x = FrameColumns; x <= LastColumn; x++)
                screen.FrameCell(x, line);
        for (var member = 0; member < Ultima3Party.MaximumMembers; member++)
            Write(30, member * BoxRows, $"{(char)LeftCap}{member + 1}{(char)RightCap}");
    }

    protected void Restart()
    {
        screen.Clear();
        (column, row) = (0, 0);
    }

    /// <summary>
    /// Writes in the text window. The last column is filled without moving the cursor on, so what follows in another
    /// call starts there, as in the original.
    /// </summary>
    internal void Print(string value)
    {
        var at = column;
        if (row < TextRow || at < TextColumn)
            at = NewLine();
        foreach (var character in value)
        {
            if (character == '\n')
            {
                at = NewLine();
                continue;
            }
            if (at > LastColumn)
                at = NewLine();
            screen.Character(at, row, (byte)character);
            column = Math.Min(++at, LastColumn);
        }
    }

    /// <summary>
    /// Writes characters one by one. After the last column the cursor goes to the row below, where the next text starts a
    /// new line of its own accord; a line feed here starts just one. A backspace moves it back.
    /// </summary>
    internal void Type(string value)
    {
        foreach (var character in value)
        {
            if (character == '\n')
            {
                NewLine();
                continue;
            }
            var step = character == '\b' ? -1 : 1;
            if (step > 0)
                screen.Character(column, row, (byte)character);
            var at = row * (LastColumn + 1) + column + step;
            (row, column) = (at / (LastColumn + 1), at % (LastColumn + 1));
        }
    }

    private int NewLine()
    {
        screen.Scroll(TextColumn, TextRow, TextColumns, TextRows);
        (column, row) = (TextColumn, TextLine);
        return column;
    }

    /// <summary>The pointer at the text cursor while a key is awaited. A space replaces it when one comes.</summary>
    internal virtual void ShowCursor(bool shown)
    {
        if (row >= TextRow)
            screen.Character(column, row, shown ? Cursor : Blank);
    }

    internal virtual void DrawStatus(Ultima3Party party)
    {
        for (var member = 0; member < Ultima3Party.MaximumMembers; member++)
        {
            if (Ultima3StatusBox.For(party.Members[member], text) is not { } box)
                continue;
            var top = member * BoxRows + 1;
            Write((63 - box.Name.Length) / 2, top, box.Name);
            Write(38, top, box.Status.ToString());
            Write(25, top + 1, box.Magic);
            Write(25, top + 2, box.Health);
        }
    }

    internal virtual void DrawView(IReadOnlyList<byte> tiles) => screen.DrawTiles(tiles, ViewSize, ViewLeft, screen.ViewTop);
    internal void ClearView() => screen.Clear(ViewLeft, screen.ViewTop, ViewPixels, ViewPixels);
    internal virtual void InvertView() => screen.Invert(ViewLeft, screen.ViewTop, ViewPixels, ViewPixels);

    internal void CombineView(byte even, byte odd) =>
        screen.Combine(ViewLeft, screen.ViewTop, ViewPixels, ViewPixels, even, odd);

    /// <summary>
    /// Inverts a member's box inside the frame: rows 1 to 3 of its four, from column 24 to 38. Doing it again puts it
    /// back.
    /// </summary>
    internal virtual void InvertBox(int member) =>
        screen.Invert(TextColumn * Cell, (member * BoxRows + 1) * Cell, 15 * Cell, 3 * Cell);

    /// <summary>Inverts the member's number in the frame.</summary>
    internal virtual void InvertMark(int member) => screen.Invert(NumberColumn * Cell, member * BoxRows * Cell, Cell, Cell);

    /// <summary>The phases of Trammel and Felucca in the top of the frame.</summary>
    internal void DrawMoons(byte trammel, byte felucca) =>
        Write(8, 0, $"{(char)LeftCap}({trammel})({felucca}){(char)RightCap}");

    /// <summary>The wind's name in the foot of the frame, by its number.</summary>
    internal void DrawWind(int wind) => Write(6, FootRow, text[$"wind-{wind}"]);

    /// <summary>A lit dungeon, or black when there is no light.</summary>
    internal virtual void DrawDungeon(Ultima3DungeonView? dungeon)
    {
        ClearView();
        dungeon?.Paint((x, y, lit) => screen.Set(x, y, lit ? (byte)3 : (byte)0));
    }

    /// <summary>The level and the facing, in the top and the foot of the frame.</summary>
    internal virtual void DrawDungeonHeader(int level, int facing)
    {
        Write(9, 0, text["dungeon-level"] + (level + 1));
        Write(7, FootRow, DungeonHeading(facing));
    }

    protected string DungeonHeading(int facing) => text["dungeon-heading"] + text[facings[facing]];

    /// <summary>The gem's plan of a map of 64 by 64 raw cells, four pixels each.</summary>
    internal virtual void DrawPlan(Ultima3Map map)
    {
        const byte blue = 1, white = 3;
        ClearView();
        for (var y = 0; y < Ultima3Map.Width; y++)
        for (var x = 0; x < Ultima3Map.Width; x++)
        {
            switch (map[x, y])
            {
                case 0x00: break;
                case 0x04: Dot(1, x & 1, blue); break;
                case 0x08: Dot(1, 1, blue); break;
                case 0x0C: Dot(1, 0, blue); Dot(1, 1, blue); break;
                case 0x10 or 0x8C: Dot(0, 0, white); Dot(0, 1, white); Dot(1, 0, white); Dot(1, 1, white); break;
                case 0x20: Dot(0, 0, white); Dot(0, 1, white); break;
                default: Dot(0, 0, white); Dot(1, 0, white); break;
            }

            void Dot(int right, int down, byte color) =>
                screen.Set(PlanLeft + x * PlanCell + right, PlanTop + y * PlanCell + down, color);
        }
    }

    /// <summary>The next of the four pixels that blink where the party is on the plan.</summary>
    internal virtual void BlinkOnPlan(byte x, byte y, int turn)
    {
        var (right, down) = (turn & 3) switch { 0 => (0, 0), 1 => (1, 1), 2 => (1, 0), _ => (0, 1) };
        screen.Invert(PlanLeft + x * PlanCell + right, PlanTop + y * PlanCell + down, 1, 1);
    }

    /// <summary>The gem's plan of a dungeon level, a character a cell.</summary>
    internal virtual void DrawPlan(IReadOnlyList<byte> characters)
    {
        ClearView();
        for (var index = 0; index < characters.Count; index++)
            screen.Character(DungeonPlanColumn + index % Ultima3Dungeon.Size, DungeonPlanRow + index / Ultima3Dungeon.Size,
                characters[index]);
    }

    internal virtual void BlinkOnDungeonPlan(byte x, byte y, int turn) =>
        screen.Character(DungeonPlanColumn + x, DungeonPlanRow + y, turn % 2 == 0 ? (byte)'*' : Blank);

    internal virtual void Write(int left, int line, string value)
    {
        foreach (var character in value)
            screen.Character(left++, line, (byte)character);
    }
}
