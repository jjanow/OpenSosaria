using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>Turns in Britannia and the Underworld: the loop, sailing and steps. See docs/re/ultima5/outdoors.md.</summary>
public sealed partial class Ultima5Session
{
    private const int ExitKey = 5, KarmaKey = 0x0B, SoundKey = 0x13, VersionKey = 0x16;
    /// <summary>Every second turn at sea is free with the plans of HMS Cape (a524).</summary>
    internal bool HasExtraTurn { get; set; }
    /// <summary>The player has left the game.</summary>
    internal bool IsOver { get; private set; }

    /// <summary>
    /// The loop of Britannia and the Underworld (MAINOUT_8ef2), until the party enters a place, dies or quits. A ship that was bought is put
    /// to sea first.
    /// </summary>
    internal async Task PlayOutdoors()
    {
        const byte boughtShip = 0x80, boughtSkiff = 0x40, aboard = 0x3F, wholeHull = 99;
        LoadBritannia();
        if (State.Order >= boughtSkiff)
        {
            var index = FindFreeObject();
            var tile = (byte)((State.Order < boughtShip ? Skiff : Ship) + East - 1);
            SetObject(index, tile, tile, State.OrderX, State.OrderY, 0, wholeHull);
            State.Object(index).Extra = (byte)(State.Order & aboard);
            State.Order = 0;
        }
        await RunOutdoors();
    }

    /// <summary>MAINOUT_8c54.</summary>
    private async Task RunOutdoors()
    {
        var isDark = false;
        while (true)
        {
            bool takesTurn = true, isLost = false;
            isDark = LightOutdoors(isDark);
            switch (FindFirstAble())
            {
                case 1:
                    BeginLine();
                    PrintText("asleep");
                    break;
                case -1:
                    StoreObjects();
                    await LoseParty();
                    isLost = true;
                    break;
                default:
                    if (EnterGate() != 0)
                        await ShowEntrance();
                    if (!State.IsOutdoors)
                        return;
                    takesTurn = await RunOutdoorKey(await ReadOutdoorKey(), isDark);
                    if (IsOver)
                        return;
                    break;
            }
            if (Kind(State.Vehicle) != ShipUnderSail)
                SailsAreUp = 0;
            if (isLost || !State.IsOutdoors)
                return;
            if (takesTurn)
                await EndOutdoorTurn();
        }
    }

    /// <summary>
    /// The light at the party's place. In the Underworld's darkness it can see nothing, and does not move (MAINOUT_8bea). Who wears Lord
    /// British's Amulet can.
    /// </summary>
    private bool LightOutdoors(bool wasDark)
    {
        if (State.Cell(State.Y, State.X) != Darkness || State.Aura == AmuletAura)
        {
            PassTime(0);
            return false;
        }
        State.Light = 0;
        if (!wasDark)
            Redraw();
        return true;
    }

    private void BeginLine()
    {
        Put((byte)'\n');
        OpenTitle();
    }

    private void RedrawChanges()
    {
        Redraw();
        if (!PartyChanged)
            return;
        ShowParty();
        PartyChanged = false;
    }

    /// <summary>Whether a key outdoors takes a turn.</summary>
    private async Task<bool> RunOutdoorKey(int key, bool isDark)
    {
        switch (key)
        {
            case 0:
                return false;
            case >= West and <= South:
                return await StepOutdoors(key, isDark);
            case >= '0' and <= '9':
                return SetActivePlayer(key);
            case >= ' ':
                return await RunCommand(key) != NoTurn;
            default:
                await RunControlKey(key);
                return key is not (KarmaKey or VersionKey);
        }
    }

    /// <summary>The keys with Control that both loops know.</summary>
    private async Task RunControlKey(int key)
    {
        switch (key)
        {
            case ExitKey:
                PrintText("exit");
                if (await ReadCommandKey(Ultima5Input.YesNo, "YN") == 'Y')
                    IsOver = true;
                else
                    PrintText("exit-no");
                break;
            case KarmaKey:
                PrintNumber(State.Karma, 1);
                Put((byte)'\n');
                break;
            case SoundKey:
                PrintText("sound");
                PrintText(SoundOn ? "sound-off" : "sound-on");
                SwitchSound();
                break;
            case VersionKey:
                PrintText("version");
                Put((byte)'\n');
                break;
            default:
                PrintText("what");
                break;
        }
    }

    /// <summary>
    /// A command, or the course of a ship under sail, which goes on by itself until another key is pressed (MAINOUT_8768). 0 after a fall
    /// down a waterfall.
    /// </summary>
    private async Task<int> ReadOutdoorKey()
    {
        RedrawChanges();
        if (Kind(ViewCell(1, 0)) == Waterfall)
        {
            FallDownWater();
            return 0;
        }
        if (State.NeedsPrompt != 0)
            BeginLine();
        State.NeedsPrompt = 1;
        var key = 0;
        while (SailsAreUp != 0)
        {
            key = (byte)Ultima5Keys.UpperCase(await ReadKey(Ultima5Input.Command, turns: 1));
            if (key != 0 && key != SailsAreUp)
                break;
            key = SailsAreUp;
            if (State.Wind != 0 && SailDelay(key) <= State.SailTurns)
            {
                State.SailTurns = 0;
                break;
            }
            var isFast = State.ShipPlans >= 0x80;
            if (isFast)
                HasExtraTurn = !HasExtraTurn;
            PassTime(isFast ? 1 : 2);
            if (!HasExtraTurn || !isFast)
                await MoveCreatures();
            Watch(1);
            State.SailTurns++;
        }
        return SailsAreUp == 0 ? await ReadCommandKey(Ultima5Input.Command) : key;
    }

    /// <summary>Turns between two steps of a ship: none across the wind, one before it, two against it.</summary>
    private int SailDelay(int course)
    {
        var (from, to) = State.Wind switch { 1 => (North, South), 2 => (South, North), 3 => (East, West), _ => (West, East) };
        return course == to ? 1 : course == from ? 2 : 0;
    }

    /// <summary>A cell of the view, as steps from the party.</summary>
    private byte ViewCell(int rows, int columns) => State.View[(ViewMiddle + rows) * ViewStride + ViewMiddle + columns];

    private static (int Rows, int Columns) StepOf(int direction) => direction switch
    {
        West => (0, -1),
        East => (0, 1),
        North => (-1, 0),
        South => (1, 0),
        _ => (0, 0)
    };

    /// <summary>Directions as the pictures of vehicles have them: north, east, south, west.</summary>
    private static int HeadingOf(int direction) => direction switch { East => 1, South => 2, West => 3, _ => 0 };

    private static string NameOf(int direction) => direction switch { West => "west", East => "east", North => "north", _ => "south" };

    private bool IsRiding => (State.Vehicle & 0xFE) == RiddenHorse;
    private bool IsOnCarpet => (State.Vehicle & 0xFE) == Carpet;
    private bool IsInSkiff => Kind(State.Vehicle) == Skiff;

    /// <summary>A step outdoors (MAINOUT_8660), or a turn of the vehicle.</summary>
    /// <returns>Whether it took a turn.</returns>
    private async Task<bool> StepOutdoors(int direction, bool isDark)
    {
        if (Kind(State.Vehicle) == ShipUnderSail)
        {
            if (direction != SailsAreUp)
                (SailsAreUp, State.SailTurns) = ((byte)direction, 0);
            State.NeedsPrompt = 0;
        }
        if (State.Vehicle == OnFoot || IsRiding)
            SoundSteps();
        if (TurnVehicle(HeadingOf(direction)))
            return true;
        if (SailsAreUp == 0)
            PrintText(NameOf(direction));
        var (rows, columns) = StepOf(direction);
        var goes = CanGoOutdoors(rows, columns);
        if (!goes || isDark)
            return goes;
        if (IsRiding)
            SoundSteps();
        MoveOutdoors(rows, columns);
        await SlowDown();
        return true;
    }

    /// <summary>The vehicle faces the way it goes (MAINOUT_82aa). Turning a ship takes the turn, and so does sailing on in a calm.</summary>
    private bool TurnVehicle(int heading)
    {
        const byte weakHull = 50;
        switch (Kind(State.Vehicle))
        {
            case Horse:
                PrintText("ride");
                if (heading % 2 == 1)
                    State.Vehicle = (byte)(RiddenHorse + heading / 2);
                return false;
            case Carpet:
                PrintText("fly");
                if (heading % 2 == 1)
                    State.Vehicle = (byte)(Carpet + heading / 2);
                return false;
            case Skiff:
                PrintText("row");
                State.Vehicle = (byte)(Skiff + heading);
                return false;
            case ShipUnderSail or Ship:
                var before = State.Vehicle;
                State.Vehicle = (byte)(Kind(before) + heading);
                if (before == State.Vehicle)
                    return Kind(before) == ShipUnderSail && State.Wind == 0;
                PrintText("head");
                PrintText(heading switch { 0 => "north", 1 => "east", 2 => "south", _ => "west" });
                State.NeedsPrompt = 1;
                if (State.Object(0).Quality < weakHull)
                    PrintText("hull-weak");
                return true;
            default:
                return false;
        }
    }

    /// <summary>Whether the party can go to a cell next to it, and what stops it (MAINOUT_83ce).</summary>
    private bool CanGoOutdoors(int rows, int columns)
    {
        if (Kind(State.Vehicle) == Ship)
            PrintText("rowing");
        var thing = FindObject(State.X + columns, State.Y + rows, State.Floor);
        var ground = ViewCell(rows, columns);
        if ((thing == 0 || CanBoardFrom(thing)) && CanEnter(ground, State.Vehicle))
            return true;
        if (SailsAreUp == 0)
        {
            if (State.Vehicle >= ShipUnderSail && Kind(thing) == Whirlpool)
                return false;
            PrintText("blocked");
            if (ground == Cactus)
            {
                PrintText("ouch");
                HurtAll();
            }
            else
            {
                Cue(Ultima5Cue.Blocked);
                Tone(200, 165);
            }
            return false;
        }
        if (ground == Pier)
        {
            PrintText("docked");
            State.Vehicle += Ship - ShipUnderSail;
        }
        else
        {
            PrintText(ground == Shoals ? "breaking-up" : "collision");
            Noise(300, 2000, 100);
            StrikeParty();
        }
        (SailsAreUp, State.NeedsPrompt) = (0, 1);
        return false;
    }

    /// <summary>Whether a thing does not bar the way: what one can board from what the party is in.</summary>
    private bool CanBoardFrom(byte thing) => State.Vehicle switch
    {
        >= Skiff and < 0x30 => Kind(thing) == Ship,
        >= ShipUnderSail and < Skiff => false,
        _ => Kind(thing) is Ship or Skiff || thing == RolledCarpet || (thing & 0xFE) == Horse
    };

    /// <summary>Rough ground gives the creatures more turns: one in swamp and brush, two in woods and hills (MAINOUT_85b0).</summary>
    private async Task SlowDown()
    {
        var ground = State.Cell(State.Y, State.X);
        var turns = ground switch
        {
            Grass => 0,
            DesertEdge or DesertEdgeLast or >= Swamp and < Trees => 1,
            >= Trees and <= LastHills => 2,
            _ => 0
        };
        if (turns == 0)
            return;
        var attacks = 0;
        for (var turn = 0; turn < turns; turn++)
        {
            attacks += await MoveCreatures();
            ShowNearShip();
        }
        if (attacks == 0)
            PrintText(turns == 1 ? "slow" : "very-slow");
        PassTime(2 * turns);
    }

    /// <summary>
    /// Draws the view once more if the first object is near (MAINOUT_824a). The program compares its place without regard to the world's
    /// edge.
    /// </summary>
    internal void ShowNearShip()
    {
        var first = State.Object(1);
        if (first.Tile != 0 && first.Floor == State.Floor && Math.Abs(State.X - first.X) <= ViewMiddle && Math.Abs(State.Y - first.Y) <= ViewMiddle)
            Watch(1);
    }

    /// <summary>What the ground and the world do at the end of a turn outdoors (the last part of MAINOUT_8c54).</summary>
    private async Task EndOutdoorTurn()
    {
        const byte codexX = 0xE9, codexY = 0xEB;
        PassTime(2);
        var ground = State.Cell(State.Y, State.X);
        if ((ground & 0xFE) == WideBridge)
            await MeetTrolls();
        else if (ground == Swamp && State.Vehicle == OnFoot)
        {
            CatchSwampFever();
            Watch(1);
        }
        else if (ground == Lava)
        {
            Redraw();
            PrintText("burning");
            HurtAll();
        }
        else if (State.X == codexX && State.Y == codexY && State.Floor == 0 && State.IsOutdoors)
        {
            PrintText("codex-guard");
            if (State.ShrineTasks == 0)
            {
                PrintText("codex-no-quest");
                PrintText("codex-denied");
                State.Y++;
            }
            else
                PrintText("codex-pass");
        }
        ShakeUnderworld();
        EndTurn();
        if (ground == DeepWater && (IsInSkiff || IsOnCarpet))
        {
            PrintText("rough-seas");
            FlashCell(State.Y, State.X);
            StrikeParty();
        }
        if (Kind(ground) == Waterfall)
            FallDownWater();
        await MoveCreatures();
    }

    /// <summary>MAINOUT_8c30.</summary>
    private void ShakeUnderworld()
    {
        const int chance = 0xFF, quake = 0x69;
        if (State.Floor == 0 || Random.Next(chance) != quake)
            return;
        PrintText("earthquake");
        ShakeView();
        HurtAll();
    }

    /// <summary>The less dexterous catch a poison on foot in a swamp (OUTSUBS_a88c).</summary>
    private void CatchSwampFever()
    {
        for (var index = 0; index < State.PartyCount; index++)
        {
            var character = State.Character(index);
            if (character.Status is Ultima5Character.Dead or Ultima5Character.Poisoned || Random.Next(30, 1) <= character.Dexterity)
                continue;
            character.Status = Ultima5Character.Poisoned;
            PrintText("poisoned");
        }
    }

    /// <summary>Attack in Britannia (MAINOUT_88bc). In the program it takes no turn.</summary>
    internal async Task<int> AttackOutdoors()
    {
        PrintText("attack");
        if (State.Cell(State.Y, State.X) <= Shoals && (IsInSkiff || IsOnCarpet))
        {
            PrintText("on-foot");
            return Refused;
        }
        if (!await ChooseDirection())
            return Refused;
        var kind = Kind(FindObject(State.X + State.StepX, State.Y + State.StepY, State.Floor));
        // A whirlpool comes in groups of 0, for which the program divides by 0 and stops. Here there is nothing to attack.
        if (kind == PirateShip || kind >= FirstPerson && kind is not (Shard or Field or Whirlpool))
            await BeginFight(State.StepX);
        else
            PrintText("attack-nothing");
        return Refused;
    }
}
