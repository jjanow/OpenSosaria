namespace OpenSosaria.Core;

/// <summary>The map that a gem or a crystal shows above the ground (overlay LOOKOBJ). See docs/re/ultima5/looking.md.</summary>
public sealed partial class Ultima5Session
{
    private const int MapCell = 4, MapEdge = 32;

    /// <summary>
    /// Shows the 32 by 32 cells around with four pixels each, and where the party is, until a key is pressed (routine b38c).
    /// </summary>
    internal async Task ViewGem(int y, int x)
    {
        const int looksBetweenBlinks = 4;
        Report(new Ultima5SceneEvent(Ultima5Scene.GemMap));
        SelectPage(1);
        SetColour(Black);
        Fill(ViewLeft, ViewTop, ViewRight, ViewBottom);
        for (var row = 0; row < Ultima5State.MapSide; row++)
            for (var column = 0; column < Ultima5State.MapSide; column++)
                DrawMapCell(row, column, State.Cell(State.CornerY + row, State.CornerX + column));
        CopyArea(1, ViewLeft, ViewTop, ViewRight, ViewBottom);
        SelectPage(0);
        FindMapCell((byte)(y - State.CornerY), (byte)(x - State.CornerX));
        while (await ReadKey(turns: looksBetweenBlinks) == 0)
        {
            SetColour(White);
            TurnOver(State.StepX, State.StepY, State.StepX + 3, State.StepY + 3);
        }
        Redraw();
    }

    /// <summary>With four colours single points of water are magenta, as cyan is what the land has.</summary>
    private byte WaterPoint => HasFourColours ? Violet : BrightBlue;

    private void FindMapCell(int row, int column) => (State.StepX, State.StepY) = ((short)(column * MapCell + MapEdge), (short)(row * MapCell + MapEdge));

    /// <summary>One cell by the kind of its tile (routine b20e).</summary>
    private void DrawMapCell(int row, int column, byte tile)
    {
        const int all = 3;
        FindMapCell(row, column);
        int x = State.StepX, y = State.StepY;
        switch (rules.MapKinds[tile])
        {
            case 1:
                DrawMeadow();
                break;
            case 2:
                FillCell(BrightGreen);
                break;
            case 3:
                FillCell(Red);
                break;
            case 4:
                SetColour(White);
                Line(x, y, x + all, y);
                Line(x, y + all, x + all, y + all);
                break;
            case 5:
                SetColour(White);
                Line(x + 1, y + 1, x + 2, y + 1);
                Line(x + 1, y + 2, x + 2, y + 2);
                break;
            case 6:
                SetColour(White);
                Line(x, y, x + all, y);
                Line(x, y + all, x + all, y + all);
                Line(x, y + 1, x, y + 2);
                Line(x + all, y + 1, x + all, y + 2);
                break;
            case 7 or 0x5A:
                FillCell(White);
                break;
            case 8:
                SetColour(Yellow);
                Line(x, y, x + 1, y);
                Line(x, y + 1, x + 1, y + 1);
                Line(x + 2, y + 2, x + all, y + 2);
                Line(x + 2, y + all, x + all, y + all);
                break;
            case 9:
                SetColour(BrightGreen);
                Line(x, y, x + all, y);
                Line(x, y + 2, x + all, y + 2);
                DrawPoint(x + 2, y + 1);
                DrawPoint(x, y + all);
                break;
            case 10:
                DrawShore();
                break;
            case 11:
                SetColour(WaterPoint);
                DrawPoint(x, y);
                DrawPoint(x + 2, y + 2);
                break;
            case 12:
                SetColour(WaterPoint);
                DrawPoint(x + 2, y + 2);
                break;
            case 13:
                SetColour(BrightGreen);
                DrawPoint(x + 1, y);
                DrawPoint(x + all, y + 1);
                SetColour(WaterPoint);
                DrawPoint(x, y + 2);
                DrawPoint(x + 2, y + all);
                break;
            case 14:
                SetColour(White);
                Line(x + 1, y, x + 1, y + all);
                Line(x + 2, y, x + 2, y + all);
                break;
            case 15:
                FillCell(BrightBlue);
                break;
            case 16:
                DrawRoad();
                break;
        }

        void DrawPoint(int right, int down) => Draw(Ultima5Drawing.Point, right, down);
        void FillCell(int colour)
        {
            SetColour(colour);
            Fill(x, y, x + all, y + all);
        }

        void DrawMeadow()
        {
            SetColour(BrightGreen);
            DrawPoint(x + 1, y);
            DrawPoint(x + 1, y + 2);
            DrawPoint(x + all, y + 1);
            DrawPoint(x + all, y + all);
        }

        // Each of four points is land or water.
        void DrawShore()
        {
            var water = rules.MapShores[tile & 15];
            var isShore = (tile & 0xF0) == 0x60;
            for (var line = 0; line < 4; line++)
            {
                SetColour(isShore && (water & 8 >> line) == 0 ? BrightGreen : WaterPoint);
                DrawPoint(x + (line % 2 == 0 ? 1 : all), y + line);
            }
        }

        // A red square in the meadow with an arm to each side that the road leads to. Of four corners the inner point is black.
        void DrawRoad()
        {
            const byte firstRoad = 0x20;
            DrawMeadow();
            SetColour(Red);
            Fill(x + 1, y + 1, x + 2, y + 2);
            var ways = rules.MapRoads[tile - firstRoad];
            if ((ways & 8) != 0)
                Line(x + 1, y, x + 2, y);
            if ((ways & 4) != 0)
                Line(x + all, y + 1, x + all, y + 2);
            if ((ways & 2) != 0)
                Line(x + 1, y + all, x + 2, y + all);
            if ((ways & 1) != 0)
                Line(x, y + 1, x, y + 2);
            SetColour(Black);
            switch (tile)
            {
                case 0x22:
                    DrawPoint(x + 1, y + 2);
                    break;
                case 0x23:
                    DrawPoint(x + 1, y + 1);
                    break;
                case 0x24:
                    DrawPoint(x + 2, y + 1);
                    break;
                case 0x25:
                    DrawPoint(x + 2, y + 2);
                    break;
            }
        }
    }
}
