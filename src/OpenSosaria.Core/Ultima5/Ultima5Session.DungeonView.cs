namespace OpenSosaria.Core;

/// <summary>The view of a dungeon's corridor and what is loaded for it. See docs/re/ultima5/dungeon-view.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>What the program has loaded for the screen in a dungeon (bb17).</summary>
    [Flags]
    internal enum DungeonPictures : byte { None = 0, Corridor = 1, Tiles = 2, Recoloured = 4 }

    internal DungeonPictures Pictures { get; set; }
    /// <summary>The step of all fountains' water, 0 to 2 (2f26).</summary>
    internal byte FountainStep { get; set; }
    /// <summary>Whether what is drawn is held to the opening of the doorway that the party stands in (52c4).</summary>
    private bool isInDoorway;
    /// <summary>While the spell of sight works, walls, doors and the dark hide nothing.</summary>
    private bool seesThroughWalls;

    /// <summary>The looks of dungeons (6604).</summary>
    private const byte CaveLooks = 1, MineLooks = 2, CryptLooks = 3;
    /// <summary>Kinds of cells, by the upper half.</summary>
    private const int Corridor = 0, UpLadder = 0x10, DownLadder = 0x20, TwoWayLadder = 0x30, FountainCell = 0x50, PitCell = 0x60, FieldCell = 0x80, OddCell = 0x90,
        OpenRoom = 0xA0, WallCell = 0xB0, OddWall = 0xC0, HiddenDoor = 0xD0, DoorwayCell = 0xE0, RoomCell = 0xF0;
    /// <summary>How far one sees, the middle of the view, and its size but for the rows below the floor.</summary>
    private const int Sight = 4, CorridorMiddle = 0x60, CorridorTop = 14, CorridorBottom = 178, CorridorLeft = 16, CorridorRight = 175;

    /// <summary>
    /// The corridor's pictures take the place of the tiles (routine b32e), and both pages of the view are cleared.
    /// </summary>
    /// <param name="forgets">Whether what wandered here is gone.</param>
    internal void BeginDungeonView(bool forgets)
    {
        if (State.IsOutdoors)
            return;
        if (Pictures.HasFlag(DungeonPictures.Tiles))
            Draw(Ultima5Drawing.ReleaseTiles);
        Pictures = DungeonPictures.Corridor;
        if (forgets)
            ForgetWanderer();
        SetColour(Black);
        Fill(ViewLeft, ViewTop, ViewRight, ViewBottom);
        SelectPage(1);
        Fill(ViewLeft, ViewTop, ViewRight, ViewBottom);
        SelectPage(0);
    }

    /// <summary>The tiles take the place of the corridor's pictures (routine b3c0), with red grass and trees.</summary>
    internal void EndDungeonView()
    {
        const int recolours = 3;
        if (!Pictures.HasFlag(DungeonPictures.Recoloured))
            Draw(Ultima5Drawing.Effect, recolours);
        Pictures = DungeonPictures.Tiles | DungeonPictures.Recoloured;
    }

    /// <summary>The level and the direction in the frame (routine 83a2).</summary>
    private void ShowDungeonHeading()
    {
        const int column = 12, lowerFrame = 23;
        var window = WindowNumber;
        SelectWindow(WholeScreen);
        MoveCursor(0, column);
        PrintNumber(State.Floor + 1, 1);
        MoveCursor(lowerFrame, column);
        PrintText($"heading-{Facing}");
        SelectWindow(window);
    }

    /// <summary>The titles of the frame that the level and the direction stand in (routine 8502).</summary>
    private void DrawDungeonFrame()
    {
        SetColour(Blue);
        Fill(40, 0, 152, 7);
        Fill(48, 185, 152, 191);
        SetColour(White);
        Line(40, 7, 152, 7);
        Line(48, 184, 152, 184);
        WriteTitle(0, 10, () => PrintText("level-title"));
        WriteTitle(23, 6, () => PrintText("direction-title"));
    }

    /// <summary>The party, the corridor and the heading are shown anew (routine 9db0).</summary>
    internal void ShowCorridor()
    {
        ShowParty();
        DrawCorridor(true);
        CopyArea(1, CorridorLeft, CorridorTop, CorridorRight, CorridorBottom);
        SoundStep();
        ShowDungeonHeading();
    }

    /// <summary>
    /// Draws the corridor on the hidden page (routine 9c60): first the walls from near to far, up to one in front, then what stands in
    /// each cell from far to near.
    /// </summary>
    /// <param name="near">Whether the walls beside the party are drawn too. They do not change while it stands still.</param>
    internal void DrawCorridor(bool near)
    {
        Report(new Ultima5SceneEvent(Ultima5Scene.Dungeon, State.Location, State.Floor, State.X, State.Y, Facing));
        SelectPage(1);
        SetColour(Black);
        Fill(CorridorMiddle, CorridorTop, CorridorRight, CorridorBottom);
        isInDoorway = false;
        if (State.SpellLight == 0 && State.TorchLight == 0 && !seesThroughWalls)
            Fill(ViewLeft, ViewTop, ViewRight, ViewBottom);
        else
        {
            int distance = 0, x = State.X, y = State.Y;
            var ahead = StepTo(Facing);
            for (; distance < Sight && DrawFront(distance, y, x); distance++)
            {
                if (distance != 0 || near && SeenCell(y, x) != DoorwayCell)
                    for (var side = 0; side < 2; side++)
                    {
                        var aside = StepTo(Facing + (side == 0 ? 3 : 1));
                        DrawSide(distance, side, y + aside.Y, x + aside.X);
                    }
                (x, y) = (x + ahead.X, y + ahead.Y);
            }
            while (--distance >= 0)
            {
                (x, y) = (x - ahead.X, y - ahead.Y);
                DrawCellsThings(distance, y, x);
            }
        }
        SelectPage(0);
        isInDoorway = false;
        ObserveCorridor();
    }

    /// <summary>The step in a direction, 0 to 3 from the north round to the west (24d6, 24de).</summary>
    private static (int X, int Y) StepTo(int direction) => (direction & 3) switch { 0 => (0, -1), 1 => (1, 0), 2 => (0, 1), _ => (-1, 0) };

    /// <summary>A cell of this floor without the ladder above it (routine 92ac).</summary>
    private int SeenCell(int y, int x)
    {
        int cell = DungeonCell(State.Floor, y, x);
        if (seesThroughWalls && cell >= OpenRoom)
            return Corridor;
        return cell < OddCell ? cell & ~CeilingLadder : cell;
    }

    /// <summary>A wall in front (routine 96da), with a dripping stalactite, a sign or a skeleton's eyes.</summary>
    /// <returns>Whether one sees on. In a doorway one does, but only through its opening.</returns>
    private bool DrawFront(int distance, int y, int x)
    {
        const int here = 12, eyes = 0x5B, otherEye = 0x61;
        var cell = SeenCell(y, x);
        if (cell < OpenRoom)
            return true;
        var picture = distance == 0 ? here : rules.FrontWalls[(cell - OpenRoom) >> 4] + distance;
        DrawWall(0, picture);
        DrawWall(1, picture);
        var kind = cell & 0xF0;
        if (distance is 1 or 2 && DungeonLooks == CaveLooks && kind == OddWall)
            DropWater(distance, y, x, CorridorMiddle - 1, rules.DropRows[((distance - 1) * DropSteps)..]);
        if (distance == 1)
        {
            if (kind == WallCell && (cell & 15) != 0)
                WriteSign(cell & 15);
            else if (DungeonLooks == CryptLooks && kind == OddWall && Random.Next(0x40) < 4)
            {
                SetColour(BrightRed);
                DrawInCorridor(eyes + 1, 0x57, eyes + 2);
                DrawInCorridor(eyes, 0x58, eyes + 2);
                DrawInCorridor(otherEye, 0x57, otherEye + 1);
                DrawInCorridor(otherEye, 0x58, otherEye + 2);
            }
        }
        if (kind != DoorwayCell || distance != 0)
            return false;
        return isInDoorway = true;
    }

    /// <summary>What lies beside a cell of the corridor (routine 9852).</summary>
    /// <param name="side">0 on the left, 1 on the right.</param>
    private void DrawSide(int distance, int side, int y, int x)
    {
        const int door = 4, opening = 16, odd = 20, mirror = 0xBE;
        var kind = SeenCell(y, x) & 0xF0;
        DrawWall(side, distance + kind switch
        {
            < OpenRoom => opening,
            OpenRoom or DoorwayCell or RoomCell => door,
            OddWall => odd,
            _ => 0
        });
        if (kind != OddWall || distance > 1 || DungeonLooks != CaveLooks)
            return;
        var column = distance == 0 ? 0x21 : 0x43;
        DropWater(distance, y, x, side == 0 ? column : mirror - column, rules.SideDropRows[(distance * DropSteps)..]);
    }

    private const int DropSteps = 5;

    /// <summary>
    /// A stalactite drips (routine 962c). The cell itself keeps how far the drop has fallen, 0 to 5. A new one begins to fall once in 16 times.
    /// </summary>
    private void DropWater(int distance, int y, int x, int column, ReadOnlySpan<byte> rows)
    {
        const int touchesGround = 4, splashes = 5;
        const byte brightCyan = 11;
        ref var cell = ref DungeonCell(State.Floor, y, x);
        var step = cell & 7;
        if (step == splashes)
        {
            Cue(Ultima5Cue.Drop);
            Slide(3200, 3500, 1, 20 - distance * 8);
            step = 0;
        }
        else
        {
            var row = rows[step] + CorridorTop;
            SetColour(step != touchesGround ? Blue : HasFourColours ? White : brightCyan);
            DrawInCorridor(column - 1, row, column + 1);
            if (!isInDoorway || row - 1 >= OpeningTop && row + 1 <= OpeningBottom)
                DrawColumn(column, row - 1, row + 1);
            if (step < touchesGround)
            {
                SetColour(BrightBlue);
                DrawPointInCorridor(column, row);
            }
            if (step != 0 || Random.Next(0x40) <= 3)
                step++;
        }
        cell = (byte)(cell & ~7 | step);
    }

    /// <summary>The opening of a doorway, through which the party sees while it stands in one.</summary>
    private const int OpeningLeft = 0x28, OpeningTop = 0x2A, OpeningRight = 0x98, OpeningBottom = 0xB7;

    private void DrawPointInCorridor(int x, int y)
    {
        if (!isInDoorway || x is >= OpeningLeft and <= OpeningRight && y is >= OpeningTop and <= OpeningBottom)
            Draw(Ultima5Drawing.Point, x, y);
    }

    /// <summary>A row. The program gives its ends the other way round where it looks at the opening first.</summary>
    private void DrawInCorridor(int left, int row, int right)
    {
        if (!isInDoorway)
            DrawRow(left, row, right);
        else if (right >= OpeningLeft && left <= OpeningRight)
            DrawRow(right, row, left);
    }

    /// <summary>A sign on the wall in front, in runes (routine 921c). Each dungeon numbers its own.</summary>
    private void WriteSign(int number)
    {
        var dungeon = State.Location - FirstDungeon;
        if (number > rules.SignCounts[dungeon])
            return;
        var sign = rules.SignStarts[dungeon] + number - 1;
        DefineWindow(WholeScreen, rules.SignColumns[sign], rules.SignRows[sign], LastTextColumn, LastTextRow);
        SelectWindow(WholeScreen);
        Font = Runes;
        MoveCursor(0, 0);
        Put(Invert);
        Print(text["sign", sign]);
        Put(Invert);
        Font = Letters;
        SelectWindow(MessageWindow);
        DefineWindow(WholeScreen, 0, 0, LastTextColumn, LastTextRow);
    }

    /// <summary>What is in a cell: a ladder, a chest, a fountain, a field, and who wanders there (routine 9b22).</summary>
    private void DrawCellsThings(int distance, int y, int x)
    {
        const int fountainSteps = 3, pit = PitCell >> 4;
        int cell = SeenCell(y, x), kind = cell >> 4;
        if (kind == FieldCell >> 4)
            DrawSparks(cell & 7, distance);
        else if (kind is > 0 and < 8 && (kind != pit || (cell & 7) == 0))
        {
            DrawItem(rules.UpperItems[kind], hangs: true);
            DrawItem(rules.LowerItems[kind], hangs: false);
            if (kind == FountainCell >> 4)
                DrawFountain(distance);
        }
        if (cell < OddCell && (DungeonCell(State.Floor, y, x) & CeilingLadder) != 0)
            DrawItem(rules.LowerItems[pit], hangs: true);
        if (distance != 0 && (x & 7) == Wanderer.X && (y & 7) == Wanderer.Y)
            DrawWanderer(distance);
        if (distance == 0 && ++FountainStep >= fountainSteps)
            FountainStep = 0;

        void DrawItem(int picture, bool hangs)
        {
            if (picture == 0)
                return;
            DrawThing(0, hangs, picture + distance * 2);
            DrawThing(1, hangs, picture + distance * 2);
        }
    }

    /// <summary>One half of a wall (the first part of routine 951a). The right half is the left one's mirror image.</summary>
    private void DrawWall(int side, int picture)
    {
        var isInFront = (picture & 0xF8) == 8 || (picture & 0xFC) == 0x18;
        var left = side != 0 && isInFront ? CorridorMiddle : rules.WallLeft(side, picture & 3);
        DrawHalf(side, Ultima5PictureFile.DungeonWalls1 + DungeonLooks - 1, picture, left, CorridorTop, false);
    }

    /// <summary>One half of a thing (the rest of routine 951a), upside down if it hangs from the ceiling.</summary>
    private void DrawThing(int side, bool hangs, int picture)
    {
        const int firstThing = 16, low = 8;
        int part = (picture + 1) / 2 - firstThing, distance = (picture + 1 & 6) >> 1;
        var top = part < low && !hangs ? CorridorMiddle : rules.ItemTop(hangs, distance);
        DrawHalf(side, Ultima5PictureFile.Items, part, side == 0 ? rules.ItemLeft(distance) : CorridorMiddle, top, hangs);
    }

    private void DrawHalf(int side, Ultima5PictureFile file, int part, int left, int top, bool hangs) =>
        Draw(side == 0 ? Ultima5Drawing.Sprite : Ultima5Drawing.Mirrored, (int)file, part, hangs ? 1 : 0, left, top);

    /// <summary>
    /// Who wanders in the corridor (routine 92ee). Its halves move by themselves: at random, in the beat of its wings, or both at once. The
    /// record keeps the step below its way to move.
    /// </summary>
    private void DrawWanderer(int distance)
    {
        const int kinds = 0x60, wings = 0x60, blinks = 0x20, mirrors = 0x90, steps = 4, each = 3;
        const byte timeStop = (byte)'T';
        var wanderer = Wanderer;
        if (State.Aura == timeStop)
            wanderer.Animation = rules.WandererLooks[wanderer.Tile];
        int looks = wanderer.Animation, step = looks & 15;
        int left = 1, right = 1;
        if (State.Aura != timeStop)
        {
            const int hundred = 100, half = 50;
            left = Random.Next(hundred) < half ? 1 : 0;
            right = Random.Next(hundred) < half ? 1 : 0;
            switch (looks & kinds)
            {
                case blinks:
                    left = right = step = step == 0 ? 1 : 0;
                    break;
                case wings:
                    step = step == 0 ? steps - 1 : step - 1;
                    (left, right) = (rules.WingBeats[step] >> 1, rules.WingBeats[step] & 1);
                    break;
            }
        }
        if ((looks & mirrors) != 0)
            right = left ^ ((looks & mirrors) == mirrors ? 1 : 0);
        var hangs = wanderer.Extra == None;
        var file = Ultima5PictureFile.Monsters0 + wanderer.Tile;
        var top = rules.WandererTop(hangs, distance);
        DrawHalf(0, file, left * each + distance - 1, rules.WandererLeft(distance), top, hangs);
        DrawHalf(1, file, right * each + distance - 1, CorridorMiddle, top, hangs);
        wanderer.Animation = (byte)(looks & (kinds | mirrors) | step);
    }

    /// <summary>The sparks of a field (routine 944e). They fly past a doorway's edges too.</summary>
    private void DrawSparks(int field, int distance)
    {
        ReadOnlySpan<byte> colours = [Bright(Violet), BrightGreen, BrightRed, BrightBlue];
        if (field < colours.Length)
            SetColour(colours[field]);
        var (start, end, number, width) = rules.Sparks(distance);
        for (; number > 0; number--)
        {
            var left = Random.Next(end - width, start);
            DrawRow(left, Random.Next(end, start), left + width);
        }
    }

    /// <summary>The water of a fountain, in points on both sides of the middle (routine 9956).</summary>
    private void DrawFountain(int distance)
    {
        const int mirror = 0xBE, row = CorridorMiddle;
        // With four colours the basin is white and its water dark.
        SetColour(HasFourColours ? Black : Blue);
        if (distance == 0 && !HasFourColours)
            SetColour(BrightBlue);
        var column = distance switch { 0 => 0, 1 => 0x48, 2 => 0x50, _ => 0x58 };
        DrawSpray(rules.Spray(distance, FountainStep));
        if (distance == 0)
            DrawSpray(rules.SprayTop(FountainStep));

        void DrawSpray(ReadOnlySpan<byte> points)
        {
            for (var i = 0; i < points.Length; i += 2)
            {
                var (x, y) = (points[i] + column, points[i + 1] + (distance == 0 ? 0 : row));
                DrawPointInCorridor(x, y);
                DrawPointInCorridor(mirror - x, y);
            }
        }
    }
}
