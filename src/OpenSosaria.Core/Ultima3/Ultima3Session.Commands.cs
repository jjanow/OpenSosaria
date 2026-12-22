namespace OpenSosaria.Core;

/// <summary>The command letters and the short commands. See docs/re/ultima3/commands.md.</summary>
public sealed partial class Ultima3Session
{
    private const ushort AttackKey = 0x1E41, BoardKey = 0x3042, ExitKey = 0x2D58, VolumeKey = 0x2F56, VolumeControlKey = 0x1F00,
        VolumeAltKey = 0x2F00, StatsKey = 0x2C5A, EnterKey = 0x1245, LookKey = 0x264C, ModifyKey = 0x324D, KlimbKey = 0x254B,
        HandKey = 0x2348, TransactKey = 0x1454, UnlockKey = 0x1655, IgniteKey = 0x1749, QuitKey = 0x1051, ReadyKey = 0x1352,
        WearKey = 0x1157, CastKey = 0x2E43, FireKey = 0x2146, JoinKey = 0x244A, DescendKey = 0x2044, NegateKey = 0x314E,
        GetChestKey = 0x2247, PeerKey = 0x1950, StealKey = 0x1F53, YellKey = 0x1559, OtherKey = 0x184F;

    private bool showingPlan;
    private byte torchTurns;

    private static bool IsCommand(ushort key) => key is Up or Down or Right or Left or IdleKey or BoardKey or ExitKey or
        VolumeKey or VolumeControlKey or VolumeAltKey or StatsKey or EnterKey or LookKey or ModifyKey or KlimbKey or HandKey or
        TransactKey or UnlockKey or IgniteKey or QuitKey or ReadyKey or WearKey or CastKey or FireKey or JoinKey or DescendKey or
        NegateKey or GetChestKey or PeerKey or StealKey or YellKey or OtherKey;

    /// <summary>
    /// Runs one command up to the end of the turn, which the caller adds. The dungeon loop has its own table, which
    /// shares some of these routines.
    /// </summary>
    private async Task RunCommand(ushort key)
    {
        switch (key)
        {
            case Up: StepNorth(); break;
            case Down: StepSouth(); break;
            case Right: StepEast(); break;
            case Left: StepWest(); break;
            case IdleKey: Print(text["command-pass"]); break;
            case BoardKey: BoardCommand(); break;
            case ExitKey: ExitCommand(); break;
            case VolumeKey or VolumeControlKey or VolumeAltKey: VolumeCommand(); break;
            case StatsKey: await StatsCommand(); break;
            case EnterKey: await EnterCommand(); break;
            case LookKey: await LookCommand(); break;
            case ModifyKey: await ModifyCommand(); break;
            case KlimbKey: Print(text["command-klimb"]); Refuse("what", Refused); break;
            case DescendKey: Print(text["command-descend"]); Refuse("what", Refused); break;
            case HandKey: await HandCommand(); break;
            case TransactKey: await TransactCommand(); break;
            case UnlockKey: await UnlockCommand(); break;
            case IgniteKey: await IgniteCommand(); break;
            case QuitKey: QuitCommand(); break;
            case ReadyKey: await ReadyCommand(); break;
            case WearKey: await WearCommand(); break;
            case CastKey: await CastCommand(); break;
            case FireKey: await FireCommand(); break;
            case JoinKey: await JoinCommand(); break;
            case NegateKey: await NegateCommand(); break;
            case GetChestKey: await GetChestCommand(); break;
            case PeerKey: await PeerCommand(); break;
            case StealKey: await StealCommand(); break;
            case YellKey: await YellCommand(); break;
            case OtherKey: await OtherCommand(); break;
            default: throw new ArgumentOutOfRangeException(nameof(key));
        }
    }

    private void VolumeCommand()
    {
        Print(text["command-volume"]);
        SoundOn = !SoundOn;
        Print(text[SoundOn ? "volume-on" : "volume-off"]);
    }

    private async Task LookCommand()
    {
        Print(text["command-look"]);
        var (directionX, directionY) = await ReadDirection();
        if ((directionX, directionY) == (0, 0))
            return;
        Print(text["look-arrow"]);
        Print(ItemName((map[Stride(X, directionX), Stride(Y, directionY)] >> 2) + 1));
        Write("\n");
    }

    private async Task ModifyCommand()
    {
        Print(text["command-modify"]);
        if (await ReadMember() is not { } first)
            return;
        Print(text["second-player"]);
        if (await ReadMember() is not { } second)
            return;
        var numbers = Party.RosterNumbers;
        var (i, j) = (IndexOf(first), IndexOf(second));
        (numbers[i], numbers[j]) = (numbers[j], numbers[i]);
        for (var at = 0; at < Ultima3Character.Length; at++)
            (first.Record[at], second.Record[at]) = (second.Record[at], first.Record[at]);
        Report(new Ultima3FrameEvent());
        // Drawing the frame again also moves the moons once more.
        AdvanceMoons();
        ReportStatus();
        Print(text["exchanged"]);
    }

    private async Task JoinCommand()
    {
        Print(text["command-join"]);
        if (await ReadMember() is not { } holder)
            return;
        ushort total = 0;
        for (var i = 0; i < Party.Size; i++)
        {
            total = Ultima3Bcd.Add(total, Party.Members[i].Gold, out var tooMuch);
            if (!tooMuch)
                continue;
            Print(text["no-more-room"]);
            Sound(Unable);
            return;
        }
        foreach (var member in Party.Members)
            member.Gold = 0;
        holder.Gold = total;
    }

    /// <summary>Takes one of a counted item. False, with the refusal, when there is none.</summary>
    private bool Spend(ref byte count)
    {
        var borrow = false;
        var left = Ultima3Bcd.Subtract(count, 1, ref borrow);
        if (borrow)
        {
            Refuse("none-left", Refused);
            return false;
        }
        count = left;
        return true;
    }

    private async Task PeerCommand()
    {
        Print(text["command-peer"]);
        if (await ReadMember() is not { } member || !Spend(ref member.Record[Ultima3Character.GemsOffset]))
            return;
        // Neither the wind nor the whirlpool moves while the plan is up.
        showingPlan = true;
        Report(new Ultima3PlanEvent());
        await ReadKey(Ultima3Wait.AnyKey);
        showingPlan = false;
    }

    private async Task IgniteCommand()
    {
        const byte burningTurns = 0xFF;
        Print(text["command-ignite"]);
        if (Place != Ultima3Place.Dungeon)
        {
            Refuse("not-here", Unable);
            return;
        }
        Print(text["whose-torch"]);
        if (await ReadMember() is { } member && Spend(ref member.Record[Ultima3Character.TorchesOffset]))
            torchTurns = burningTurns;
    }

    private async Task NegateCommand()
    {
        Print(text["command-negate"]);
        if (await ReadMember() is { } member && Spend(ref member.Record[Ultima3Character.PowdersOffset]))
            negatedTurns = StoppedByNegateTime;
    }

    /// <summary>Doors open only to the east or west.</summary>
    private async Task UnlockCommand()
    {
        Print(text["command-unlock"]);
        var (directionX, directionY) = await ReadDirection();
        if ((directionX, directionY) == (0, 0))
            return;
        var x = Stride(X, directionX);
        if (directionY != 0 || map[x, Y] != DoorCell)
        {
            Refuse("not-here", Unable);
            return;
        }
        Print(text["whose-key"]);
        if (await ReadMember() is not { } member || !Spend(ref member.Record[Ultima3Character.KeysOffset]))
            return;
        map[x, Y] = (byte)(tileHere << 2);
        ReportOccasion(Ultima3Occasion.DoorUnlocked);
        DrawView();
    }

    /// <summary>Saves the game and stops, as the reference card describes. In the program play goes on.</summary>
    private void QuitCommand()
    {
        Print(text["command-quit"]);
        if (Place != Ultima3Place.Sosaria)
        {
            Print(text["only-on-surface"]);
            Sound(Unable);
            return;
        }
        (Party.SosariaX, Party.SosariaY) = (X, Y);
        PrintMoves();
        Print(text["please-wait"]);
        SaveSosaria();
        HasQuit = Ended = !PlaysAsProgram;
    }

    private void PrintMoves()
    {
        for (var i = Party.MoveDigits.Length - 1; i >= 0; i--)
            Write(Digits(Party.MoveDigits[i]));
        Print(text["moves"]);
    }
}
