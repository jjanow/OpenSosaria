namespace OpenSosaria.Core;

/// <summary>The dungeons. See docs/re/ultima3/dungeons.md.</summary>
public sealed partial class Ultima3Session
{
    /// <summary>What an open dungeon cell can hold. Ladders and chests are bits; walls and doors start at 0x80.</summary>
    private static class DungeonContent
    {
        public const byte Empty = 0, TimeLord = 1, Fountain = 2, Wind = 3, Trap = 4, HotRod = 5, Gremlins = 6, Writing = 8;
        public const byte LadderUp = 0x10, LadderDown = 0x20, Chest = 0x40, Wall = 0x80, SecretDoor = 0xA0, Door = 0xC0;
    }

    private static readonly (int X, int Y)[] headings = [(0, -1), (1, 0), (0, 1), (-1, 0)];
    private const byte FirstDungeonFoe = 24, LastDungeonRoll = 6;
    private const byte FountainDamage = 0x25, HotRodDamage = 0x50, StarvingDamage = 5;
    private const int FirstMarkBit = 4;
    /// <summary>The one content below the writing that does nothing.</summary>
    private const byte NothingThere = 7;

    private Ultima3Dungeon? dungeon;
    private Ultima3DungeonArt? dungeonArt;

    private Ultima3Dungeon Dungeon => dungeon ?? throw new InvalidOperationException("There is no dungeon.");

    /// <summary>The cell of the dungeon level under the party.</summary>
    private byte DungeonCell
    {
        get => Dungeon[Level, X, Y];
        set => Dungeon[Level, X, Y] = value;
    }

    /// <summary>The way the party looks in a dungeon: 0 north, 1 east, 2 south, 3 west.</summary>
    public byte Facing { get; private set; }
    /// <summary>The turns of light that are left.</summary>
    public byte Light => torchTurns;

    /// <summary>Plays a dungeon from its entrance until the party is back on the surface. The caller ends the turn.</summary>
    private async Task RunDungeon(string dungeonFile)
    {
        dungeon = new(files.Read(dungeonFile));
        dungeonArt = new(files.Read("DUNGEON.DAT"));
        Party.Place = Ultima3Place.Dungeon;
        (X, Y, Facing) = (1, 1, 1);
        torchTurns = 0;
        Level = 0;
        ShowDungeonHeader();
        Report(new Ultima3ClearViewEvent());
        ObserveDungeon();
        while (true)
        {
            await HaltWhenAllAreOut();
            if (torchTurns == 0)
                Print(text["dungeon-dark"]);
            Write(Prompt);
            await RunDungeonCommand(UpperCase(await ReadKey(Ultima3Wait.Command)));
            do
            {
                if (Place != Ultima3Place.Dungeon)
                {
                    DungeonView = null;
                    return;
                }
                EndDungeonTurn();
            }
            while (await VisitDungeonContent());
        }
    }

    private async Task RunDungeonCommand(ushort key)
    {
        var here = Dungeon[Level, X, Y];
        switch (key)
        {
            case IdleKey: Print(text["command-pass"]); return;
            case Up:
                Print(text["dungeon-advance"]);
                Tread(1, allowDoorways: true);
                return;
            case Down:
                Print(text["dungeon-retreat"]);
                Tread(-1, allowDoorways: false);
                return;
            case Right: Turn("dungeon-turn-right", 1); return;
            case Left: Turn("dungeon-turn-left", -1); return;
            case Ultima3Keys.K:
                Print(text["dungeon-climb"]);
                if ((here & DungeonContent.LadderUp) == 0)
                    Refuse("invalid-move", Unable);
                else if (Level == 0)
                    await LeaveToSosaria();
                else
                    Level--;
                return;
            case Ultima3Keys.D:
                Print(text["dungeon-descend"]);
                if (here >= DungeonContent.Wall || (here & DungeonContent.LadderDown) == 0)
                    Refuse("invalid-move", Unable);
                else
                    Level++;
                return;
            case Ultima3Keys.C: await CastCommand(); return;
            case Ultima3Keys.G or Ultima3Keys.H or Ultima3Keys.I or Ultima3Keys.J or Ultima3Keys.M or Ultima3Keys.N or
                Ultima3Keys.O or Ultima3Keys.P or Ultima3Keys.R or Ultima3Keys.W or Ultima3Keys.Y or Ultima3Keys.Z:
                await RunCommand(key);
                return;
            case Ultima3Keys.V or Ultima3Keys.AltS or Ultima3Keys.AltV: VolumeCommand(); return;
            case var letter when Ultima3Keys.IsLetter(letter): Decline("dungeon-not-here", Unable); return;
            default: Refuse("what", Refused); return;
        }
    }

    /// <summary>Forward, only a plain wall stops the party. Backwards, every door does as well.</summary>
    private void Tread(int steps, bool allowDoorways)
    {
        var x = (byte)(X + headings[Facing].X * steps & Ultima3Dungeon.Size - 1);
        var y = (byte)(Y + headings[Facing].Y * steps & Ultima3Dungeon.Size - 1);
        var ahead = Dungeon[Level, x, y];
        if (allowDoorways ? ahead == DungeonContent.Wall : ahead >= DungeonContent.Wall)
            Refuse("invalid-move", Unable);
        else
            (X, Y) = (x, y);
    }

    private void Turn(string message, int quarter)
    {
        Print(text[message]);
        if (Dungeon[Level, X, Y] >= DungeonContent.SecretDoor)
            Refuse("invalid-move", Unable);
        else
            Facing = (byte)(Facing + quarter & 3);
    }

    private void EndDungeonTurn()
    {
        CountMoves((byte)Party.Size);
        Upkeep();
        if (torchTurns != 0)
            torchTurns--;
        ShowDungeonHeader();
        ShowDungeonView();
    }

    /// <summary>Stops for good once nobody can act.</summary>
    private async Task HaltWhenAllAreOut()
    {
        if (StopWhenAllAreOut())
            await new TaskCompletionSource().Task;
    }

    private void ShowDungeonHeader() => Report(new Ultima3DungeonHeaderEvent(Level, Facing));

    /// <summary>What the party sees in a dungeon, or null in the dark and outside dungeons.</summary>
    public Ultima3DungeonView? DungeonView { get; private set; }

    private void ShowDungeonView()
    {
        DungeonView = torchTurns == 0 ? null : dungeonArt!.View(Dungeon, Level, X, Y, Facing);
        ObserveDungeon();
        Report(new Ultima3DungeonViewEvent(DungeonView));
    }

    /// <summary>What the party walks into. Returns true after a fight, which ends the turn once more.</summary>
    private async Task<bool> VisitDungeonContent()
    {
        var content = Dungeon[Level, X, Y];
        if (content is not DungeonContent.Empty and <= DungeonContent.Writing and not NothingThere)
            ForgetKeys();
        switch (content)
        {
            case DungeonContent.Empty:
                if (Random.Next((byte)(130 + Level)) < HalfRange)
                    return false;
                var foe = FirstDungeonFoe + Math.Min(Random.Next((byte)(Level + 2)), LastDungeonRoll);
                Dungeon[Level, X, Y] = DungeonContent.Chest;
                await Fight((byte)foe);
                return true;
            case DungeonContent.TimeLord:
                Dungeon[Level, X, Y] = DungeonContent.Empty;
                ShowPicture("TIME.IMG");
                Print(text["dungeon-time-lord"]);
                ForgetKeys();
                await ReadKey(Ultima3Wait.AnyKey);
                Write("\n");
                ShowDungeonView();
                Party.Place = Ultima3Place.Dungeon;
                return false;
            case DungeonContent.Fountain:
                await VisitFountain();
                return false;
            case DungeonContent.Wind:
                Print(text["dungeon-wind"]);
                torchTurns = 0;
                Report(new Ultima3ClearViewEvent());
                return false;
            case DungeonContent.Trap:
                Dungeon[Level, X, Y] = DungeonContent.Empty;
                Print(text["dungeon-trap"]);
                Sound(Step, occasion: Ultima3Occasion.Trap);
                // The first in the marching order watches for traps, dead or alive.
                if (IsDeft(Party.Members[0]))
                    Print(text["dungeon-evaded"]);
                else
                    BlastParty();
                return false;
            case DungeonContent.HotRod:
                await TouchHotRod();
                return false;
            case DungeonContent.Gremlins:
                Dungeon[Level, X, Y] = DungeonContent.Empty;
                MeetGremlins();
                return false;
            case DungeonContent.Writing:
                Dungeon[Level, X, Y] = DungeonContent.Empty;
                Print(text["dungeon-writing"]);
                Print(Dungeon.Message(Level));
                Write("\n");
                return false;
            default: return false;
        }
    }

    private void ShowPicture(string file)
    {
        Report(new Ultima3PictureEvent(file));
        Party.Place = Ultima3Place.Shrine;
    }

    /// <summary>Every member may drink, as often as they like. The fountain's column tells what it does.</summary>
    private async Task VisitFountain()
    {
        ObserveFountain();
        ShowPicture("FOUNTAIN.IMG");
        ForgetKeys();
        while (true)
        {
            Print(text["dungeon-fountain"]);
            var player = await ReadPlayer();
            if (player == 0)
                break;
            var member = Party.Members[player - 1];
            if (!member.IsActive)
            {
                Decline("fountain-refused", Unable);
                continue;
            }
            switch (X & 3)
            {
                case 0:
                    Print(text["dungeon-poison"]);
                    member.Status = Ultima3Character.Poisoned;
                    FlashHit(player - 1);
                    break;
                case 1:
                    member.HitPoints = member.MaximumHitPoints;
                    Print(text["dungeon-heal"]);
                    break;
                case 2:
                    Print(text["dungeon-acid"]);
                    Damage(member, FountainDamage);
                    Report(new Ultima3InvertViewEvent());
                    FlashHit(player - 1);
                    Report(new Ultima3InvertViewEvent());
                    break;
                default:
                    Print(text["dungeon-cure"]);
                    member.Status = Ultima3Character.Good;
                    break;
            }
            ReportStatus();
        }
        Party.Place = Ultima3Place.Dungeon;
        ShowDungeonView();
    }

    /// <summary>One member may touch the rod on each visit. The column gives the mark: king, snake, fire or force.</summary>
    private async Task TouchHotRod()
    {
        ShowPicture("BRAND.IMG");
        Print(text["dungeon-hot-rod"]);
        ForgetKeys();
        var player = await ReadPlayer();
        if (player != 0)
        {
            var member = Party.Members[player - 1];
            member.MarksAndCards |= (byte)(1 << (X & 3) + FirstMarkBit);
            FlashHit(player - 1);
            Damage(member, HotRodDamage);
            ReportStatus();
            Print(text["dungeon-marked"]);
        }
        Party.Place = Ultima3Place.Dungeon;
        ShowDungeonView();
    }

    private void MeetGremlins()
    {
        var index = Random.Next((byte)Party.Size);
        var member = Party.Members[index];
        if (member.IsActive)
        {
            Print(text["dungeon-gremlins"]);
            // They eat a hundred rations.
            var borrow = false;
            var hundreds = Ultima3Bcd.Subtract((byte)(member.Food >> 8), 1, ref borrow);
            member.Food = borrow ? (ushort)0 : (ushort)(hundreds << 8 | (byte)member.Food);
            if (borrow)
            {
                Print(text["starving"]);
                FlashHit(index);
                Damage(member, StarvingDamage);
            }
        }
        ReportStatus();
        Sound(Escaped, occasion: Ultima3Occasion.Gremlins);
    }

    /// <summary>The level seen from above, as 16 by 16 characters of the game's font, while a gem shows it.</summary>
    public IReadOnlyList<byte> DungeonPlan()
    {
        var characters = new byte[Ultima3Dungeon.Size * Ultima3Dungeon.Size];
        for (var i = 0; i < characters.Length; i++)
            characters[i] = Dungeon[Level, i % Ultima3Dungeon.Size, i / Ultima3Dungeon.Size] switch
            {
                DungeonContent.Door => 1,
                DungeonContent.SecretDoor => 2,
                DungeonContent.Wall => 3,
                DungeonContent.LadderUp | DungeonContent.LadderDown => 4,
                DungeonContent.LadderDown => 5,
                DungeonContent.LadderUp => 6,
                DungeonContent.Empty => 0,
                _ => (byte)'?'
            };
        return characters;
    }

    /// <summary>Shows the plan of the map or of the dungeon level until a key is pressed.</summary>
    private async Task ShowPlan()
    {
        showingPlan = true;
        Report(new Ultima3PlanEvent());
        await ReadKey(Ultima3Wait.AnyKey);
        showingPlan = false;
    }
}
