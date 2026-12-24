namespace OpenSosaria.Core;

/// <summary>Dungeons: the loop, moving, levels and the ways out (overlay DUNGEON). See docs/re/ultima5/dungeons.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>
    /// The way by which the party came into its cell (6602): the direction it moved in, or a ladder or a fall. It decides at which side it
    /// enters a room.
    /// </summary>
    internal ref byte CameBy => ref State.At(0x6602);
    private const byte FromBelow = 4, FromAbove = 5;
    private const int LowestFloor = 7;
    private const byte TimeStopAura = (byte)'T', QuicknessAura = (byte)'Q';

    /// <summary>
    /// In the program a camp in stopped time ends with a turn that takes time. The call after it (3c9a, b32e) lacks its number, so the program loses the
    /// place on its stack where the loop keeps whether time passes, and finds something other than 0. Ours never sets this.
    /// </summary>
    private bool hasCampedInDungeon;

    private int OwnKind => OwnDungeonCell & 0xF0;
    private static bool IsRoom(int kind) => kind is OpenRoom or RoomCell;

    /// <summary>How loud the party's next step is (a9fb), and whether this turn of the waiting loop sounds one (24e7).</summary>
    internal byte StepLoudness { get; set; }
    internal bool StepSounds { get; set; }

    /// <summary>The loop of a dungeon, until the party is out of it, dead, or the player quits (routine 8ffe).</summary>
    /// <param name="arrives">False for a saved game that is loaded in a dungeon. What wandered there is still there.</param>
    internal async Task PlayInDungeon(bool arrives)
    {
        Pictures = DungeonPictures.Tiles;
        CloseFinishedRooms();
        DrawDungeonFrame();
        ShowDungeonHeading();
        ChooseDungeonLooks();
        if (IsRoom(OwnKind))
        {
            EndDungeonView();
            await EnterRoom(OwnDungeonCell);
            if (IsOver)
                return;
        }
        if (State.IsInDungeon)
        {
            BeginDungeonView(arrives);
            PlaceWanderer(arrives);
            ShowCorridor();
        }
        bool passesTime = false, isLost = false;
        while (State.IsInDungeon && !isLost)
        {
            var able = FindFirstAble();
            if (able < 0)
            {
                isLost = true;
                break;
            }
            // While a spell makes the party quick, only every other turn takes time.
            passesTime = State.Aura != TimeStopAura && (State.Aura != QuicknessAura || !passesTime);
            if (passesTime)
                PassTime(1);
            var takesTurn = true;
            if (able > 0)
            {
                // The program goes round for ever here, as nobody wakes before the end of a turn. Ours ends the turn.
                BeginLine();
                PrintText("dungeon-asleep");
            }
            else
                takesTurn = await RunDungeonKey(await ReadDungeonKey());
            if (IsOver)
                return;
            passesTime |= hasCampedInDungeon;
            hasCampedInDungeon = false;
            if (takesTurn && State.IsInDungeon)
                await EndDungeonTurn(passesTime);
            if (IsOver)
                return;
        }
        if (Pictures.HasFlag(DungeonPictures.Tiles))
            Pictures &= ~DungeonPictures.Recoloured;
        else
            Pictures |= DungeonPictures.Recoloured;
        EndDungeonView();
        if (isLost)
            await LoseParty();
    }

    /// <summary>Deceit, Wrong and Covetous are built, Shame and Hythloth are mines, and the others are caves.</summary>
    private void ChooseDungeonLooks()
    {
        const byte deceit = 0x21, wrong = 0x24, covetous = 0x25, shame = 0x26, hythloth = 0x27;
        const byte bricks = 0x4F, planks = 0x45, rock = 0x4D, earth = 5;
        (DungeonLooks, State.ArenaWall, State.ArenaGround) = State.Location switch
        {
            deceit or wrong or covetous => (CryptLooks, bricks, planks),
            shame or hythloth => (MineLooks, rock, earth),
            _ => (CaveLooks, rock, earth)
        };
    }

    /// <summary>
    /// A key, with the corridor drawn again in each turn of the loop (routine 85a6). In built dungeons and mines, where nothing drips, the
    /// walls beside the party are drawn only once.
    /// </summary>
    private async Task<int> ReadDungeonKey()
    {
        const int control = 0xFA, narrowLeft = 40, narrowRight = 150;
        if (PartyChanged)
        {
            ShowParty();
            PartyChanged = false;
        }
        BeginLine();
        var near = true;
        var key = await ReadKey(Ultima5Input.Command, meanwhile: () =>
        {
            DrawCorridor(near);
            CopyArea(1, near ? CorridorLeft : narrowLeft, CorridorTop, near ? CorridorRight : narrowRight, CorridorBottom);
            near = near && DungeonLooks == CaveLooks;
            SoundStep();
        });
        var code = (byte)Ultima5Keys.UpperCase(key);
        return key < Ultima5Keys.Block && code < 5 ? code + control : code;
    }

    /// <summary>The noise of the party's steps, softer each time (routine 91f0).</summary>
    private void SoundStep()
    {
        const int fades = 4;
        StepSounds = !StepSounds;
        if (!StepSounds || StepLoudness == 0)
            return;
        Noise(20000, StepLoudness, 1);
        StepLoudness = (byte)Math.Max(StepLoudness - fades, 0);
    }

    /// <summary>What a key does in a corridor (routine 8894).</summary>
    /// <returns>Whether it takes a turn. The keys with Control do.</returns>
    private async Task<bool> RunDungeonKey(int key)
    {
        switch (key)
        {
            case >= West and <= South or Ultima5Keys.Enter or '.':
                return MoveInDungeon(key);
            case KarmaKey or ExitKey or SoundKey or VersionKey:
                await RunControlKey(key);
                return true;
            case >= '0' and <= '9':
                SetActivePlayer(key);
                return false;
            default:
                return await RunCommand(key) != NoTurn;
        }
    }

    /// <summary>
    /// Turns the party or moves it ahead or back (routine 86d2). In a doorway it can only turn around. It enters a room only head first.
    /// </summary>
    /// <returns>Whether it takes a turn: a step does, also one that is blocked.</returns>
    private bool MoveInDungeon(int key)
    {
        const byte electricField = 0x83, loud = 15;
        var isInDoorway = OwnKind == DoorwayCell;
        var step = 0;
        switch (key)
        {
            case West or East when isInDoorway:
                PrintText(key == West ? "doorway-left" : "doorway-right");
                break;
            case West:
                PrintText("turn-left");
                Turn(3);
                break;
            case East:
                PrintText("turn-right");
                Turn(1);
                break;
            case North:
                PrintText("advance");
                step = 1;
                break;
            case South:
                PrintText("back-up");
                step = -1;
                break;
            default:
                PrintText("turn-around");
                Turn(2);
                break;
        }
        CameBy = Facing;
        if (step != 0)
            Step();
        ShowCorridor();
        return step != 0;

        void Turn(int quarters) => Facing = (byte)(Facing + quarters & 3);

        void Step()
        {
            var ahead = StepTo(Facing);
            int x = State.X + ahead.X * step & 7, y = State.Y + ahead.Y * step & 7;
            var cell = DungeonCell(State.Floor, y, x);
            if (cell == electricField)
            {
                (State.X, State.Y) = ((byte)x, (byte)y);
                TouchElectricField(step);
                (x, y) = (State.X, State.Y);
            }
            var kind = cell & 0xF0;
            if (kind is WallCell or OddWall or HiddenDoor || step < 0 && IsRoom(kind))
                PrintText("blocked-by-wall");
            else if (x == Wanderer.X && y == Wanderer.Y)
                PrintText("blocked-by-foe");
            else
            {
                (StepLoudness, StepSounds) = (loud, false);
                SoundStep();
                StepSounds = false;
                (State.X, State.Y) = ((byte)(x & 7), (byte)(y & 7));
            }
        }
    }

    /// <summary>
    /// The end of a turn (routine 8e46): sleepers may wake, who wanders comes nearer, and the party's cell does what it does.
    /// </summary>
    private async Task EndDungeonTurn(bool passesTime)
    {
        const int wakes = 4;
        var hasWoken = false;
        for (var index = 0; index < State.PartyCount; index++)
            if (State.Character(index).Status == Ultima5Character.Asleep && Random.Next(63) < wakes)
            {
                State.Character(index).Status = Ultima5Character.Good;
                hasWoken = true;
            }
        if (hasWoken)
            ShowParty();
        if (passesTime && MoveWanderer())
            await SufferAttack();
        if (IsOver)
            return;
        var cell = CellAfterTurn();
        if (IsRoom(cell & 0xF0) && !State.IsOutdoors)
        {
            // A room may lead into another one.
            EndDungeonView();
            while (State.IsInDungeon && IsRoom(OwnKind) && FindFirstAble() >= 0)
            {
                await EnterRoom(OwnDungeonCell);
                if (IsOver)
                    return;
            }
            BeginDungeonView(true);
            if (State.IsInDungeon)
                ShowCorridor();
        }
        else
        {
            await SufferCell(cell);
            if (IsOver)
                return;
            ShowParty();
        }
        EndTurn();
    }

    /// <summary>What the program takes for the party's cell once a fight has led it out to Britannia.</summary>
    private ref byte CellOutside => ref State.At(0x595A + State.Y * 8 + State.X);

    /// <summary>
    /// The cell whose traps the party suffers. When a fight has led it out of the dungeon, the program takes its place in Britannia for one in
    /// the first floor and finds any byte of the saved game there. For the dungeons that have a ladder there it is nothing. The Underworld's
    /// places are bytes that do nothing. In ours there is no cell then.
    /// </summary>
    private byte CellAfterTurn()
    {
        if (!State.IsOutdoors)
            return OwnDungeonCell;
        var cell = State.Floor == 0 && rules.PlaysAsProgram ? CellOutside : (byte)0;
        return (cell & 0xF0) == PitCell ? (byte)0 : cell;
    }

    /// <summary>
    /// The party goes up or down a level, by a ladder or by a spell (routine 9e3a). A spell fails unless the cell above or below is an empty
    /// passage.
    /// </summary>
    /// <param name="needsRoom">1 for a spell.</param>
    /// <param name="levels">1 for down, -1 for up.</param>
    /// <returns>1 if that leads out of the dungeon: then <see cref="LeaveDungeon"/> follows.</returns>
    internal int ChangeLevel(int needsRoom, int levels)
    {
        PrintText(levels > 0 ? "level-down" : "level-up");
        if (State.Floor == (levels > 0 ? LowestFloor : 0))
            return 1;
        if (needsRoom != 0 && (DungeonCell(State.Floor + levels, State.Y, State.X) & 0xF0) != Corridor)
        {
            PrintText("level-failed");
            SoundCrack();
            return 0;
        }
        State.Floor = (byte)(State.Floor + levels);
        CameBy = levels > 0 ? FromAbove : FromBelow;
        PlaceWanderer(true);
        ShowCorridor();
        return 0;
    }

    /// <summary>
    /// Out of the dungeon (routine 9ed8): from the first floor to Britannia, from any other to the Underworld. Doom's entrance is in the
    /// Underworld too, but the program makes no exception for it.
    /// </summary>
    internal void LeaveDungeon()
    {
        const byte underworld = 0xFF;
        (State.X, State.Y) = (rules.PlaceColumns[State.Location - 1], rules.PlaceRows[State.Location - 1]);
        PrintText("exit-to");
        var toUnderworld = State.Floor != 0 || State.Location == Doom && !rules.PlaysAsProgram;
        State.Floor = toUnderworld ? underworld : (byte)0;
        PrintText(toUnderworld ? "exit-underworld" : "exit-britannia");
        PlayWorldMusic();
        State.Location = 0;
    }

    /// <summary>Klimb in a dungeon (routine 9fe0): a ladder or into a pit, or with a grapple the hole that somebody fell through.</summary>
    /// <returns>0 if there is nothing to climb, which takes no turn.</returns>
    internal async Task<int> KlimbInDungeon()
    {
        var kind = OwnKind;
        var isHole = (OwnDungeonCell & CeilingLadder) != 0;
        // The kinds from 90 on use that bit for other things, but the program does not look at the kind here.
        var goesUp = kind is UpLadder or TwoWayLadder || isHole && State.Grapples != 0;
        var goesDown = kind is DownLadder or TwoWayLadder or PitCell;
        if (goesUp && goesDown)
        {
            PrintText("klimb-both");
            while (goesUp && goesDown)
                switch (await ReadCommandKey(Ultima5Input.Choice, "UD "))
                {
                    case North or 'U':
                        goesDown = false;
                        break;
                    case South or 'D':
                        goesUp = false;
                        break;
                    case ' ':
                        PrintText("klimb-pass");
                        return TurnTaken;
                }
        }
        else if (goesUp || goesDown)
            PrintText("klimb-one");
        else
        {
            PrintText(isHole ? "klimb-with-what" : "klimb-nothing");
            return Refused;
        }
        if (ChangeLevel(0, goesUp ? -1 : 1) != 0)
            LeaveDungeon();
        return TurnTaken;
    }
}
