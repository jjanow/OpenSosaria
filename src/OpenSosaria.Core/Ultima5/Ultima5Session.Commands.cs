namespace OpenSosaria.Core;

/// <summary>The game's main loop and the commands' letters.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>What a command tells the loop that called it.</summary>
    internal const int NoTurn = 0, TurnTaken = 1, TalkedToPlace = 2;
    /// <summary>
    /// A command that came to nothing, or ends with a line of text. It takes its turn like any other. In the program some of them take none, because it
    /// takes the result of printing for the command's own. Keys that are no command never take a turn.
    /// </summary>
    private int Refused => rules.PlaysAsProgram ? NoTurn : TurnTaken;
    /// <summary>A turn in which the people of a place stand still. The program takes what the speaker's port holds after a sound for the result.</summary>
    internal const int TurnWithoutPeople = 4;

    /// <summary>The game from the moment that a saved game is loaded, until the party quits (routine 0000).</summary>
    internal async Task Play()
    {
        ShowParty();
        var fromDungeon = false;
        while (true)
        {
            var arrives = false;
            if (State.IsOutdoors)
            {
                await PlayOutdoors();
                (arrives, fromDungeon) = (true, false);
            }
            if (State.IsOutdoors)
                return;
            if (State.Location < FirstDungeon)
            {
                EnterPlace(arrives || fromDungeon ? 1 : 0);
                await PlayInPlace();
                fromDungeon = false;
            }
            else
            {
                await PlayInDungeon(arrives);
                fromDungeon = true;
            }
            files.Read(ObjectsFile()).AsSpan(0, State.Objects.Length).CopyTo(State.Objects);
            if (State.IsOutdoors && State.Floor != 0)
                files.Write(ObjectsFile(), State.Objects);
        }
    }

    /// <summary>The file with the objects of Britannia or of the Underworld (routine a5f8).</summary>
    internal string ObjectsFile() => State.Floor == 0 ? "BRIT.OOL" : "UNDER.OOL";

    /// <summary>A command by its letter (routine 3178).</summary>
    internal async Task<int> RunCommand(int key)
    {
        const byte bed = 0xAB, lastDungeon = 0x28;
        const int bufferKey = 0xFC;
        var isAbove = State.Location < FirstDungeon;
        switch (key)
        {
            case ' ' when State.IsOutdoors && SailsAreUp != 0:
                PrintText("sheets-in-irons");
                SailsAreUp = 0;
                return TurnTaken;
            case ' ':
                PrintText("space-pass");
                return TurnTaken;
            case 'A':
                return State.IsOutdoors ? await AttackOutdoors() : isAbove ? await AttackInPlace() : await AttackInDungeon();
            case 'B':
                PrintText("board");
                return await Board();
            case 'C':
                PrintText("cast");
                return await Cast();
            case 'D':
                return Refuse("d-what");
            case 'E':
                if (State.IsOutdoors)
                    return await EnterFromOutdoors();
                PrintText("enter-what");
                return TurnTaken;
            case 'F':
                PrintText("fire");
                await FireCannon();
                return TurnTaken;
            case 'G':
                if (isAbove)
                    PrintText("get");
                await Get();
                return TurnTaken;
            case 'H':
                if (!State.IsInPlace)
                {
                    await HoleUp();
                    return TurnTaken;
                }
                PrintText("hole-up");
                if (State.Cell(State.Y, State.X) == bed)
                    await SleepInBed();
                else
                    PrintText("only-in-bed");
                return TurnTaken;
            case 'I':
                PrintText("ignite");
                IgniteTorch();
                return TurnTaken;
            case 'J':
                PrintText("jimmy");
                await Jimmy();
                return TurnTaken;
            case 'K':
                if (State.IsInPlace)
                    return await KlimbInPlace();
                if (!State.IsOutdoors)
                    return await KlimbInDungeon();
                PrintText("klimb");
                await KlimbOutdoors();
                return TurnTaken;
            case 'L':
                PrintText("look");
                if (isAbove || State.Location > lastDungeon)
                {
                    Put((byte)'-');
                    await Look();
                }
                else
                {
                    PrintText("dots");
                    await LookInDungeon();
                }
                return TurnTaken;
            case 'M':
                PrintText("mix");
                await MixReagents();
                return TurnTaken;
            case 'N':
                PrintText("new-order");
                await NewOrder();
                return TurnTaken;
            case 'O':
                PrintText("open");
                await Open();
                return TurnTaken;
            case 'P':
                if (!isAbove && State.Location <= lastDungeon)
                {
                    PrintText("push-not-here");
                    return Refused;
                }
                PrintText("push");
                await Push();
                return TurnTaken;
            case 'Q':
                PrintText("quit");
                await Quit();
                return NoTurn;
            case 'R':
                PrintText("ready");
                await Ready();
                return TurnTaken;
            case 'S':
                PrintText(isAbove ? "search-where" : "search");
                await Search();
                return TurnTaken;
            case 'T':
                if (State.IsOutdoors)
                {
                    PrintText("talk-outdoors");
                    if (await ChooseDirection())
                        PrintText("no-response");
                    return TurnTaken;
                }
                if (!isAbove)
                {
                    PrintText("talk-no-response");
                    return TurnTaken;
                }
                PrintText("talk");
                return await Talk() == 0 ? TurnTaken : TalkedToPlace;
            case 'U':
                PrintText("use");
                await UseItem();
                return TurnTaken;
            case 'V':
                PrintText("view");
                if (State.Gems == 0)
                {
                    PrintText("no-gems");
                    return TurnTaken;
                }
                State.Gems--;
                if (isAbove)
                    await ViewGem(State.Y, State.X);
                else
                    await ViewGemInDungeon();
                return TurnTaken;
            case 'W':
                return Refuse("w-what");
            case 'X':
                PrintText("x-it");
                await ExitVehicle();
                return TurnTaken;
            case 'Y':
                PrintText("yell");
                return await Yell();
            case 'Z':
                PrintText("z-stats");
                await ShowStatistics();
                return TurnTaken;
            case bufferKey:
                PrintText("buffer");
                KeepsKeys = !KeepsKeys;
                return Refuse(KeepsKeys ? "buffer-on" : "buffer-off");
            default:
                return Refuse("what");
        }

        int Refuse(string name)
        {
            PrintText(name);
            return NoTurn;
        }
    }

    /// <summary>The direction that a ship under sail goes, or 0 (5955).</summary>
    internal ref byte SailsAreUp => ref State.At(0x5955);
}
