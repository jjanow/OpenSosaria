namespace OpenSosaria.Core;

/// <summary>Shared routines by name, for the comparison with the original. See tools/scripts/ultima5_shared_replay.py.</summary>
public sealed partial class Ultima5Session
{
    internal void ShowCursorOnly()
    {
        if (showsCursor)
            PutInPlace((byte)(FirstCursor + CursorStep++));
    }

    internal async Task<int?> RunShared(string name, int[] arguments, string value)
    {
        int First() => arguments[0];
        switch (name)
        {
            case "redraw": Redraw(); break;
            case "watch" or "furnished" or "beams": Watch(First()); break;
            case "light": FindLight(); break;
            case "party" or "ship": ShowParty(); break;
            case "time" or "midnight": PassTime(First()); break;
            case "turn": EndTurn(); break;
            case "wind": SetWind((short)First()); break;
            case "sky": ShowSky(); break;
            case "sky-blank": ClearSky(); break;
            case "frame": DrawFrame(); break;
            case "shake": ShakeView(); break;
            case "dissolve": DissolveTile(First(), arguments[1], arguments[2]); break;
            case "mark": ShowLowerMark((byte)First()); break;
            case "print": Print(value); break;
            case "number": PrintNumber((short)arguments[2], arguments[1], (char)First()); break;
            case "choose": return await ChooseMember(First() != 0);
            case "actor": return await ChooseActor();
            case "direction": return await ChooseDirection() ? 1 : 0;
            case "line": await ReadLine(First()); break;
            case "still-line": await ReadStillLine(First()); break;
            case "read-number": return await ReadNumber(First());
            case "trap": SpringTrap(First()); break;
            case "hurt-all": HurtAll(); break;
            case "active": return SetActivePlayer(First()) ? 1 : 0;
            case "able": return FindFirstAble();
            case "find": return FindObject(arguments[2], arguments[1], First());
            case "find-back": return FindObjectBackwards(arguments[2], arguments[1], First());
            case "free-far": return FindFreeOrFar((byte)First());
            case "free": return FindFreeObject();
            case "enter": return CanEnter(First(), (byte)arguments[1]) ? 1 : 0;
            case "flash": FlashCell(First(), arguments[1]); break;
            case "flash-object": FlashObject(First()); break;
            case "slide": Slide(arguments[3], arguments[2], arguments[1], First()); break;
            case "sleep": PutToSleep(First()); break;
            case "sleep-poison": PutToSleepUnlessPoisoned(First()); break;
            case "wake": Wake(First()); break;
            case "ring": UseRing(First()); break;
            case "take-off": return TakeOff(First(), arguments[1]) ? 1 : 0;
            case "flies": return LetsFly(First(), arguments[1]) ? 1 : 0;
            case "field": LoadField(First()); break;
            case "find-text": return FindText(value.Split('|')[0], value.Split('|')[1]);
            case "seed": return TimeSeed();
            default: throw new ArgumentException(name);
        }
        return null;
    }

    /// <summary>The program's sounds by routine, with the numbers in the order of the routine here. See tools/scripts/ultima5_sound_replay.py.</summary>
    internal void RunSound(string routine, params int[] numbers)
    {
        switch (routine)
        {
            case "noise": Noise(numbers[0], numbers[1], numbers[2]); break;
            case "sweep": Sweep(numbers[0], numbers[1], numbers[2], numbers[3], numbers[4]); break;
            case "spell": SoundSpell(numbers[0]); break;
            case "tone": Tone(numbers[0], numbers[1]); break;
            case "slide": Slide(numbers[0], numbers[1], numbers[2], numbers[3]); break;
            case "count": Count(numbers[0]); break;
            default: throw new ArgumentException(routine);
        }
    }

    /// <summary>Shrines, saving and the ending. See tools/scripts/ultima5_ending_replay.py.</summary>
    internal async Task<int?> RunEnding(string name)
    {
        switch (name)
        {
            case "visit": await ShowEntrance(); break;
            case "quit": await Quit(); break;
            case "ending": await EndGame(); break;
            case "pages":
                await TellEnding();
                WriteCertificate();
                break;
            default: throw new ArgumentException(name);
        }
        return null;
    }

    /// <summary>The routines of the title. See tools/scripts/ultima5_title_replay.py.</summary>
    internal async Task<int?> RunTitle(string name)
    {
        // What the program sets before any of them.
        (Font, showLeft) = (Letters, 9);
        switch (name)
        {
            case "title" or "journey": await RunTitle(); break;
            case "picture": await ShowTitlePicture(burns: true); break;
            case "acknowledgements": await ShowAcknowledgements(); break;
            case "story": await TellStory(); break;
            case "show": await RunShow(); break;
            case "create": await CreateCharacter(); break;
            case "transfer": await TransferCharacter(); break;
            default: throw new ArgumentException(name);
        }
        return null;
    }
}
