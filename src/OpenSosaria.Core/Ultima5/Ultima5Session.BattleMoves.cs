namespace OpenSosaria.Core;

/// <summary>How the player's side moves on the field and leaves it. See docs/re/ultima5/battle.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>A member becomes the active player, if awake and not charmed (routine defa).</summary>
    internal bool SetActiveInFight(int member)
    {
        const Ultima5ActorFlags unable = Ultima5ActorFlags.Gone | Ultima5ActorFlags.Asleep | Ultima5ActorFlags.Swallowed;
        PrintText("fight-set-active");
        for (var index = 0; index < Ultima5Actor.Count; index++)
        {
            var actor = Actor(index);
            if (!actor.IsMember || IsHostile(index) || actor.Number != member)
                continue;
            if (actor.Is(unable))
                break;
            State.ActivePlayer = (byte)member;
            ShowActor(index);
            Put((byte)'\n');
            ShowParty();
            return true;
        }
        PrintText("fight-active-invalid");
        return false;
    }

    /// <summary>All leave at once, once the foes are beaten, or when only charmed foes are left (routine d76c). Rooms of dungeons have no such way out.</summary>
    internal bool EscapeFight()
    {
        PrintText("escape");
        var isRefused = false;
        for (var index = 0; index < Ultima5Actor.Count && !isRefused; index++)
        {
            if (!Actor(index).IsMember || Actor(index).Is(Ultima5ActorFlags.Gone))
                continue;
            if ((FightKind & RoomFight) == 0 && IsWon != 0)
                break;
            PrintText((FightKind & RoomFight) == 0 ? "escape-not-yet" : "escape-not-here");
            isRefused = true;
        }
        if (!isRefused)
        {
            Put((byte)'!');
            for (var index = 0; index < Ultima5Actor.Count; index++)
                if (!Actor(index).IsFree)
                {
                    RemoveActor(index);
                    Redraw();
                }
            for (var index = 0; index < Ultima5Object.Count; index++)
                if (State.Object(index).Tile != 0)
                {
                    RemoveThing(index);
                    Redraw();
                }
            SoundLeaving();
        }
        PartyChanged = true;
        return !isRefused;
    }

    /// <summary>One leaves the field by a side or a ladder (routine db32). In a room all must take the same way.</summary>
    internal bool LeaveFightField(int side, int index)
    {
        if (IsShip(State.Vehicle))
        {
            PrintText("stay-with-ship");
            return false;
        }
        if (Actor(index).IsMember)
        {
            if (ExitUsed == 0)
                ExitUsed = (byte)side;
            else if (side != ExitUsed && (FightKind & RoomFight) != 0)
            {
                PrintText("same-exit");
                SoundBlocked();
                return false;
            }
        }
        State.FrameBlinks = 1;
        CountSides();
        PrintText(State.StepX == 0 ? "leave-field" : "escape-field");
        SoundLeaving();
        State.ActivePlayer = None;
        RemoveActor(index);
        ShowParty();
        Redraw();
        return true;
    }

    /// <summary>A step, or a step off the field (routine dbd6).</summary>
    internal bool MoveInFight(int key, int index)
    {
        PrintText(key switch { West => "fight-west", East => "fight-east", North => "fight-north", _ => "fight-south" });
        var actor = Actor(index);
        var x = actor.X + key switch { West => -1, East => 1, _ => 0 };
        var y = actor.Y + key switch { North => -1, South => 1, _ => 0 };
        if (!IsOnField(y, x))
            return LeaveFightField(key, index);
        if (!CanStandInFight(y, x, State.Object(actor.Thing).Tile))
        {
            PrintText("fight-blocked");
            SoundBlocked();
            return false;
        }
        MoveActor(index, x, y);
        SoundSteps();
        PressPlate(y, x);
        return true;
    }

    private void SoundBlocked() => Tone(200, 165);

    private void MoveActor(int index, int x, int y)
    {
        var actor = Actor(index);
        var thing = State.Object(actor.Thing);
        (actor.X, actor.Y) = (thing.X, thing.Y) = ((byte)x, (byte)y);
    }

    /// <summary>
    /// A ladder or grate leads out of a dungeon's battlefield. Elsewhere one climbs over a fence or the rubble of a gargoyle (routine dcea).
    /// </summary>
    internal async Task<bool> KlimbInFight()
    {
        const byte ladderUp = 0xC8, ladderDown = 0xC9, grate = 0x86, rubble = 0x4C;
        PrintText("fight-klimb");
        var cell = State.Cell(State.Y, State.X);
        if ((FightKind & DungeonFight) != 0 && cell == ladderUp && State.HasDoubleLadder != 0)
        {
            PrintText("up-or-down");
            int key;
            do
                key = await ReadCommandKey(Ultima5Input.Choice, "UD");
            while (key is not (North or South or 'U' or 'D'));
            if (key is South or 'D')
                cell = ladderDown;
        }
        if (cell == ladderUp)
        {
            PrintText("fight-up");
            return LeaveFightField(ExitUp, State.Acting);
        }
        if (cell == ladderDown || cell == grate && (FightKind & RoomFight) != 0)
        {
            PrintText("fight-down");
            return LeaveFightField(ExitDown, State.Acting);
        }
        if (!await ChooseDirection())
            return true;
        var (x, y) = (State.X + State.StepX, State.Y + State.StepY);
        if (State.Cell(y, x) != rubble || FindObjectBackwards(x, y, 0) != 0)
        {
            PrintText("fight-klimb-what");
            return false;
        }
        MoveActor(State.Acting, x, y);
        PressPlate(y, x);
        return true;
    }

    /// <summary>The mirror in Doom takes in the one who stands before it, and the game ends (routine de24).</summary>
    internal void EnterMirror()
    {
        const int before = 2, row = 1;
        const byte mirror = 0x3C;
        var actor = Actor(State.Acting);
        if (actor.IsFree || actor.Is(Ultima5ActorFlags.Gone) || actor.Y != before || (State.Shown[row * ShownStride + actor.X] & 0xFC) != mirror)
            return;
        ExitUsed = ExitMirror;
        Put((byte)'\n');
        ShowActor(State.Acting);
        PrintText("is-absorbed");
        Cue(Ultima5Cue.Apparition);
        SoundLeaving();
        State.ActivePlayer = None;
        ShowParty();
        RemoveActor(State.Acting);
        Redraw();
    }

    /// <summary>
    /// The first member who is charmed comes to and falls asleep, and loses a sword of chaos (routine e14e). It happens when nobody is left to
    /// fight against.
    /// </summary>
    /// <returns>Which one, or -1.</returns>
    internal int FreeCharmed()
    {
        for (var index = 0; index < Ultima5State.PartySize; index++)
        {
            var actor = Actor(index);
            if (!actor.Is(Ultima5ActorFlags.Charmed) || !actor.IsMember)
                continue;
            actor.Clear(Ultima5ActorFlags.Charmed);
            Print(State.Character(actor.Number).Name);
            PrintText("passes-out");
            SoundPossession();
            TakeOff(Ultima5Attack.SwordOfChaos, actor.Number);
            PutToSleep(index);
            return index;
        }
        return -1;
    }

    private void SoundPossession() => Sweep(2, 1000, 30000, 1, 0xC1C);

    /// <summary>Takes a thing off all who wear it (routine dab4).</summary>
    /// <returns>How many there were.</returns>
    internal int TakeOffAll(int thing)
    {
        var count = 0;
        for (var member = 0; member < State.PartyCount; member++)
            if (TakeOff(thing, member))
                count++;
        return count;
    }
}
