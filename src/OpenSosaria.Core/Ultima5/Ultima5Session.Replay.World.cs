namespace OpenSosaria.Core;

/// <summary>The world's routines by name, for the comparison with the original. See tools/scripts/ultima5_world_replay.py.</summary>
public sealed partial class Ultima5Session
{
    internal async Task<int?> RunWorld(string name, int[] arguments)
    {
        int First() => (short)arguments[0];
        int Second() => (short)arguments[1];
        switch (name)
        {
            // Outdoors
            case "outdoors": await PlayOutdoors(); break;
            case "outdoor-turns": await RunOutdoors(); break;
            case "load-map": LoadBritannia(); break;
            case "move-map": MoveOutdoors(First(), Second()); break;
            case "creatures": return await MoveCreatures();
            case "add-creature": AddCreature(); break;
            case "attack-party": return await AttackParty(First()) ? 1 : 0;
            case "move-creature": MoveCreature(First()); break;
            case "strike": StrikeParty(); break;
            case "trolls": await MeetTrolls(); break;
            case "waterfall": FallDownWater(); break;
            case "quake": ShakeUnderworld(); break;
            case "outdoor-turn-ends": await EndOutdoorTurn(); break;
            case "slow": await SlowDown(); break;
            case "near-ship": ShowNearShip(); break;
            case "enter": await EnterFromOutdoors(); break;
            case "attack-outdoors": await AttackOutdoors(); break;
            case "gate": return EnterGate();
            case "travel": return TravelToGate(First());
            // Places
            case "place": await PlayInPlace(); break;
            case "enter-place": EnterPlace(First()); break;
            case "play": return PlayNote(First());
            case "tread": TreadPlace(); break;
            case "load-floor": LoadFloor(First() != 0); break;
            case "gates": SwitchGates(); break;
            case "horses": MoveHorses(); break;
            case "attack-place": return await AttackInPlace();
            case "klimb-place": return await KlimbInPlace();
            case "sway": SwayPeople(); break;
            // People
            case "people": MovePeople(First()); break;
            case "schedule": return ScheduleEntry(First(), Second());
            case "place-people": PlacePeople(); break;
            case "guards": CallGuards(); break;
            case "send-away": SendAway(First()); break;
            case "meet": await MeetPerson(First() != 0); break;
            case "lost": return IsLost(First()) ? 1 : 0;
            case "lose": LosePerson(First()); break;
            case "remove": RemovePerson(First()); break;
            case "person-at": return PersonAt(First());
            // Commands
            case "bed": await SleepInBed(); break;
            case "board": return await Board();
            case "exit-vehicle": await ExitVehicle(); break;
            case "fire": await FireCannon(); break;
            case "ignite": IgniteTorch(); break;
            case "order": await NewOrder(); break;
            case "yell": return await Yell();
            case "push": await Push(); break;
            case "mix": await MixReagents(); break;
            case "klimb-outdoors": await KlimbOutdoors(); break;
            default: throw new ArgumentException(name);
        }
        return null;
    }
}
