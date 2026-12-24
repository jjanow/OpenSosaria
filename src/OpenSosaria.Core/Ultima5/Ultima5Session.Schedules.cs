using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>The people of a place: their hours, their ways, and how they come to the party. See docs/re/ultima5/people.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Loads the people of the place (NPC_a290).</summary>
    private void LoadPeople()
    {
        const int schedules = Ultima5Person.Count * 16, length = schedules + 2 * Ultima5Person.Count;
        var file = files.Read(PlaceFile(State.Location, ".NPC")).AsSpan((State.Location - 1) % 8 * length, length);
        file[..schedules].CopyTo(Ultima5Person.Schedules(State));
        file.Slice(schedules, Ultima5Person.Count).CopyTo(Ultima5Person.Tiles(State));
        for (var number = 0; number < Ultima5Person.Count; number++)
            State.Person(number).Conversation = file[schedules + Ultima5Person.Count + number];
    }

    /// <summary>All people are where their schedule puts them at an hour, but have no objects yet (NPC_a366).</summary>
    private void WakePeople(int hour)
    {
        for (var number = 1; number < Ultima5Person.Count; number++)
        {
            var person = State.Person(number);
            if (person.Tile == 0)
            {
                person.Doing = Ultima5Person.Nothing;
                continue;
            }
            var entry = ScheduleEntry(hour, number);
            (person.Doing, person.Entry) = (Ultima5Person.Stays, (short)entry);
            (person.X, person.Y, person.Floor) = (person.HomeX[entry], person.HomeY[entry], person.HomeFloor[entry]);
            (person.FirstTile, person.Object, person.RoutePosition, person.Barred) = (person.Tile, 0, -1, 0);
            person.Route[0] = 0;
        }
    }

    /// <summary>
    /// The entry of a person's schedule that holds at an hour (NPC_b570): the one whose hour was last. There are four hours for three entries: the
    /// fourth begins the second entry again.
    /// </summary>
    internal int ScheduleEntry(int hour, int number)
    {
        var hours = State.Person(number).Hour;
        var latest = 0;
        for (var index = 1; index < Ultima5Person.Hours; index++)
            if ((byte)(hour - hours[index]) < (byte)(hour - hours[latest]))
                latest = index;
        return latest == 3 ? 1 : latest;
    }

    /// <summary>All people go at once to where they are at this hour (TOWN_9864).</summary>
    internal void PlacePeople()
    {
        for (var number = 1; number < Ultima5Person.Count; number++)
        {
            SetObject(number, 0, 0, 0, 0, 0, 0);
            State.Person(number).Object = 0;
        }
        for (var number = 1; number < Ultima5Person.Count; number++)
        {
            var person = State.Person(number);
            if (person.Tile == 0)
                continue;
            var entry = ScheduleEntry(State.Hour, number);
            PutPerson(person.HomeFloor[entry], person.HomeY[entry], person.HomeX[entry], number);
            (person.Doing, person.Entry, person.RoutePosition) = (Ultima5Person.Stays, (short)entry, -1);
        }
    }

    /// <summary>A person is somewhere at once. It has an object only on the party's floor (TOWN_98f6).</summary>
    private void PutPerson(int floor, int y, int x, int number)
    {
        const byte chest = 1, trappedChest = 0x1E;
        var person = State.Person(number);
        if (person.Tile == 0)
            return;
        if (floor != State.Floor && person.Object != 0)
        {
            State.Object(person.Object).Tile = 0;
            person.Object = 0;
        }
        if (floor == State.Floor && person.Object == 0)
        {
            var index = FindFreeObject();
            var quality = person.Tile == chest ? trappedChest : (rules.MarkedPeople(State.Location) & 1u << number) != 0 ? (byte)0xFF : (byte)0;
            SetObject(index, person.Tile, person.Tile, (byte)x, (byte)y, (byte)floor, quality);
            State.Object(index).Animation = 0;
            person.Object = (short)index;
        }
        if (floor == State.Floor && person.Object != 0)
        {
            var thing = State.Object(person.Object);
            (thing.X, thing.Y, thing.Floor) = ((byte)x, (byte)y, (byte)floor);
        }
        (person.X, person.Y, person.Floor, person.Doing) = ((short)x, (short)y, (short)floor, Ultima5Person.Stays);
    }

    /// <summary>
    /// A turn of the people (NPC_b044). Who is where the schedule says behaves as it tells. The others go to their next place: over the floor,
    /// by the nearest ladder, or at once if both places are on other floors. Only one way is looked for in a turn.
    /// </summary>
    internal void MovePeople(int hour)
    {
        (State.Approach, State.Approaching) = (0, 0);
        var hasSearched = false;
        for (var number = 1; number < Ultima5Person.Count; number++)
        {
            var person = State.Person(number);
            if (person.Tile == 0)
                continue;
            var entry = ScheduleEntry(hour, number);
            if (person.Doing <= Ultima5Person.Stays && !IsDue(hour, number))
            {
                if (person.Floor == State.Floor)
                    Behave(entry, number);
                continue;
            }
            switch (person.Doing)
            {
                case <= Ultima5Person.WalksToLadder when person.RoutePosition >= 0 && person.Route[person.RoutePosition] != 0:
                    FollowRoute(entry, number);
                    break;
                case Ultima5Person.WalksToLadder when person.RoutePosition == -1:
                    // The ladder is reached, or a way with too many legs has brought the person nearer to it.
                    person.Doing = (sbyte)State.Floor < (sbyte)person.HomeFloor[entry] ? Ultima5Person.GoesUp : Ultima5Person.GoesDown;
                    if (rules.PlaysAsProgram) // It leaves those after this person out of the turn.
                        return;
                    break;
                case <= Ultima5Person.WalksToLadder when hasSearched:
                    if (person.Floor == State.Floor)
                        Behave(person.Entry, number);
                    break;
                case Ultima5Person.WalksToGoal or Ultima5Person.WalksToLadder:
                    hasSearched |= LookForRoute(entry, number);
                    break;
                case Ultima5Person.ComesFromAbove or Ultima5Person.ComesFromBelow:
                    if (!hasSearched)
                        ComeByLadder(entry, number);
                    hasSearched = true;
                    break;
                case Ultima5Person.GoesUp or Ultima5Person.GoesDown when !IsOnLadder(entry, number):
                    if (!hasSearched)
                        GoToLadder(number);
                    hasSearched = true;
                    break;
                case > Ultima5Person.WalksToLadder:
                    PutPerson(person.HomeFloor[entry], person.HomeY[entry], person.HomeX[entry], number);
                    (person.Entry, person.RoutePosition, person.Doing) = ((short)entry, -1, Ultima5Person.Stays);
                    break;
            }
        }
    }

    /// <summary>
    /// Whether this is an hour at which an entry of a person's schedule begins, and then how the person gets there (NPC_abc8). Who is there already
    /// stands still for that hour.
    /// </summary>
    private bool IsDue(int hour, int number)
    {
        var person = State.Person(number);
        if (!person.Hour.Contains((byte)hour))
            return false;
        var entry = ScheduleEntry(hour, number);
        var goal = person.HomeFloor[entry];
        bool isHere = person.Floor == State.Floor, staysHere = goal == State.Floor;
        if (person.Entry == entry || person.X == person.HomeX[entry] && person.Y == person.HomeY[entry] && person.Floor == goal)
            person.Doing = Ultima5Person.Stays;
        else if (isHere)
            person.Doing = staysHere ? Ultima5Person.WalksToGoal : (sbyte)State.Floor < (sbyte)goal ? Ultima5Person.GoesUp : Ultima5Person.GoesDown;
        else if (staysHere)
            person.Doing = (sbyte)State.Floor < (sbyte)person.Floor ? Ultima5Person.ComesFromAbove : Ultima5Person.ComesFromBelow;
        else
            person.Doing = Ultima5Person.IsElsewhere;
        return true;
    }

    /// <summary>
    /// The next step of a person's way. When the way is barred the person sidesteps, and gives the way up at the fourth time.
    /// </summary>
    private void FollowRoute(int entry, int number)
    {
        const int patience = 3, goal = 2;
        var person = State.Person(number);
        StepFrom(person, person.Route[person.RoutePosition + 1]);
        int x = State.StepX, y = State.StepY;
        var way = CanStand(entry, number, y, x);
        if (way == 0)
        {
            person.Barred++;
            Stroll(entry, number, 0);
            if (person.Barred > patience)
                (person.RoutePosition, person.Barred) = (-1, 0);
            return;
        }
        MovePerson(person, (byte)x, (byte)y);
        person.Barred = 0;
        if (--person.Route[person.RoutePosition] != 0)
            return;
        person.Route[person.RoutePosition + 1] = 0;
        person.RoutePosition += 2;
        if (person.RoutePosition >= Ultima5Person.RouteLength || person.Route[person.RoutePosition] == 0)
            person.RoutePosition = -1;
        if (way == goal)
            (person.Entry, person.Doing, person.RoutePosition) = ((short)entry, Ultima5Person.Stays, -1);
    }

    /// <summary>
    /// A person looks for the way to its goal, and meanwhile stands about. One who found none waits five turns before the next try.
    /// </summary>
    /// <returns>Whether it looked.</returns>
    private bool LookForRoute(int entry, int number)
    {
        const int noWay = 200, enough = 204;
        var person = State.Person(number);
        if (person.Barred >= noWay || person.Barred != 0 && Random.Next(2) != 1)
        {
            if (person.Barred >= noWay && ++person.Barred > enough)
                person.Barred = 0;
            return false;
        }
        var looks = person.RoutePosition == -1;
        if (looks)
        {
            if (FindRoute(number, Goal.Cell, person.HomeY[entry], person.HomeX[entry], person.Y, person.X))
            {
                KeepRoute(person.HomeY[entry], person.HomeX[entry], number);
                person.Barred = 0;
                return true;
            }
            person.Barred = noWay;
        }
        Stroll(entry, number, 0);
        return looks;
    }

    /// <summary>A person comes from another floor by the ladder that is nearest to its goal.</summary>
    private void ComeByLadder(int entry, int number)
    {
        var person = State.Person(number);
        int goalX = person.HomeX[entry], goalY = person.HomeY[entry];
        if (!FindRoute(number, person.Doing == Ultima5Person.ComesFromAbove ? Goal.LadderUp : Goal.LadderDown, 0, 0, goalY, goalX))
            return;
        int x = State.StepX, y = State.StepY;
        if (!FindRoute(number, Goal.Cell, goalY, goalX, y, x))
            return;
        KeepRoute(goalY, goalX, number);
        PutPerson(State.Floor, y, x, number);
        person.Doing = Ultima5Person.WalksToGoal;
    }

    private void GoToLadder(int number)
    {
        var person = State.Person(number);
        if (!FindRoute(number, person.Doing == Ultima5Person.GoesUp ? Goal.LadderUp : Goal.LadderDown, 0, 0, person.Y, person.X))
            return;
        int x = State.StepX, y = State.StepY;
        if (!FindRoute(number, Goal.Cell, y, x, person.Y, person.X))
            return;
        KeepRoute(y, x, number);
        person.Doing = Ultima5Person.WalksToLadder;
    }

    /// <summary>Whether a person stands on a ladder that leads the right way, or on stairs (NPC_acda).</summary>
    private bool IsOnLadder(int entry, int number)
    {
        var person = State.Person(number);
        var thing = State.Object(person.Object);
        var ground = State.Cell(thing.Y, thing.X);
        return ground == ((sbyte)person.HomeFloor[entry] < (sbyte)State.Floor ? LadderDown : LadderUp) || (ground & 0xF4) == Stairs;
    }

    /// <summary>How a person behaves at its place (NPC_af90).</summary>
    private void Behave(int entry, int number)
    {
        const int near = 3;
        var person = State.Person(number);
        switch (person.Behaviour[entry])
        {
            case Ultima5Person.StrollsNear:
                Stroll(entry, number, near);
                break;
            case Ultima5Person.Strolls:
                Stroll(entry, number, 0);
                break;
            case Ultima5Person.Flees or Ultima5Person.AttacksWhenNear when Steps(person.X, person.Y, State.X, State.Y) > near:
                break;
            case Ultima5Person.StrollsOrGreets when Steps(person.HomeX[entry], person.HomeY[entry], State.X, State.Y) > near:
                Stroll(entry, number, near);
                break;
            case >= Ultima5Person.Flees and <= Ultima5Person.Attacks:
                SeekParty(entry, number);
                break;
        }
    }

    /// <summary>The steps between two cells (NPC_a930).</summary>
    private static int Steps(int x, int y, int otherX, int otherY) => Math.Abs(x - otherX) + Math.Abs(y - otherY);

    /// <summary>The cell next to a person, left in StepX and StepY: 1 east, 2 north, 3 west, 4 south (NPC_a8c2).</summary>
    private void StepFrom(Ultima5Person person, int direction)
    {
        State.StepX = (short)(person.X + direction switch { 1 => 1, 3 => -1, _ => 0 });
        State.StepY = (short)(person.Y + direction switch { 4 => 1, 2 => -1, _ => 0 });
    }

    private void MovePerson(Ultima5Person person, short x, short y)
    {
        var thing = State.Object(person.Object);
        (person.X, person.Y) = (x, y);
        (thing.X, thing.Y) = ((byte)x, (byte)y);
        SightChanged |= 2;
    }

    /// <summary>
    /// Half of the time, a step in a direction chosen at random (NPC_aee0), if it is free and not further than a number of steps from the person's
    /// place. No number sets no bounds.
    /// </summary>
    private void Stroll(int entry, int number, int bounds)
    {
        const int moves = 8;
        if ((Random.Next(255) & moves) == 0)
            return;
        var person = State.Person(number);
        StepFrom(person, (Random.Next(64) & 3) + 1);
        int x = State.StepX, y = State.StepY;
        if ((bounds == 0 || Steps(x, y, person.HomeX[entry], person.HomeY[entry]) <= bounds) && CanStand(entry, number, y, x) != 0)
            MovePerson(person, (short)x, (short)y);
    }

    /// <summary>
    /// A person comes to the party or runs from it (NPC_a974). One who is next to it speaks or attacks instead. The more restless ones
    /// now and then take another way.
    /// </summary>
    private void SeekParty(int entry, int number)
    {
        const int directions = 4, blocked = int.MaxValue, restless = 16;
        const byte talks = (byte)'t', attacks = (byte)'a';
        var person = State.Person(number);
        var behaviour = person.Behaviour[entry];
        var party = State.Object(0);
        var distance = Steps(person.X, person.Y, party.X, party.Y);
        if (distance == 1 && behaviour > Ultima5Person.Flees)
        {
            var greets = behaviour is Ultima5Person.StrollsOrGreets or Ultima5Person.Greets;
            if (!greets || person.Conversation != 0)
            {
                (State.Approach, State.Approaching) = (greets ? talks : attacks, (byte)number);
                return;
            }
        }
        Span<int> reaches = stackalloc int[directions + 1];
        for (var direction = 1; direction <= directions; direction++)
        {
            StepFrom(person, direction);
            int x = State.StepX, y = State.StepY;
            reaches[direction] = CanStand(-1, number, y, x) == 0 ? blocked : Steps(x, y, party.X, party.Y);
        }
        var chosen = 0;
        for (var direction = 1; direction <= directions; direction++)
        {
            var reach = reaches[direction];
            if (reach == blocked)
                continue;
            if (behaviour == Ultima5Person.Flees)
            {
                if (reach > distance && (chosen == 0 || Random.Next(1) != 0))
                    chosen = direction;
            }
            else if (reach < distance)
            {
                chosen = direction;
                break;
            }
        }
        if (behaviour is Ultima5Person.Greets or Ultima5Person.Attacks && Random.Next(63) < restless)
        {
            var other = chosen;
            for (var direction = 1; direction <= directions; direction++)
                if (direction != chosen && reaches[direction] != blocked && (other == chosen || Random.Next(63) < restless))
                    other = direction;
            chosen = other;
        }
        if (chosen == 0)
            return;
        StepFrom(person, chosen);
        MovePerson(person, State.StepX, State.StepY);
    }

    /// <summary>
    /// Whether a person can stand in a cell (NPC_ae2e): 0 no, 1 yes, 2 it is the place of an entry of the schedule. Nobody sits down on the way, and
    /// a Shadowlord goes through everything.
    /// </summary>
    private int CanStand(int entry, int number, int y, int x)
    {
        if (x is < 0 or >= Ultima5State.MapSide || y is < 0 or >= Ultima5State.MapSide)
            return 0;
        var person = State.Person(number);
        var ground = State.Cell(y, x);
        var way = person.Tile == Shadowlord || Kind(ground) == 0x30 ? 1 :
            Kind(ground) == Chair && person.Doing != Ultima5Person.WalksToGoal ? 0 : CanWalk(entry, number, State.Floor, y, x);
        return FindObjectBackwards(x, y, State.Floor) == 0 ? way : 0;
    }

    /// <summary>The same for the ground alone (NPC_ad6c). Ladders are for those who look for one.</summary>
    private int CanWalk(int entry, int number, int floor, int y, int x)
    {
        var person = State.Person(number);
        if (entry >= 0 && person.HomeX[entry] == x && person.HomeY[entry] == y && person.HomeFloor[entry] == floor)
            return 2;
        var ground = State.Cells[y * Ultima5State.MapSide + x];
        if (person.Doing == Ultima5Person.WalksToLadder && ground is LadderUp or LadderDown)
            return 1;
        return (rules.PeoplesBarriers[ground >> 3] & 0x80 >> (ground & 7)) == 0 ? 1 : 0;
    }
}
