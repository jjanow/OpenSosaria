namespace OpenSosaria.Core;

/// <summary>Look and the gem's map in dungeons (overlay DNGLOOK). See docs/re/ultima5/dungeons.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Look in a corridor (routine a290). A fountain may be drunk from.</summary>
    internal async Task LookInDungeon()
    {
        var member = await ChooseActor();
        if (member == NoMember)
            return;
        if (State.TorchLight == 0 && State.SpellLight == 0)
        {
            PrintText("glance-dark");
            return;
        }
        if (await ChooseDungeonDirection(Facing) == 0)
            return;
        var cell = DungeonCell(State.Floor, State.StepY, State.StepX);
        PrintText("glance");
        // A trapdoor looks like a passage. The program shows one below another that somebody fell through.
        if ((rules.PlaysAsProgram ? cell : cell & ~CeilingLadder) == PitTrap)
            cell = Corridor;
        var kind = cell & 0xF0;
        switch (kind)
        {
            case FieldCell:
                PrintText($"glance-field-{Math.Min(cell & 15, 4)}");
                break;
            case OddWall when (DungeonLooks & 15) == CaveLooks:
                PrintText("glance-stalactite");
                break;
            case OddWall when (DungeonLooks & 15) == MineLooks:
                PrintText("glance-cave-in");
                break;
            case OddWall:
                const int pirate = 0xFF;
                PrintText(Random.Next(0xFF, 1) == pirate ? "glance-pirate" : "glance-adventurer");
                break;
            default:
                PrintText($"glance-{kind >> 4}");
                break;
        }
        if (kind == FountainCell)
            await Drink(member, cell);
    }

    private async Task Drink(int member, byte cell)
    {
        const int cures = 0x50, heals = 0x51, poisons = 0x52, worst = 7;
        PrintText("drink");
        int answer;
        do
            answer = await ReadCommandKey(Ultima5Input.YesNo);
        while (answer is not ('Y' or 'N'));
        if (answer == 'N')
        {
            PrintText("drink-no");
            return;
        }
        PrintText("drink-yes");
        var character = State.Character(member);
        switch (cell)
        {
            case cures:
                PrintText("drink-cured");
                character.Status = Ultima5Character.Good;
                break;
            case heals:
                PrintText("drink-healed");
                character.HitPoints = character.MaximumHitPoints;
                break;
            case poisons:
                PrintText("drink-poisoned");
                character.Status = Ultima5Character.Poisoned;
                break;
            default:
                PrintText("drink-bad");
                Hurt(member, Random.Next(worst));
                break;
        }
    }

    private const int GemSide = 22, GemMiddle = 11;
    /// <summary>What makes a sign's colour bright. The CGA's driver drops it.</summary>
    private const byte SignBrightness = 8;

    /// <summary>
    /// A gem in a dungeon shows the whole level, as the manual says, in a square of 22 by 22 cells with the party in the middle (routine a938).
    /// The floor is a ring, so the map goes on beyond its edges. The program leaves out what lies behind walls and hidden doors.
    /// </summary>
    internal async Task ViewGemInDungeon()
    {
        const int seenCells = 0x2E0;
        const byte partyMark = 0x60;
        Report(new Ultima5SceneEvent(Ultima5Scene.GemMap));
        SetColour(Black);
        Fill(ViewLeft, ViewTop, ViewRight, ViewBottom);
        State.Field[..seenCells].Fill(None);
        FieldCellAt(GemMiddle, GemMiddle) = 0;
        SetColour(White);
        SelectWindow(WholeScreen);
        MoveCursor(GemMiddle + 1, GemMiddle + 1);
        PutMapSign(partyMark, (byte)(Green + SignBrightness));
        SpreadFrom(GemMiddle, GemMiddle);
        // Solid rock with nothing beside it stays black.
        if (!rules.PlaysAsProgram)
            for (var row = 0; row < GemSide; row++)
                for (var column = 0; column < GemSide; column++)
                    if (GemCell(row, column) != WallCell && ShowGemCell(row, column))
                        SpreadFrom(row, column);
        SelectWindow(MessageWindow);
        await ReadKey();
        SetColour(Black);
        Fill(ViewLeft, ViewTop, ViewRight, ViewBottom);
        ShowCorridor();

        void SpreadFrom(int startRow, int startColumn)
        {
            var open = new Queue<(int Row, int Column)>([(startRow, startColumn)]);
            while (open.TryDequeue(out var from))
                for (var row = from.Row - 1; row <= from.Row + 1; row++)
                    for (var column = from.Column - 1; column <= from.Column + 1; column++)
                        if ((row, column) != from && ShowGemCell(row, column))
                            open.Enqueue((row, column));
        }
    }

    private byte GemCell(int row, int column) => DungeonCell(State.Floor, row + State.Y - GemMiddle, column + State.X - GemMiddle);

    /// <summary>A sign of the map, in the runes' font but for those of the first font.</summary>
    private void PutMapSign(byte sign, byte colour, byte font = Runes, byte ground = Black)
    {
        Font = font;
        (Current.Colour, Current.Ground) = (colour, ground);
        Put(sign);
        (Current.Colour, Current.Ground) = (White, Black);
        Font = Letters;
    }

    /// <summary>One cell of the map (routine a5d0), once.</summary>
    /// <returns>Whether the map goes on behind it.</returns>
    private bool ShowGemCell(int row, int column)
    {
        const byte chest = 0x70, trapdoor = 0x71, bomb = 0x72, room = 0x73, sign = 0x74, oddWall = 0x75, hiddenDoor = 0x76, door = 0x77, rock = 0x7F;
        const byte up = 0x18, down = 0x19, both = 0x12, ladderUp = 0x2E, ladderDown = 0x2D, ladder = 0x2F;
        if (row is < 0 or >= GemSide || column is < 0 or >= GemSide || FieldCellAt(row, column) == 0)
            return false;
        FieldCellAt(row, column) = 0;
        var cell = GemCell(row, column);
        MoveCursor(row + 1, column + 1);
        SetColour(White);
        int x = column * CellSize, y = row * CellSize;
        switch (cell & 0xF0)
        {
            case Corridor when (cell & CeilingLadder) != 0:
                PutMapSign(up, Grey, Letters);
                break;
            case UpLadder:
                PutMapSign(ladderUp, Grey);
                break;
            case DownLadder:
                PutMapSign(ladderDown, Grey);
                break;
            case TwoWayLadder:
                PutMapSign(ladder, Grey);
                break;
            case ClosedChestCell:
                PutMapSign(chest, Yellow);
                break;
            case FountainCell:
                DrawFountainSign(x + CellSize, y + CellSize);
                break;
            case PitCell:
                switch (cell)
                {
                    case PitCell:
                        PutMapSign(down, Grey, Letters);
                        break;
                    case PitCell | CeilingLadder:
                        PutMapSign(both, Grey, Letters);
                        break;
                    case PitTrap or PitTrap | CeilingLadder:
                        PutMapSign(trapdoor, Grey);
                        break;
                    default:
                        PutMapSign(bomb, (byte)(Red + SignBrightness));
                        break;
                }
                break;
            case FieldCell:
                DrawFieldSign(x + CellSize, y + CellSize);
                break;
            case OpenRoom or RoomCell:
                PutMapSign(room, Yellow);
                break;
            case WallCell:
                if (cell == WallCell)
                    PutMapSign(rock, White, Letters);
                else
                    PutMapSign(sign, White);
                return false;
            case OddWall:
                PutMapSign(oddWall, White, ground: Blue);
                return false;
            case HiddenDoor:
                PutMapSign(hiddenDoor, White, ground: HasFourColours ? Blue : Grey);
                return false;
            case DoorwayCell:
                PutMapSign(door, Yellow);
                break;
        }
        return true;
    }

    /// <summary>A white basin with blue water.</summary>
    private void DrawFountainSign(int x, int y)
    {
        Line(x + 1, y + 4, x + 6, y + 4);
        Line(x + 2, y + 5, x + 5, y + 5);
        Line(x + 1, y + 6, x + 2, y + 6);
        Line(x + 5, y + 6, x + 6, y + 6);
        SetColour(BrightBlue);
        Draw(Ultima5Drawing.Point, x + 1, y + 2);
        Draw(Ultima5Drawing.Point, x + 2, y + 1);
        Line(x + 3, y + 2, x + 4, y + 2);
        Line(x + 3, y + 3, x + 4, y + 3);
        Draw(Ultima5Drawing.Point, x + 5, y + 1);
        Draw(Ultima5Drawing.Point, x + 6, y + 2);
    }

    /// <summary>All fields are alike: two rows of each colour (routine a514).</summary>
    private void DrawFieldSign(int x, int y)
    {
        ReadOnlySpan<byte> colours = [Bright(Violet), BrightRed, BrightBlue, BrightGreen];
        for (var i = 0; i < CellSize; i++)
        {
            if (i % 2 == 0)
                SetColour(colours[i / 2]);
            Line(x + 1, y + i, x + 6, y + i);
        }
    }
}
