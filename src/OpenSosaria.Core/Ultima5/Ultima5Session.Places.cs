using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>Towns, dwellings, castles and keeps: their floors and the turns of the party in them. See docs/re/ultima5/places.md.</summary>
public sealed partial class Ultima5Session
{
    private const byte Yew = 4, LordBritishsCastle = 0x11, BlackthornsPalace = 0x12, Stonegate = 0x1D, FirstFlame = 0x1E, LastFlame = 0x20;
    private const byte Dusk = 20, Dawn = 5;
    /// <summary>A key of the harpsichord, which takes no turn.</summary>
    private const int NotePlayed = 3;

    /// <summary>The party has just come into this place, so a moongate it stands in does not take it (a9bc).</summary>
    internal bool HasJustArrived { get; set; }
    /// <summary>How much of the harpsichord's secret tune has been played (2767).</summary>
    internal byte NotesRight { get; set; }

    private static string PlaceFile(int location, string kind) => ((location - 1) / 8) switch { 0 => "TOWNE", 1 => "DWELLING", 2 => "CASTLE", _ => "KEEP" } + kind;

    /// <summary>Loads the place the party is in (TOWN_93c0). Its people are loaded only when the party arrives from outside.</summary>
    internal void EnterPlace(int arrives)
    {
        const int sceptreGuard = 9;
        SightChanged = 1;
        HasJustArrived = true;
        if (arrives != 0)
        {
            for (var index = 1; index < Ultima5Object.Count; index++)
                State.Object(index).Tile = 0;
            State.Drunkenness = 0;
            State.ViewShown = 1;
            LoadPeople();
            WakePeople(State.Hour);
        }
        State.ShadowlordHere = None;
        LoadFloor(arrives != 0);
        BringShadowlord();
        for (var person = 0; person < Ultima5Person.Count; person++)
            if (IsLost(person))
                RemovePerson(person);
        if (State.Location == Stonegate && State.Sceptre != 0)
            RemovePerson(sceptreGuard);
        ShowParty();
        if (FindFirstAble() < 0)
            return;
        Redraw();
        if (State.Location == Stonegate)
        {
            for (var shadowlord = Shadowlords - 1; shadowlord >= 0; shadowlord--)
                if (ShadowlordPlace(shadowlord) < 0x80)
                    SenseShadowlord(shadowlord);
        }
        else if (State.ShadowlordHere != None)
        {
            SenseShadowlord(State.ShadowlordHere);
            SwayPeople();
        }
    }

    /// <summary>Loads the floor the party is on (TOWN_85d8), and if asked for its people go to where they are at this hour.</summary>
    private void LoadFloor(bool placesPeople)
    {
        const int length = 0x400;
        ClearSky();
        ShowSky();
        SetWind(-1);
        (State.DoorTile, State.CornerX, State.CornerY) = (0, 0, 0);
        var map = rules.PlaceMaps[State.Location] + (sbyte)State.Floor;
        files.Read(PlaceFile(State.Location, ".DAT")).AsSpan(map * length, length).CopyTo(State.Cells);
        State.Bridges = 0;
        State.Lamps[0] = State.Lamps[1] = (-1, -1);
        for (var x = 0; x < Ultima5State.MapSide; x++)
            for (var y = 0; y < Ultima5State.MapSide; y++)
            {
                var tile = State.Cell(y, x);
                if ((tile & 0xFE) == Bridge)
                {
                    (State.BridgeX(State.Bridges), State.BridgeY(State.Bridges), State.BridgeTile(State.Bridges)) = ((byte)x, (byte)y, tile);
                    State.Bridges++;
                }
                else if (tile == Lamp)
                    State.Lamps[State.Lamps[0].X == -1 ? 0 : 1] = (x, y);
            }
        if (State.Hour is < Dawn or >= Dusk)
            SwitchGates();
        FindLight();
        PassTime(0);
        WitherCrops();
        if (placesPeople)
            PlacePeople();
        SightChanged = 1;
    }

    /// <summary>
    /// The gates close at eight in the evening and open at five (TOWN_8340): portcullises fall or rise in the archways, and drawbridges are
    /// drawn up, but not while the party stands on one.
    /// </summary>
    internal void SwitchGates()
    {
        const byte openOrShut = Cobble ^ Portcullis;
        for (var x = 0; x < Ultima5State.MapSide; x++)
            for (var y = 0; y < Ultima5State.MapSide; y++)
                if (State.Cell(y, x) == Archway)
                    State.Cell(y + 1, x) ^= openOrShut;
        if ((State.Cell(State.Y, State.X) & 0xFE) != Bridge)
            for (var bridge = 0; bridge < State.Bridges; bridge++)
                State.Cell(State.BridgeY(bridge), State.BridgeX(bridge)) = State.Hour == Dawn ? State.BridgeTile(bridge) : Shoals;
        SightChanged |= 2;
    }

    /// <summary>
    /// Where a Shadowlord is, most crops and fruit wither (TOWN_83e2), the same ones all day. The generator goes on from the time of day.
    /// </summary>
    private void WitherCrops()
    {
        if (State.ShadowlordHere == None)
            return;
        Random.State = State.Day;
        foreach (ref var cell in State.Cells.AsSpan())
            if (cell is Crops or FruitTree && Random.Next(7) != 0)
                cell = cell == Crops ? PlowedPatch : BareTree;
        SightChanged |= 2;
        Random.State = TimeSeed();
    }

    /// <summary>
    /// A Shadowlord that is in this town comes in as one of its people (TOWN_847e). It stays away while the party is in the row of Yew's jail.
    /// </summary>
    private void BringShadowlord()
    {
        const byte jailRow = 4, x = 15;
        State.ShadowlordHere = None;
        if (State.Y != jailRow)
            for (var shadowlord = Shadowlords - 1; shadowlord >= 0; shadowlord--)
                if (ShadowlordPlace(shadowlord) == State.Location)
                    State.ShadowlordHere = (byte)shadowlord;
        if (State.ShadowlordHere == None)
            return;
        WitherCrops();
        if (IsShadowlordSeen())
            return;
        var index = FindFreeObject();
        State.Object(index).Animation = State.Object(index).Extra = 0;
        AddShadowlord(index, x, rules.ShadowlordRows[State.Location], 0);
    }

    private bool IsShadowlordSeen()
    {
        for (var index = 0; index < Ultima5Object.Count; index++)
            if (State.Object(index).Tile == Shadowlord)
                return true;
        return false;
    }

    /// <summary>A Shadowlord takes the last free number among the people. It attacks whoever comes near.</summary>
    private void AddShadowlord(int index, byte x, byte y, byte floor)
    {
        SetObject(index, Shadowlord, Shadowlord, x, y, floor, 0);
        var number = Ultima5Person.Count - 1;
        while (number >= 0 && State.Person(number).Tile != 0)
            number--;
        var person = State.Person(number < 0 ? Ultima5Person.Count - 1 : number);
        (person.Doing, person.Object, person.X, person.Y, person.Floor) = (Ultima5Person.Stays, (short)index, x, y, floor);
        person.Hour.Clear();
        person.Behaviour.Fill(Ultima5Person.AttacksWhenNear);
        person.HomeX.Fill(x);
        person.HomeY.Fill(y);
        person.HomeFloor.Fill(floor);
        person.Tile = Shadowlord;
    }

    /// <summary>TOWN_9388.</summary>
    private void SenseShadowlord(int shadowlord)
    {
        PrintText("air");
        PrintText($"air-{shadowlord}");
        PrintText("air-surrounds");
        Sweep(1, 2000, 60000, 1, 0x19C8);
    }

    /// <summary>
    /// Hatred makes half of the people attack the party, and cowardice makes them flee (TOWN_9326). Falsehood does nothing here.
    /// </summary>
    private void SwayPeople()
    {
        const int hatred = 1, cowardice = 2;
        if (State.ShadowlordHere is not (hatred or cowardice))
            return;
        for (var number = 0; number < Ultima5Person.Count; number++)
        {
            if (!CanSway(number))
                continue;
            if (State.ShadowlordHere == hatred)
            {
                Anger(number);
                State.Person(number).Conversation = Ultima5Person.Hateful;
            }
            else
            {
                Frighten(number);
                State.Person(number).Conversation = Ultima5Person.Frightened;
            }
        }
    }

    /// <summary>
    /// Whether a person who keeps hours gives way to a Shadowlord (TOWN_92c2). Rulers, creatures and things do not. The program looks at the fourth
    /// person's tile for everyone.
    /// </summary>
    private bool CanSway(int number)
    {
        const int looksAt = 4;
        var canSway = State.Person(number).Hour.ContainsAnyExcept((byte)0) && IsCommoner(State.Person(rules.PlaysAsProgram ? looksAt : number).Tile);
        return Random.Next(1) == 0 && canSway;
    }

    private static bool IsCommoner(byte tile) => tile is >= FirstPerson and < Guard + 4;

    /// <summary>The loop of a place, until the party leaves it or quits (TOWN_95ee).</summary>
    internal async Task PlayInPlace()
    {
        bool restsForMount = false, restsForSpell = false;
        var key = 0;
        while (true)
        {
            var leaves = false;
            var turn = TurnTaken;
            switch (FindFirstAble())
            {
                case 1:
                    BeginLine();
                    PrintText("asleep");
                    break;
                case -1:
                    await LoseParty();
                    turn = NoTurn;
                    break;
                default:
                    if (HasJustArrived)
                        HasJustArrived = false;
                    else if (EnterGate() != 0)
                        await ShowEntrance();
                    if (State.IsOutdoors)
                        return;
                    var isFirst = true;
                    do
                    {
                        key = await ReadPlaceKey(isFirst);
                        isFirst = false;
                        switch (key)
                        {
                            case >= West and <= South:
                                leaves = await StepInPlace(key);
                                turn = leaves ? NoTurn : TurnTaken;
                                break;
                            case >= '0' and <= '9':
                                turn = PlayNote(key);
                                break;
                            case >= ' ':
                                turn = await RunCommand(key);
                                break;
                            default:
                                await RunControlKey(key);
                                if (IsOver)
                                    return;
                                if (key != ExitKey)
                                    turn = NoTurn;
                                break;
                        }
                    }
                    while (turn == NotePlayed);
                    ListenAtHarpsichord();
                    break;
            }
            if (State.IsOutdoors)
                return;
            if (turn != NoTurn && FindFirstAble() != -1)
            {
                EndPlaceTurn();
                var isOnMount = State.Vehicle is >= RiddenHorse and <= Carpet + 1;
                if ((!isOnMount || key == ' ' || !(restsForMount = !restsForMount)) &&
                    State.Aura != TimeStop && (State.Aura != Quickness || !(restsForSpell = !restsForSpell)))
                {
                    MoveHorses();
                    if (turn < TalkedToPlace)
                        MovePeople(State.Hour);
                    if (State.Approaching != 0 || turn == TalkedToPlace)
                        await MeetPerson(turn == TalkedToPlace);
                }
            }
            if (leaves)
                return;
        }
    }

    /// <summary>What a turn does to the party in a place, before its people move.</summary>
    private void EndPlaceTurn()
    {
        var hour = State.Hour;
        PassTime(1);
        if (State.Hour != hour && State.Hour is Dusk or Dawn)
            SwitchGates();
        TreadPlace();
        if (State.DoorTile != 0 && --State.DoorTurns == 0)
            SetPlaceCell(State.DoorY, State.DoorX, State.DoorTile);
        var party = State.Object(0);
        (party.X, party.Y, party.Floor) = (State.X, State.Y, State.Floor);
    }

    /// <summary>A command (TOWN_8f94). One who has drunk staggers every other time, and offends the guards.</summary>
    private async Task<int> ReadPlaceKey(bool isFirst)
    {
        if (isFirst)
        {
            RedrawChanges();
            BeginLine();
        }
        var key = await ReadCommandKey(Ultima5Input.Command);
        if (State.Drunkenness == 0 || Random.Next(1) == 0)
            return key;
        CallGuards();
        State.Drunkenness--;
        PrintText("hiccup");
        return Random.Next(3) switch { 0 => North, 1 => South, 2 => East, _ => West };
    }

    /// <summary>
    /// A digit plays the harpsichord in front of the party (TOWN_9004), or sets the active player. A tune on the one on the second floor of Lord British's
    /// castle opens a wall.
    /// </summary>
    private int PlayNote(int key)
    {
        const int secretCell = 0x67B9 - 0x6608, secretTile = 0x0B, secretFloor = 2;
        if (ViewCell(1, 0) != Harpsichord)
            return SetActivePlayer(key) ? TurnTaken : NoTurn;
        var note = key - '0';
        ListenAtHarpsichord();
        if (SoundOn)
        {
            Cue(Ultima5Cue.HarpsichordKey, note);
            Sweep(-4, 20000, 4000, 1, rules.HarpsichordPitch(note));
        }
        var tune = rules.SecretTune;
        if (tune[NotesRight] == note)
        {
            if (++NotesRight < tune.Length)
                return NotePlayed;
            NotesRight = 0;
            if (State.Location != LordBritishsCastle || State.Floor != secretFloor)
                return NotePlayed;
            State.Cells[secretCell] ^= secretTile;
            ShakeView();
            SightChanged = 1;
        }
        else
            // The notes just played may be the tune's beginning again.
            NotesRight = (NotesRight, note) switch { (10, 8) => 3, (11, 7) => 2, _ => (byte)(note == tune[0] ? 1 : 0) };
        return NotePlayed;
    }
}
