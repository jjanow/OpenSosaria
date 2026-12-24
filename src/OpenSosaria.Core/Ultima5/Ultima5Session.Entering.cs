using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>Entering places, shrines and dungeons from outdoors. See docs/re/ultima5/outdoors.md.</summary>
public sealed partial class Ultima5Session
{
    private const int Dungeons = 8, Shrines = 8, FirstDungeonPlace = 32, Places = 40;

    /// <summary>Enter (MAINOUT_8aae).</summary>
    internal async Task<int> EnterFromOutdoors()
    {
        PrintText("enter");
        var ground = State.Cell(State.Y, State.X);
        switch (ground)
        {
            case CodexShrine:
                PrintText("enter-codex");
                await ShowEntrance();
                return TurnTaken;
            case Shrine:
                PrintText("enter-shrine");
                PrintText($"virtue-{FindPlace(rules.ShrineColumns, rules.ShrineRows, 0, Shrines)}");
                Put((byte)'\n');
                await ShowEntrance();
                return TurnTaken;
            case RuinedShrine:
                PrintText("enter-ruins");
                PlayMusic(Ultima5Music.Towne);
                return TurnTaken;
            case Cave or Mine or Ultima5Ground.Dungeon:
                return await EnterDungeon(ground switch { Cave => "enter-cave", Mine => "enter-mine", _ => "enter-dungeon" });
        }
        var name = ground switch
        {
            Hut => "enter-hut",
            Keep => "enter-keep",
            Village => "enter-village",
            Towne => "enter-towne",
            Castle => "enter-castle",
            Lighthouse => "enter-lighthouse",
            BlackthornsCastle => "enter-blackthorn",
            BritishsCastle => "enter-british",
            _ => null
        };
        if (name is null)
        {
            PrintText("what");
            return Refused;
        }
        var turn = EnterTown(name);
        // The song begins once the place's name is told. A keep has none of its own, so the one of the land goes on.
        if (turn == NoTurn && ground != Keep)
            PlayMusic(MusicOf(ground));
        return turn;
    }

    private int FindPlace(ReadOnlySpan<byte> columns, ReadOnlySpan<byte> rows, int first, int end)
    {
        while (first < end && (columns[first] != State.X || rows[first] != State.Y))
            first++;
        return first;
    }

    private void PrintPlace(int place)
    {
        PrintText("enter-name");
        Put(CentreOn);
        PrintText($"place-{place}");
        Put(CentreOff);
    }

    /// <summary>The party enters a town, dwelling, castle or keep (OUTSUBS_a618). The castles' names are in the text before.</summary>
    private int EnterTown(string name)
    {
        const int firstHut = 13, lastCastle = 17;
        const byte gateX = 15, gateY = 30;
        PrintText(name);
        var place = FindPlace(rules.PlaceColumns, rules.PlaceRows, 0, FirstDungeonPlace);
        if (place == FirstDungeonPlace)
        {
            PrintText("enter-no-town");
            return TurnTaken;
        }
        if (place is < firstHut or > lastCastle)
            PrintPlace(place);
        Put((byte)'\n');
        StoreObjects();
        (State.Location, State.Floor, State.X, State.Y) = ((byte)(place + 1), 0, gateX, gateY);
        return NoTurn;
    }

    /// <summary>
    /// The party enters a dungeon on foot (MAINOUT_8960), from the Underworld at its lowest floor. While a Shadowlord lives, one guards Doom.
    /// </summary>
    private async Task<int> EnterDungeon(string name)
    {
        const int doom = 39, floorLength = 0x200;
        PrintText(name);
        var place = FindPlace(rules.PlaceColumns, rules.PlaceRows, FirstDungeonPlace, Places);
        if (place == Places)
        {
            PrintText("enter-no-dungeon");
            return TurnTaken;
        }
        if (State.Vehicle != OnFoot)
        {
            PrintText("enter-on-foot");
            return TurnTaken;
        }
        if (place != doom)
            PrintPlace(place);
        else if ((ShadowlordPlace(0) & ShadowlordPlace(1) & ShadowlordPlace(2)) < 0x80)
        {
            PrintText("enter-guarded");
            var guard = FindFreeObject();
            State.Object(guard).Tile = Ultima5Things.Shadowlord;
            await BeginFight(guard);
            ForgetFoe(guard);
            return TurnTaken;
        }
        PlayMusic(Ultima5Music.Dungeon);
        Put((byte)'\n');
        StoreObjects();
        files.Read("DUNGEON.DAT").AsSpan((place - FirstDungeonPlace) * floorLength, floorLength).CopyTo(State.Dungeon);
        State.Location = (byte)(place + 1);
        var isFromAbove = State.Floor == 0 || place == doom;
        (State.Floor, State.X, State.Y, Facing, CameBy) = isFromAbove ? ((byte)0, (byte)1, (byte)1, (byte)1, FromAbove) :
            ((byte)7, (byte)7, (byte)7, (byte)3, FromBelow);
        return TurnTaken;
    }
}
