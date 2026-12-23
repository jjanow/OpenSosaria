namespace OpenSosaria.Core;

/// <summary>Routines of talk, shops, looking, searching, statistics and arrest by name. See tools/scripts/ultima5_people_replay.py.</summary>
public sealed partial class Ultima5Session
{
    internal async Task<int?> RunPeople(string name, int[] arguments)
    {
        switch (name)
        {
            case "search": await Search(); break;
            case "jimmy": await Jimmy(); break;
            case "open": await Open(); break;
            case "get": await Get(); break;
            case "dungeon-direction": return await ChooseDungeonDirection(arguments[0]);
            case "statistics": await ShowStatistics(); break;
            case "ready": await Ready(); break;
            case "items":
                CountItems();
                break;
            case "choose-item":
                return await ChooseFromList(Ultima5ThingList.Items, AnyMember, (short)arguments[2]);
            case "arrest": await ArrestParty(); break;
            case "death": await LoseParty(); break;
            case "look": await Look(); break;
            case "gem": await ViewGem(arguments[0], arguments[1]); break;
            case "gift": TakeFromPerson((int)arguments[0]); break;
            case "theft": StealSomething(); break;
            case "talk": return await Talk();
            case "person" or "guard" or "shop": return await TalkTo(arguments[0]);
            default: throw new ArgumentException(name);
        }
        return null;
    }
}
