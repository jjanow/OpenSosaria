using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>Fire and push. See docs/re/ultima5/commands.md.</summary>
public sealed partial class Ultima5Session
{
    private const int CannonBall = 1;

    /// <summary>
    /// Fire (CMDS_ca6a). In places the first cannon next to the party, looked for north, east, south and west, shoots the way it points. The ball
    /// flies four cells and breaks doors, and whoever it hits is gone. That costs karma and brings the guards.
    /// </summary>
    internal async Task FireCannon()
    {
        const int range = 4;
        const byte karma = 5;
        if (State.IsInDungeon)
        {
            PrintText("what");
            return;
        }
        if (State.IsOutdoors)
        {
            await FireShipsCannon();
            return;
        }
        SetPlaceCell(State.DoorY, State.DoorX, State.DoorTile);
        ReadOnlySpan<int> sides = [North, East, South, West];
        var side = 0;
        while (side < sides.Length && Kind(CellBeside(sides[side])) != Cannon)
            side++;
        if (side == sides.Length)
        {
            PrintText("what");
            return;
        }
        var (rows, columns) = StepOf(sides[side]);
        int x = State.X + columns, y = State.Y + rows, fromColumn = ViewMiddle + columns, fromRow = ViewMiddle + rows;
        (rows, columns) = StepOf(sides[CellBeside(sides[side]) & 3]);
        PrintText("fire-boom");
        Cue(Ultima5Cue.Cannon);
        Slide(1000, 200, 5, 300);
        CallGuards();
        bool hitsDoor = false, hitsThing = false;
        int hit = 0, flown = 0;
        while (!hitsDoor && !hitsThing && flown < range)
        {
            flown++;
            x += columns;
            y += rows;
            var tile = FindObjectBackwards(x, y, State.Floor);
            if (tile == 0)
                hitsDoor = State.Cell(y, x) is >= FirstOddDoor and <= Portcullis or >= FirstDoor and <= LastDoor;
            else if (tile >= OnFoot && (tile & 0xF8) != LordBritish || (tile & 0xFE) == Horse)
                (hitsThing, hit) = (true, State.StepX);
        }
        FireAt(CannonBall, fromRow + rows * flown, fromColumn + columns * flown, fromRow, fromColumn);
        if (hitsDoor || hitsThing)
            FlashCell(y, x);
        if (hitsDoor)
        {
            PrintText("fire-door");
            State.Cell(y, x) = Cobble;
            SightChanged = 1;
            State.DoorTile = 0;
        }
        if (!hitsThing)
            return;
        if (hit == 0)
        {
            HurtAll();
            return;
        }
        SetObject(hit, 0, 0, 0, 0, 0, 0);
        SightChanged |= 2;
        Lower(ref State.Karma, karma);
        if (PersonAt(hit) is >= 0 and var number)
        {
            LosePerson(number);
            RemovePerson(number);
        }

        byte CellBeside(int direction)
        {
            var (down, right) = StepOf(direction);
            return ViewCell(down, right);
        }
    }

    /// <summary>
    /// A ship fires a broadside (CMDS_c8e2), three cells far. A hit takes 1 to 20 from the quality of a creature or the hull of a ship. Below 0 it is
    /// gone.
    /// </summary>
    private async Task FireShipsCannon()
    {
        const int range = 3, strongest = 20;
        if (!IsShip(State.Vehicle))
        {
            PrintText("what");
            return;
        }
        if (!await ChooseDirection())
            return;
        int columns = State.StepX, rows = State.StepY;
        var isShipSideways = (State.Vehicle & 1) != 0;
        if (columns != 0 == isShipSideways)
        {
            PrintText("fire-broadside");
            return;
        }
        Cue(Ultima5Cue.Cannon);
        Slide(1000, 200, 5, 300);
        for (var distance = 1; distance <= range; distance++)
        {
            int x = State.X + columns * distance, y = State.Y + rows * distance;
            var tile = FindObject(x, y, State.Floor);
            if (!IsCreature(tile) || Kind(tile) == Whirlpool)
                continue;
            var index = State.StepX;
            var thing = State.Object(index);
            if (!FireAt(CannonBall, thing.Y - State.Y + ViewMiddle, thing.X - State.X + ViewMiddle, ViewMiddle, ViewMiddle))
                return;
            Redraw();
            FlashCell(y, x);
            thing.Quality -= (byte)Random.Next(strongest, 1);
            if (thing.Quality < 0x80)
                return;
            SetObject(index, 0, 0, 0, 0, 0, 0);
            SightChanged |= 2;
            return;
        }
        FireAt(CannonBall, rows * range + ViewMiddle, columns * range + ViewMiddle, ViewMiddle, ViewMiddle);
    }

    /// <summary>Furniture and plants that can be moved (CMDS_d43a).</summary>
    private static bool IsMovable(byte tile) => tile is Plant or >= Chair and < Chair + 4 or 0xA5 or 0xA6 or 0xA8 or 0xA9 or >= 0xAD and <= 0xAF or >= Cannon and < Cannon + 4;

    /// <summary>
    /// Push (CMDS_d59a). A thing moves on if there is floor behind it, else it changes places with the party. Chairs and cannons turn with it. In a fight
    /// the one whose turn it is pushes. When nothing moves then, the
    /// program leaves that fighter's place where it keeps the party's.
    /// </summary>
    internal async Task Push()
    {
        SetPlaceCell(State.DoorY, State.DoorX, State.DoorTile);
        if (!await ChooseDirection())
            return;
        int columns = State.StepX, rows = State.StepY;
        var (partyX, partyY) = (State.X, State.Y);
        var isInFight = State.Location >= FirstFight;
        if (isInFight)
            (State.X, State.Y) = (Actor(State.Acting).X, Actor(State.Acting).Y);
        int x = State.X + columns, y = State.Y + rows;
        if (isInFight && PressPlate(y, x))
        {
            LeavePlace();
            return;
        }
        var tile = State.Cell(y, x);
        if (FindObject(x, y, State.Floor) != 0 || !IsMovable(tile))
        {
            PrintText("push-fixed");
            LeavePlace();
            return;
        }
        var floor = Kind(tile) == Cannon ? CannonFloor : Cobble;
        var turns = Kind(tile) is Chair or Cannon;
        var heading = (rows, columns) switch { (0, 1) => 1, (1, 0) => 2, (0, -1) => 3, _ => 0 };
        if (FindObject(x + columns, y + rows, State.Floor) == 0 && State.Cell(y + rows, x + columns) == floor)
        {
            PrintText("push-pushed");
            State.Cell(y + rows, x + columns) = turns ? (byte)(Kind(tile) + heading) : tile;
            State.Cell(y, x) = floor;
        }
        else if (State.Cell(State.Y, State.X) == floor)
        {
            PrintText("push-pulled");
            State.Cell(State.Y, State.X) = turns ? (byte)(Kind(tile) + (heading ^ 2)) : tile;
            State.Cell(y, x) = floor;
        }
        else
        {
            PrintText("push-stuck");
            LeavePlace();
            return;
        }
        State.X += (byte)columns;
        State.Y += (byte)rows;
        SightChanged = 1;
        if (!isInFight)
            return;
        var actor = Actor(State.Acting);
        actor.X += (byte)columns;
        actor.Y += (byte)rows;
        var thing = State.Object(actor.Number);
        thing.X += (byte)columns;
        thing.Y += (byte)rows;
        (State.X, State.Y) = (partyX, partyY);
        Redraw();

        void LeavePlace()
        {
            if (!rules.PlaysAsProgram)
                (State.X, State.Y) = (partyX, partyY);
        }
    }
}
