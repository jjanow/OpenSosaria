namespace OpenSosaria.Core;

/// <summary>Routines of dungeons by name, for the comparison with the original. See tools/scripts/ultima5_dungeon_replay.py.</summary>
public sealed partial class Ultima5Session
{
    internal async Task<int?> RunDungeon(string name, int[] arguments)
    {
        int First() => arguments[0];
        switch (name)
        {
            // Whole turns, and other lanes' commands within them.
            case "play" or "walk" or "control" or "command": await PlayInDungeon(First() != 0); break;
            case "room": await EnterRoom((byte)First()); break;
            case "attack": return await AttackInDungeon();
            case "klimb": return await KlimbInDungeon();
            case "look": await LookInDungeon(); break;
            case "gem": await ViewGemInDungeon(); break;
            case "level": return ChangeLevel(First(), (short)arguments[1]);
            case "leave": LeaveDungeon(); break;
            case "wanderer": PlaceWanderer(First() != 0); break;
            case "corridor": DrawCorridor(First() != 0); break;
            case "field": BuildCorridorField(); break;
            case "foes": BuildField(First(), arguments[1]); break;
            case "exit": TakeExit(); break;
            case "finish": FinishRoom(First()); break;
            case "end": EndDungeonView(); break;
            case "turn": await EndDungeonTurn(First() != 0); break;
            default: throw new ArgumentException(name);
        }
        return null;
    }
}
