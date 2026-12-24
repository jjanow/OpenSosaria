namespace OpenSosaria.Core;

/// <summary>What flies over the view: arrows, cannonballs, axes, stones and magic. See docs/re/ultima5/battle.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Kinds of missile. From <see cref="FireMissile"/> on they are clouds of a colour, up to <see cref="StoneMissile"/>.</summary>
    internal const int ArrowMissile = 0, BallMissile = 1, AxeMissile = 2, FireMissile = 3, BlueMissile = 4, GreenMissile = 5, VioletMissile = 6, StoneMissile = 7;

    /// <summary>
    /// The points of the last flight, with FF after them (a728 and a872). The program wipes only the first 256 before a shot, and the steps along it
    /// may jump over the end, so that a very long shot can meet the rest of an earlier one.
    /// </summary>
    private readonly byte[] flightX = new byte[FlightLength], flightY = new byte[FlightLength];
    private const int FlightLength = 0x14A;

    /// <summary>A missile flies from the middle of a cell of the view to that of another (routine f4be).</summary>
    /// <returns>False if something bars its way: StepX and StepY then tell the cell.</returns>
    internal bool FireAt(int missile, int row, int column, int fromRow, int fromColumn)
    {
        const int stride = 13, strideInPlace = 6, stoneStride = 8, tail = 4;
        CopyPage(0, 1);
        TraceFlight(Middle(fromColumn), Middle(fromRow), Middle(column), Middle(row));
        var step = State.IsInPlace ? strideInPlace : missile == StoneMissile ? stoneStride : stride;
        var turn = 0;
        for (var at = missile == ArrowMissile ? tail : 0; flightX[at] != None;)
        {
            const int turns = 4, shown = 40;
            int x = flightX[at], y = flightY[at];
            turn = turn % turns + 1;
            LocatePixel(x, y);
            if (State.StepX == -1)
                break;
            Report(new Ultima5FlightEvent(true));
            DrawMissile(missile, turn, at);
            Report(new Ultima5FlightEvent(false));
            Count(shown);
            var left = x & 0xF8;
            CopyArea(1, left - 8, y - 8, left + 15, y + 15);
            at += step;
            if (flightX[at] == None)
                break;
            if (!LetsFly(State.StepY, State.StepX) && (State.StepX != fromColumn || State.StepY != fromRow))
                return false;
        }
        return true;

        static int Middle(int cell) => cell * CellPixels + CellPixels;
    }

    /// <summary>The cell of the view that a point is in, in StepX and StepY, or -1 in both (routine 3fb4).</summary>
    private void LocatePixel(int x, int y)
    {
        const int first = 8, last = 0xB7;
        (State.StepX, State.StepY) = x is < first or > last || y is < first or > last ? ((short)-1, (short)-1) :
            ((short)((x - first) / CellPixels), (short)((y - first) / CellPixels));
    }

    /// <summary>All points of a line, one step along one axis at a time (routine f006).</summary>
    private void TraceFlight(int x, int y, int toX, int toY)
    {
        const int wiped = 0x100, unit = 100, upright = 192 * unit;
        var length = rules.PlaysAsProgram ? wiped : FlightLength;
        flightX.AsSpan(0, length).Fill(None);
        flightY.AsSpan(0, length).Fill(None);
        var slope = x == toX ? upright : Math.Abs((toY - y) * unit / (toX - x));
        var (stepX, stepY) = (toX < x ? -1 : 1, toY < y ? -1 : 1);
        var (leftX, leftY) = (Math.Abs(toX - x), Math.Abs(toY - y));
        var count = 0;
        Add();
        var climb = slope;
        while (leftX > 0 || leftY > 0)
        {
            for (; climb >= 1 && leftY >= 1; climb -= unit, leftY--)
            {
                y += stepY;
                Add();
            }
            leftX--;
            climb += slope;
            x += stepX;
            Add();
        }
        flightX[count] = flightY[count] = None;

        void Add() => (flightX[count], flightY[count++]) = ((byte)x, (byte)y);
    }

    /// <summary>A missile's picture at a point of its flight (routine f12a). Axes and stones turn round.</summary>
    private void DrawMissile(int missile, int turn, int at)
    {
        const int axeShape = 0, stoneShape = 16;
        int x = flightX[at], y = flightY[at];
        SetColour(White);
        switch (missile)
        {
            case ArrowMissile:
                const int length = 9, half = 4;
                for (var i = at - half; i < at - half + length && flightX[i] != None; i++)
                    Line(flightX[i], flightY[i], flightX[i] + 1, flightY[i]);
                break;
            case BallMissile:
                Line(x - 1, y - 2, x + 1, y - 2);
                Line(x - 2, y - 1, x + 2, y - 1);
                Line(x - 2, y, x + 2, y);
                Line(x - 2, y + 1, x + 2, y + 1);
                Line(x - 1, y + 2, x + 1, y + 2);
                break;
            case AxeMissile:
                for (var i = 0; i < 4; i++)
                    DrawEdge(axeShape + i * 4);
                break;
            case StoneMissile:
                const int edges = 7, points = 3;
                for (var i = 0; i < edges; i++)
                    DrawEdge(stoneShape + i * 4);
                for (var i = 0; i < points; i++)
                {
                    var (pointX, pointY) = Turned(stoneShape + edges * 4 + i * 2);
                    Draw(Ultima5Drawing.Point, pointX, pointY);
                }
                break;
            case FireMissile:
                DrawCloud(Red);
                break;
            case BlueMissile:
                DrawCloud(Blue);
                break;
            case GreenMissile:
                DrawCloud(Green);
                break;
            case VioletMissile:
                DrawCloud(Violet);
                break;
        }

        void DrawEdge(int index)
        {
            var (fromX, fromY) = Turned(index);
            var (toX, toY) = Turned(index + 2);
            Line(fromX, fromY, toX, toY);
        }

        // The shape's pairs are a step to the right and one down, or the other way round for every second turn.
        (int X, int Y) Turned(int index)
        {
            var isSwapped = turn is 2 or 4;
            var right = rules.MissileShape(index + (isSwapped ? 1 : 0)) * (turn is 2 or 3 ? -1 : 1);
            var down = rules.MissileShape(index + (isSwapped ? 0 : 1)) * (turn is 3 or 4 ? -1 : 1);
            return (x + right, y + down);
        }

        void DrawCloud(byte colour)
        {
            const int points = 48, furthest = 15;
            var (signX, signY) = (-1, 1);
            for (var i = 0; i < points; i++)
            {
                int right = rules.CloudSpread[Random.Next(furthest)], down = rules.CloudSpread[Random.Next(furthest)];
                if (Random.Next(1) != 0)
                    signX = -signX;
                if (Random.Next(1) != 0)
                    signY = -signY;
                SetColour(Bright(colour));
                Draw(Ultima5Drawing.Point, x + right * signX, y + down * signY);
            }
        }
    }
}
