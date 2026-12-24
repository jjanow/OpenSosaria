using static OpenSosaria.Core.Ultima5Ground;

namespace OpenSosaria.Core;

/// <summary>How the people of a place find their way. See docs/re/ultima5/people.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>What a way leads to: a cell, or the nearest ladder up or down.</summary>
    private enum Goal { Cell, LadderUp, LadderDown }

    private const byte OpenCell = 0, GoalCell = 5, StartCell = 0x46, BarredCell = 0x90;
    private const int WayDirections = 4;
    /// <summary>
    /// The floor while a way is looked for: what a cell is, or in its high half the direction in which the search came to it.
    /// The program's search goes one cell too far east and south: there the next row's first cell stands for the cell outside, and below the map
    /// is a row that is never cleared.
    /// </summary>
    private readonly byte[] wayMap = new byte[(Ultima5State.MapSide + 1) * Ultima5State.MapSide + 1];

    /// <summary>
    /// Looks for the shortest way from a cell to a goal (NPC_a5bc). The goal's place is left in StepX and StepY. At most 32 cells wait to
    /// be searched from; any more are forgotten.
    /// </summary>
    private bool FindRoute(int number, Goal goal, int goalY, int goalX, int startY, int startX)
    {
        const int waiting = 32, side = Ultima5State.MapSide;
        var last = rules.PlaysAsProgram ? side : side - 1;
        DrawWayMap(number, goal, goalY, goalX, startY, startX);
        Span<(int X, int Y)> cells = stackalloc (int X, int Y)[waiting];
        cells[0] = (startX, startY);
        int first = 0, next = 1;
        do
        {
            var (fromX, fromY) = cells[first];
            var direction = wayMap[fromY * side + fromX] >> 4;
            for (var turn = 0; turn < WayDirections; turn++, direction = (direction & 3) + 1)
            {
                var (x, y) = direction switch { 1 => (fromX - 1, fromY), 2 => (fromX, fromY + 1), 3 => (fromX + 1, fromY), _ => (fromX, fromY - 1) };
                if (x < 0 || x > last || y < 0 || y > last || wayMap[y * side + x] >= 0x10)
                    continue;
                var isGoal = wayMap[y * side + x] == GoalCell;
                wayMap[y * side + x] = (byte)(direction << 4);
                if (isGoal)
                {
                    (State.StepX, State.StepY) = ((short)x, (short)y);
                    return true;
                }
                if (next != first)
                    cells[next++] = (x, y);
                next %= waiting;
            }
            first = (first + 1) % waiting;
        }
        while (first != next);
        return false;
    }

    /// <summary>
    /// Which cells are open to a person (NPC_a462). Those near it where someone stands are barred, on whichever floor that is, and so is the
    /// party's.
    /// </summary>
    private void DrawWayMap(int number, Goal goal, int goalY, int goalX, int startY, int startX)
    {
        const int side = Ultima5State.MapSide, near = 4;
        var person = State.Person(number);
        var entry = ScheduleEntry(State.Hour, number);
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
                wayMap[y * side + x] = goal != Goal.Cell && State.Cells[y * side + x] == (goal == Goal.LadderUp ? LadderUp : LadderDown) ? GoalCell :
                    CanWalk(entry, number, State.Floor, y, x) == 0 ? BarredCell : OpenCell;
        for (var index = Ultima5Object.Count - 1; index >= 0; index--)
        {
            var thing = State.Object(index);
            if ((index == 0 || thing.Tile >= Ultima5Things.FirstPerson) && Steps(person.X, person.Y, thing.X, thing.Y) < near)
                wayMap[thing.Y * side + thing.X] = BarredCell;
        }
        if (goal == Goal.Cell)
            wayMap[goalY * side + goalX] = GoalCell;
        wayMap[startY * side + startX] = StartCell;
    }

    /// <summary>
    /// Keeps the way that was found, as legs of a number of steps and a direction (NPC_a73c). It is followed back from the goal and then turned round. There
    /// is room for 16 legs. Of a longer way the first 16 are kept, and the person looks for the rest from there. The program loses its beginning instead, so
    /// the person walks astray.
    /// </summary>
    private void KeepRoute(int goalY, int goalX, int number)
    {
        const int leg = 2;
        var person = State.Person(number);
        var route = person.Route;
        person.RoutePosition = 0;
        int x = goalX, y = goalY, length = 0, steps = 0;
        if (!rules.PlaysAsProgram)
            route.Clear();
        var before = wayMap[y * Ultima5State.MapSide + x] >> 4;
        while (true)
        {
            if (length == route.Length)
            {
                if (rules.PlaysAsProgram)
                    break;
                // The leg nearest to the goal makes room.
                route[leg..].CopyTo(route);
                length -= leg;
            }
            var cell = wayMap[y * Ultima5State.MapSide + x];
            var direction = cell >> 4;
            if (cell == StartCell || direction != before)
            {
                (route[length], route[length + 1]) = ((byte)steps, (byte)before);
                length += leg;
                if (cell == StartCell)
                    break;
                (steps, before) = (0, direction);
            }
            steps++;
            switch (direction)
            {
                case 1: x++; break;
                case 2: y--; break;
                case 3: x--; break;
                case 4: y++; break;
            }
        }
        for (int first = 0, last = length - leg; first <= last; first += leg, last -= leg)
        {
            (route[first], route[last]) = (route[last], route[first]);
            (route[first + 1], route[last + 1]) = (Opposite(route[last + 1]), Opposite(route[first + 1]));
        }

        static byte Opposite(byte direction) => (byte)((direction + 1 & 3) + 1);
    }
}
