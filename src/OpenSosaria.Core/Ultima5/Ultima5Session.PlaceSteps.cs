using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>Steps, stairs, ladders, the ground and the horses of a place. See docs/re/ultima5/places.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>A step in a place (TOWN_87d0), which may lead up or down stairs, or out of it.</summary>
    /// <returns>Whether the party leaves the place.</returns>
    private async Task<bool> StepInPlace(int direction)
    {
        const int last = Ultima5State.MapSide - 1;
        if (State.Vehicle == OnFoot || IsRiding)
            SoundSteps();
        var (rows, columns) = StepOf(direction);
        int x = State.X + columns, y = State.Y + rows, heading = HeadingOf(direction);
        FaceInPlace(heading);
        PrintText(NameOf(direction));
        var ground = ViewCell(rows, columns);
        var thing = FindObject(x, y, State.Floor);
        var isFree = thing == 0 || CanBoardFrom(thing) || thing is SleepingPerson or LastCorpse && State.Vehicle is < ShipUnderSail or >= 0x30;
        if (!isFree || !CanEnter(ground, State.Vehicle))
        {
            PrintText("blocked");
            Cue(Ultima5Cue.Blocked);
            Tone(200, 165);
            return false;
        }
        if (x is >= 0 and <= last && y is >= 0 and <= last)
        {
            (State.X, State.Y) = ((byte)x, (byte)y);
            SightChanged = 1;
            if (IsRiding)
                SoundSteps();
            TakeStairs(ground, heading);
            return false;
        }
        PrintText("leave");
        int key;
        do
            key = await ReadCommandKey(Ultima5Input.YesNo, "YN" + EscapeKey);
        while (key is not ('Y' or 'N' or Ultima5Keys.Escape));
        if (key != 'Y')
        {
            PrintText("leave-no");
            return false;
        }
        PrintText("leave-yes");
        var isBelow = State.Location == SunlessPlace;
        PrintText(isBelow ? "leave-underworld" : "leave-britannia");
        State.Floor = isBelow ? Underworld : (byte)0;
        State.DoorTile = 0;
        (State.X, State.Y, State.Location) = (rules.PlaceColumns[State.Location - 1], rules.PlaceRows[State.Location - 1], 0);
        PlayWorldMusic();
        return true;
    }

    /// <summary>The vehicle faces the way it goes (TOWN_874c).</summary>
    private void FaceInPlace(int heading)
    {
        switch (Kind(State.Vehicle))
        {
            case Horse or Carpet:
                var isHorse = Kind(State.Vehicle) == Horse;
                PrintText(isHorse ? "ride" : "fly");
                if (heading % 2 == 1)
                    State.Vehicle = (byte)((isHorse ? RiddenHorse : Carpet) + heading / 2);
                break;
            case Skiff or Ship or ShipUnderSail:
                if (IsInSkiff)
                    PrintText("row");
                State.Vehicle = (byte)(Kind(State.Vehicle) + heading);
                break;
        }
    }

    /// <summary>
    /// Stairs lead up in the direction they face and down in the opposite one (TOWN_86fe). To one who comes from a side they are floor.
    /// </summary>
    private void TakeStairs(byte ground, int heading)
    {
        if (Kind(ground) != Stairs)
            return;
        Redraw();
        var facing = ground - Stairs;
        if (facing == heading)
            ChangeFloor(1);
        else if (facing == (heading ^ 2))
            ChangeFloor(-1);
    }

    private void ChangeFloor(int storeys)
    {
        State.Floor += (byte)storeys;
        PrintText(storeys > 0 ? "stairs-up" : "stairs-down");
        LoadFloor(true);
    }

    /// <summary>
    /// Klimb in a place (TOWN_8d52): a ladder or grate where the party stands, else over a fence or a pile of rocks.
    /// </summary>
    internal async Task<int> KlimbInPlace()
    {
        PrintText("klimb");
        if (IsRiding)
        {
            PrintText("klimb-on-foot");
            return Refused;
        }
        var ground = State.Cell(State.Y, State.X);
        if (ground is LadderUp or LadderDown or Grate)
        {
            Redraw();
            ChangeFloor(ground == LadderUp ? 1 : -1);
            return TurnTaken;
        }
        if (!await ChooseDirection())
            return TurnTaken;
        if (State.Cell(State.Y + State.StepY, State.X + State.StepX) is not (RockPile or FenceFirst or FenceLast))
        {
            PrintText("what");
            return Refused;
        }
        State.X += (byte)State.StepX;
        State.Y += (byte)State.StepY;
        SightChanged = 1;
        Redraw();
        return TurnTaken;
    }

    /// <summary>
    /// The ground works on the party (TOWN_90d2): sleepers may wake, loose bricks give way, swamps poison and lava and fires burn. Then
    /// the turn ends.
    /// </summary>
    private void TreadPlace()
    {
        const int wakes = 15;
        for (var index = 0; index < State.PartyCount; index++)
            if (State.Character(index).Status == Ultima5Character.Asleep && Random.Next(wakes) == wakes)
                State.Character(index).Status = Ultima5Character.Good;
        while (State.Cell(State.Y, State.X) == LooseBrick && !IsOnCarpet)
        {
            PrintText("trapdoor");
            var vehicle = State.Vehicle;
            State.Vehicle = 0;
            Redraw();
            HurtAll();
            State.Vehicle = vehicle;
            if (State.Location == Stonegate)
            {
                DieInLava();
                EndTurn();
                return;
            }
            State.Floor--;
            LoadFloor(true);
        }
        var ground = State.Cell(State.Y, State.X);
        if (ground == Swamp && State.Vehicle == OnFoot)
            for (var index = 0; index < State.PartyCount; index++)
            {
                var character = State.Character(index);
                if (character.Status is Ultima5Character.Dead or Ultima5Character.Poisoned || Random.Next(29) <= character.Dexterity)
                    continue;
                PrintText("poisoned-place");
                character.Status = Ultima5Character.Poisoned;
                ShowParty();
            }
        else if (ground is Fireplace or Lava)
        {
            Redraw();
            PrintText("burning-place");
            HurtAll();
        }
        EndTurn();
    }

    /// <summary>Below the trapdoors of Stonegate lies lava, and nobody survives.</summary>
    private void DieInLava()
    {
        SetColour(Black);
        Fill(CellSize, CellSize, 0xB7, 0xB7);
        for (var frequency = 1000; frequency > 250; frequency--)
        {
            StartTone(frequency);
            Count(40);
        }
        EndTone();
        State.Cells.AsSpan().Fill(Lava);
        SightChanged = 1;
        State.Objects.Clear();
        for (var index = 0; index < State.PartyCount; index++)
        {
            var character = State.Character(index);
            (character.HitPoints, character.Status) = (0, Ultima5Character.Dead);
            Noise(500, 3000, 40);
            ShowParty();
        }
    }

    /// <summary>Horses that are not ridden wander, unless they stand next to a post or a rail (TOWN_8e48).</summary>
    private void MoveHorses()
    {
        for (var index = 0; index < Ultima5Object.Count; index++)
        {
            var horse = State.Object(index);
            if ((horse.Tile & 0xFE) != Horse || horse.Floor != State.Floor || Random.Next(1) != 0)
                continue;
            int x = horse.X, y = horse.Y;
            if (IsHitched(y + 1, x) || IsHitched(y, x + 1) || IsHitched(y - 1, x) || IsHitched(y, x - 1))
                continue;
            var tile = horse.Tile;
            if (Random.Next(1) == 0)
                y += Random.Next(1) * 2 - 1;
            else
            {
                var step = Random.Next(1) * 2 - 1;
                x += step;
                tile = (byte)(step < 0 ? Horse + 1 : Horse);
            }
            if (x is < 0 or >= Ultima5State.MapSide || y is < 0 or >= Ultima5State.MapSide || !CanEnter(State.Cell(y, x), Horse) ||
                FindObjectBackwards(x, y, State.Floor) != 0)
                continue;
            (horse.Tile, horse.Shown, horse.X, horse.Y) = (tile, tile, (byte)x, (byte)y);
            SightChanged |= 2;
        }

        bool IsHitched(int y, int x) => State.Cell(y, x) is HitchingPost or Rail;
    }
}
