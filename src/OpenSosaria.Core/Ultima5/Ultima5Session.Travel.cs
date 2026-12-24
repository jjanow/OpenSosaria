using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>Small commands of travel: board, X-it, klimb, ignite, new order and sleep in a bed. See docs/re/ultima5/commands.md.</summary>
public sealed partial class Ultima5Session
{
    private const byte UnseenOnFoot = 0x1D;

    /// <summary>
    /// Board (CMDS_c776) what lies where the party stands. A ship takes a skiff or a carpet on board. In places a horse that belongs to someone
    /// is refused.
    /// </summary>
    internal async Task<int> Board()
    {
        const byte weakHull = 10;
        await Task.CompletedTask;
        if (State.IsInDungeon)
        {
            PrintText("board-not-here");
            return TurnTaken;
        }
        var tile = FindObject(State.X, State.Y, State.Floor);
        var index = State.StepX;
        var isHorse = (tile & 0xFE) == Horse;
        if (isHorse && !State.IsOutdoors && PersonAt(index) is >= 0 and var owner && State.Person(owner).Conversation != 0)
        {
            PrintText("board-nay");
            return TurnTaken;
        }
        if (isHorse || tile == RolledCarpet || Kind(tile) == Skiff)
        {
            if (State.Vehicle is not (OnFoot or UnseenOnFoot))
            {
                PrintText("board-on-foot");
                return TurnTaken;
            }
            PrintText(isHorse ? "board-horse" : tile == RolledCarpet ? "board-carpet" : "board-skiff");
            State.Vehicle = isHorse ? (byte)(tile + RiddenHorse - Horse) : tile == RolledCarpet ? Carpet : tile;
            if (Kind(tile) == Skiff)
                PlayMusic(Ultima5Music.Water);
        }
        else if (Kind(tile) == Ship)
        {
            if (!(State.Vehicle is OnFoot or UnseenOnFoot || IsOnCarpet || IsInSkiff))
            {
                PrintText("board-on-foot");
                return TurnTaken;
            }
            var ship = State.Object(index);
            PrintText("board-ship");
            if (ship.Quality < weakHull)
                PrintText("board-damaged");
            var skiffs = ship.Extra;
            if (IsOnCarpet)
                State.Carpets++;
            if (IsInSkiff)
                skiffs++;
            if (skiffs == 0)
                PrintText("board-no-skiffs");
            if (!IsInSkiff)
                PlayMusic(Ultima5Music.Water);
            (State.Object(0).Quality, State.Object(0).Extra, State.Vehicle) = (ship.Quality, skiffs, tile);
            PartyChanged = true;
        }
        else
        {
            PrintText("what");
            return Refused;
        }
        SetObject(index, 0, 0, 0, 0, 0, 0);
        SightChanged |= 2;
        return TurnTaken;
    }

    /// <summary>Whether the party could step out next to where it is, onto land or into something it can board (CMDS_c6be).</summary>
    private bool IsLandNear()
    {
        return IsLand(-1, 0) || IsLand(1, 0) || IsLand(0, 1) || IsLand(0, -1);

        bool IsLand(int rows, int columns)
        {
            const int objectShown = 0;
            var ground = ViewCell(rows, columns);
            if (ground != objectShown)
                return CanEnter(ground, OnFoot);
            var thing = State.Shown[(ViewMiddle + rows) * ShownStride + ViewMiddle + columns];
            return thing == RolledCarpet || Kind(thing) is OnFoot or Ship or Horse or Skiff;
        }
    }

    /// <summary>
    /// X-it (CMDS_ce34): the party leaves what it is in, and that stays where it is. Away from land, it leaves a ship in one of its
    /// skiffs or on a carpet. It is refused in dungeons, for which the program tests for a place below 32 and above 41 at once.
    /// </summary>
    internal async Task ExitVehicle()
    {
        await Task.CompletedTask;
        if (State.IsInDungeon && !rules.PlaysAsProgram)
        {
            PrintText("board-not-here");
            return;
        }
        var ground = State.Cell(State.Y, State.X);
        var left = State.Vehicle;
        byte takes = OnFoot, skiffs = 0;
        switch (Kind(State.Vehicle))
        {
            case Horse:
                PrintText("exit-horse");
                left -= RiddenHorse - Horse;
                break;
            case Carpet when IsLandNear() || CanEnter(ground, OnFoot):
                PrintText("exit-carpet");
                left = RolledCarpet;
                break;
            case Carpet:
                PrintText("exit-no-land");
                return;
            case OnFoot:
                PrintText("exit-what");
                return;
            case ShipUnderSail:
                PrintText("exit-under-sail");
                return;
            case Ship:
                PrintText("exit-ship");
                skiffs = State.Object(0).Extra;
                if (IsLandNear())
                {
                    PlayMusic(Ultima5Music.Britannia);
                    break;
                }
                if (skiffs != 0)
                {
                    skiffs--;
                    takes = (byte)(left + Skiff - Ship);
                }
                else if (State.Carpets != 0)
                {
                    State.Carpets--;
                    takes = Carpet;
                }
                else
                {
                    PrintText("exit-no-skiffs");
                    return;
                }
                break;
            case Skiff when !IsLandNear():
                PrintText("exit-no-land");
                return;
            case Skiff when (ground & 0xFE) == WideBridge:
                PrintText("board-not-here");
                return;
            case Skiff:
                PrintText("exit-skiff");
                PlayMusic(Ultima5Music.Britannia);
                break;
        }
        State.Vehicle = takes;
        var index = FindFreeObject();
        SetObject(index, left, left, State.X, State.Y, State.Floor, State.Object(0).Quality);
        State.Object(index).Extra = skiffs;
        ShowParty();
    }

    /// <summary>
    /// Klimb in Britannia (CMDS_dba0): mountains need a grapple, and the less dexterous fall. Peaks cannot be climbed.
    /// </summary>
    internal async Task KlimbOutdoors()
    {
        if (State.Grapples == 0)
        {
            PrintText("klimb-no-grapple");
            return;
        }
        if (State.Vehicle != OnFoot)
        {
            PrintText("klimb-outdoors-on-foot");
            return;
        }
        if (!await ChooseDirection())
            return;
        int columns = State.StepX, rows = State.StepY;
        var ground = State.Cell(State.Y + rows, State.X + columns);
        if (ground != Mountains)
        {
            PrintText(ground == Peaks ? "klimb-impassable" : "klimb-not-climbable");
            return;
        }
        for (var index = 0; index < State.PartyCount; index++)
        {
            var character = State.Character(index);
            if (character.Status == Ultima5Character.Dead || Random.Next(30, 1) <= character.Dexterity)
                continue;
            PrintText("klimb-fell");
            Hurt(index, Random.Next(5, 1));
        }
        MoveOutdoors(rows, columns);
    }

    /// <summary>Ignite a torch (CMDS_cd18). In a dungeon it burns shorter, but adds to one that burns already.</summary>
    internal void IgniteTorch()
    {
        const byte aboveGround = 240, shortest = 112;
        if (State.Torches == 0)
        {
            PrintText("ignite-none");
            return;
        }
        State.Torches--;
        if (State.IsInDungeon)
            Raise(ref State.TorchLight, Random.Next(15) + shortest, 0xFF);
        else
            State.TorchLight = aboveGround;
    }

    /// <summary>New order (CMDS_cd5c): two members change places. The Avatar must lead.</summary>
    internal async Task NewOrder()
    {
        PrintText("order-swap");
        var first = await ChooseMember();
        if (!IsAllowed(first))
            return;
        PrintText("order-with");
        var second = await ChooseMember();
        if (!IsAllowed(second))
            return;
        PrintText("order-end");
        var kept = Record(first).ToArray();
        Record(second).CopyTo(Record(first));
        kept.CopyTo(Record(second));
        PartyChanged = true;

        Span<byte> Record(int member) => State.Save.AsSpan(2 + member * Ultima5Character.Length, Ultima5Character.Length);

        bool IsAllowed(int member)
        {
            if (member == NoMember)
            {
                PrintText("order-nobody");
                return false;
            }
            Print(State.Character(member).Name);
            if (member != 0)
                return true;
            PrintText("order-line");
            Print(State.Character(0).Name);
            PrintText("order-must-lead");
            return false;
        }
    }

    /// <summary>
    /// Hole up in a bed (CMDS_c4d2) for up to nine hours, while people go about. One whose bed it is throws the party out. Nobody heals or eats
    /// by it as in a camp, but each turn of ten minutes does its work. Past midnight the program counts an hour too many.
    /// </summary>
    internal async Task SleepInBed()
    {
        const int turnsAwake = 16, midnight = 24, hoursOfNight = 23, thrownOut = -1;
        PrintText("bed-hours");
        int key;
        do
            key = await ReadCommandKey(Ultima5Input.Number, "0123456789 ");
        while (key is not (' ' or >= '0' and <= '9'));
        if (key is ' ' or '0')
            return;
        Put((byte)key);
        Put((byte)'\n');
        var until = State.Hour + key - '0';
        if (until >= midnight)
            until -= rules.PlaysAsProgram ? hoursOfNight : midnight;
        for (var turn = 0; turn < turnsAwake; turn++)
        {
            MovePeople(State.Hour);
            Redraw();
            if (State.Approach == 'a')
                return;
        }
        var active = State.ActivePlayer;
        ChangeStatus(Ultima5Character.Good, Ultima5Character.Asleep);
        ShowParty();
        PrintText("bed-sleep");
        var songBefore = PlayMusic(Ultima5Music.Rest);
        SetColour(Black);
        Fill(CellSize, CellSize, 0xB7, 0xB7);
        var hour = State.Hour;
        while (State.Hour != until)
        {
            PassTime(10);
            if (hour != State.Hour && State.Hour is Dusk or Dawn)
                SwitchGates();
            hour = State.Hour;
            ShowSky();
            EndTurn();
            ShowParty();
            PlacePeople();
            if (FindObject(State.X, State.Y, State.Floor) != 0)
            {
                until = thrownOut;
                break;
            }
            Pause(1);
        }
        if (until == thrownOut)
            PrintText("bed-thrown-out");
        ChangeStatus(Ultima5Character.Asleep, Ultima5Character.Good);
        State.ActivePlayer = active;
        State.X++;
        SightChanged = 1;
        State.Object(0).X++;
        ShowParty();
        Redraw();
        PlayMusic(songBefore);

        void ChangeStatus(byte from, byte to)
        {
            for (var index = 0; index < State.PartyCount; index++)
                if (State.Character(index).Status == from)
                    State.Character(index).Status = to;
        }
    }
}
