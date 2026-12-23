namespace OpenSosaria.Core;

/// <summary>Playing a dungeon: its turns, creatures and hazards. See docs/re/ultima4/dungeons.md.</summary>
public sealed partial class Ultima4Session
{
    internal const int DungeonSide = 8, DungeonLevels = 8, DungeonLength = DungeonSide * DungeonSide * DungeonLevels;
    /// <summary>What a cell holds, in its high half. The low half is a creature, or the kind of the thing.</summary>
    private const byte DungeonChest = 0x40, DungeonOrb = 0x70, DungeonTrap = 0x80, DungeonFountain = 0x90, DungeonField = 0xA0,
        DungeonAltar = 0xB0, DungeonDoorway = 0xC0, DungeonRoomDoor = 0xD0, DungeonHiddenDoor = 0xE0, DungeonWall = 0xF0,
        DungeonLadderDown = 0x20;

    /// <summary>The cells behind and before the party (95ca, 943c, 8ce8, 8ce9). <see cref="Under"/> is the party's own.</summary>
    internal byte Behind { get; set; }
    internal byte Ahead { get; set; }
    internal byte SecondAhead { get; set; }
    internal byte ThirdAhead { get; set; }

    /// <summary>A cell of the party's level.</summary>
    private ref byte DungeonCell(int x, int y) => ref Cells[DungeonIndex(x, y)];
    /// <summary>Negative after a dungeon was left: the level is then -1.</summary>
    private int DungeonIndex(int x, int y) => ((short)Party.Level * DungeonSide + (y & DungeonSide - 1)) * DungeonSide + (x & DungeonSide - 1);
    private bool HasLeftDungeon => (short)Party.Level < 0;

    /// <summary>Notes the cells around the party (routine ae41).</summary>
    private void LookAround()
    {
        if (HasLeftDungeon)
            return;
        var (x, y) = rules.DungeonStep(Party.Facing);
        Behind = DungeonCell(Party.X - x, Party.Y - y);
        Under = DungeonCell(Party.X, Party.Y);
        Ahead = DungeonCell(Party.X + x, Party.Y + y);
        SecondAhead = DungeonCell(Party.X + x * 2, Party.Y + y * 2);
        ThirdAhead = DungeonCell(Party.X + x * 3, Party.Y + y * 3);
    }

    /// <summary>
    /// Loads the cells of the dungeon of <see cref="Ultima4Party.Location"/> and clears its creatures (routine 3e94).
    /// </summary>
    internal void LoadDungeon()
    {
        files.Read(DungeonFile).AsSpan(0, DungeonLength).CopyTo(Cells);
        Objects.Tile.Clear();
    }

    private string DungeonFile => text["dungeon-file", Party.Location - Ultima4Places.FirstDungeon].ToUpperInvariant();

    /// <summary>Loads DNGMAP.SAV and goes on in the dungeon a game was saved in (in routine 191e).</summary>
    private Task ResumeDungeon()
    {
        Scene = Ultima4Scene.Dungeon;
        files.Read(SavedDungeonFile).AsSpan(0, DungeonLength).CopyTo(Cells);
        Play(Ultima4Music.Place);
        return RunDungeon();
    }

    /// <summary>
    /// Plays the dungeon of <see cref="Ultima4Party.Location"/>, whose cells are loaded, until the party leaves it
    /// (routine 84d2).
    /// </summary>
    internal async Task RunDungeon()
    {
        redrawsDungeon = true;
        Drain();
        ushort lastKey = 0;
        do
        {
            await MeetHazard();
            Put(PromptMark);
            Redraw();
            if (!await AnyoneActs())
                await Print(text["dungeon-asleep"]);
            else
            {
                var key = await ReadKey(Ultima4Input.Command, "CDGHIKMNPQRSUVWZ", Ultima4Wait.Command);
                await RunDungeonCommand(key, lastKey);
                lastKey = key;
                LookAround();
            }
            if (takesTurn && !HasLeftDungeon)
                await EndDungeonTurn();
            takesTurn = true;
        }
        while (!HasLeftDungeon);
        await LeavePlace();
    }

    private async Task RunDungeonCommand(ushort key, ushort lastKey)
    {
        switch (key)
        {
            case Up or ShiftUp: await GoNorth(); return;
            case Down or ShiftDown: await GoSouth(); return;
            case Right or ShiftRight: await GoEast(); return;
            case Left or ShiftLeft: await GoWest(); return;
            case Space: await Print(text["pass"]); return;
            case ShowKarma when lastKey == BeforeShowKarma: PrintKarma(); return;
        }
        switch (UpperCase(key))
        {
            case 'C': await Cast(); break;
            case 'D': await Descend(); break;
            case 'G': await GetChest(); break;
            case 'H': await HoleUp(); break;
            case 'I': await Ignite(); break;
            case 'K': await Klimb(); break;
            case 'M': await Mix(); break;
            case 'N': await NewOrder(); break;
            case 'P': await Peer(); break;
            case 'Q': await Quit(); break;
            case 'R': await ReadyWeapon(); break;
            case 'S': await SearchDungeon(); break;
            case 'U': await Use(); break;
            case 'V': await ToggleVolume(); break;
            case 'W': await WearArmour(); break;
            case 'Z': await ShowStats(); break;
            case >= 'A' and <= 'Y':
                await Decline("not-here");
                Sound(UnknownCue);
                break;
            default:
                await Print(text["dungeon-bad-command"]);
                Sound(UnknownCue);
                takesTurn = false;
                break;
        }
    }

    /// <summary>The end of a turn in a dungeon (routine 87e2).</summary>
    private async Task EndDungeonTurn()
    {
        await AnyoneActs();
        for (var i = 0; i < Party.Size; i++)
        {
            var member = Party.Members[i];
            if (member.Status == Ultima4Character.Asleep && (Random.Next() & 7) == 0)
                member.Status = Ultima4Character.Good;
            else if (member.Status == Ultima4Character.Poisoned)
            {
                Harm(i, PoisonHarm);
                FlashMember(i);
            }
        }
        if (Eat(Party.Size))
        {
            await Print(text["dungeon-starving"]);
            for (var i = 0; i < Party.Size; i++)
                if (Party.Members[i].IsAlive)
                    Harm(i, StarvingHarm);
            FlashParty();
        }
        RegainMagic();
        MoveDungeonCreatures();
        SpawnDungeonCreatures();
        if (Party.Lit != 0)
            Party.Lit--;
        Party.Moves++;
        if (AuraTurns != 0 && --AuraTurns == 0)
            Aura = NoAura;
        if (Party.Lit == 0)
            await Print(text["dungeon-dark"]);
        ShowParty();
        if (await MeetDungeonCreature())
            return;
        while ((Under & 0xF0) == DungeonRoomDoor)
        {
            await AnyoneActs();
            await EnterRoom();
            DrawDungeon(withThings: false);
        }
    }

    // Creatures

    /// <summary>Creatures of the level walk about. Mimics and reapers stay (routine 9414).</summary>
    private void MoveDungeonCreatures()
    {
        const int mostTries = 8;
        for (var i = Ultima4Objects.Count - 1; i >= 0; i--)
        {
            var (tile, x, y) = (Objects.Tile[i], Objects.X[i], Objects.Y[i]);
            if (tile is 0 or Ultima4Creatures.Reaper or Ultima4Creatures.Mimic || Objects.Behaviour[i] != Party.Level ||
                x == Party.X && y == Party.Y)
                continue;
            for (var tries = mostTries; tries > 0; tries--)
            {
                var (across, down) = (RandomSign(), RandomSign());
                var acrossFirst = (Random.Next() & 1) != 0 && across != 0;
                var (toX, toY) = ((byte)(x + across & DungeonSide - 1), (byte)(y + down & DungeonSide - 1));
                if (acrossFirst && CanGo(i, toX, y))
                    toY = y;
                else if (down != 0 && CanGo(i, x, toY))
                    toX = x;
                else if (CanGo(i, toX, y))
                    toY = y;
                else
                    continue;
                DungeonCell(toX, toY) |= CreatureInCell(tile);
                DungeonCell(x, y) &= 0xF0;
                (Objects.PreviousX[i], Objects.PreviousY[i]) = (x, y);
                (Objects.X[i], Objects.Y[i]) = (toX, toY);
                break;
            }
        }
        Redraw();

        // Routine 93a5
        bool CanGo(int i, byte x, byte y)
        {
            var cell = DungeonCell(x, y);
            return (cell & 0xF) == 0 && (cell & 0xE0) != DungeonTrap &&
                (cell & 0xF0) is not (DungeonField or DungeonRoomDoor or DungeonWall) &&
                ((Random.Next() & 7) == 0 || Objects.PreviousX[i] != x || Objects.PreviousY[i] != y);
        }
    }

    private static byte CreatureInCell(byte tile) => (byte)((tile - Ultima4Creatures.Rat) / 4 + 1);

    /// <summary>Up to two creatures wander in on each level and four more places above it (routine 95aa).</summary>
    private void SpawnDungeonCreatures()
    {
        for (var i = Party.Level * 4 + 1; i >= 0 && i >> 2 >= Party.Level; i--)
        {
            if (Objects.Tile[i] != 0)
                continue;
            var (x, y) = ((byte)(Random.Next() & 7), (byte)(Random.Next() & 7));
            if (x == Party.X || y == Party.Y || DungeonCell(x, y) != 0)
                continue;
            var tile = (byte)(((Random.Next() & 3) + Party.Level) * 4 + Ultima4Creatures.Rat);
            if (tile == Ultima4Creatures.Mimic)
                continue;
            Objects.Tile[i] = tile;
            Objects.X[i] = Objects.PreviousX[i] = x;
            Objects.Y[i] = Objects.PreviousY[i] = y;
            Objects.Behaviour[i] = (byte)Party.Level;
            DungeonCell(x, y) = CreatureInCell(tile);
        }
    }

    /// <summary>Fights the creature in the party's cell. False when there is none (routine 8743).</summary>
    private async Task<bool> MeetDungeonCreature()
    {
        if ((Under & 0xF) == 0 ||
            (Under & 0xF0) is DungeonTrap or DungeonFountain or DungeonField or DungeonRoomDoor or DungeonWall)
            return false;
        Attacker = Enemy = (byte)((Under & 0xF) * 4 + Ultima4Creatures.Rat - 4);
        DungeonCell(Party.X, Party.Y) &= 0xF0;
        for (var i = Ultima4Objects.Count - 1; i >= 0; i--)
            if (Objects.Behaviour[i] == Party.Level && Objects.X[i] == Party.X && Objects.Y[i] == Party.Y)
            {
                Objects.X[i] = Objects.Y[i] = Objects.Tile[i] = Objects.Behaviour[i] = 0;
                break;
            }
        // Routine 7d50
        LoadBattlefield(text["dungeon-battlefield", rules.DungeonGround(Under >> 4)]);
        await FightOnField();
        redrawsDungeon = true;
        return true;
    }

    // Hazards

    /// <summary>What the party's cell does to it on arrival, or to the character at turn in a fight (routine 9209).</summary>
    private async Task MeetHazard()
    {
        if (Scene == Ultima4Scene.Outdoors && Under == Ultima4Tiles.Bridge && (Random.Next() & 7) == 0)
        {
            await Print(text["bridge-trolls"]);
            Attacker = Ultima4Creatures.Troll;
            FightPlace = (Party.X, Party.Y);
            FightGround = Ultima4Tiles.Bridge;
            await StartFight();
            return;
        }
        // In the air nothing happens. The torch and the balloon share this word.
        if (Scene < Ultima4Scene.Dungeon && Party.Lit != 0)
            return;
        if (Scene > Ultima4Scene.Dungeon)
            BurnMember();
        else if (Scene == Ultima4Scene.Dungeon)
            await MeetDungeonHazard();
        else
            await MeetField(Under);
    }

    private async Task MeetDungeonHazard()
    {
        const byte winds = 0x80, firstPit = 0x88;
        switch (Under & 0xF0)
        {
            case DungeonField:
                await MeetField((byte)(Under & 3 | Ultima4Tiles.PoisonField));
                break;
            case DungeonTrap when Under == winds:
                await Print(text["dungeon-winds"]);
                Party.Lit = 0;
                break;
            case DungeonTrap:
                await Print(text[Under < firstPit ? "falling-rocks" : "dungeon-pit"]);
                await DamageParty();
                break;
        }
    }

    /// <summary>The harm of fire and lightning to the character at turn in a fight.</summary>
    private void ScorchMember()
    {
        FlashHurt(Active);
        Harm(Active, Random.Next() % 32 + 16);
    }

    private async Task MeetField(byte tile)
    {
        switch (tile)
        {
            case Ultima4Tiles.Marsh or Ultima4Tiles.PoisonField: PoisonParty(); break;
            // Lightning bars the way, and in the program does nothing else.
            case Ultima4Tiles.EnergyField when !PlaysAsProgram:
            case Ultima4Tiles.FireField or Ultima4Tiles.Lava: await DamageParty(); break;
            case Ultima4Tiles.SleepField: SleepParty(); break;
        }
    }

    // Routine 91d1
    private void PoisonParty()
    {
        for (var i = Party.Size - 1; i >= 0; i--)
            if (Party.Members[i].Status == Ultima4Character.Good && (Random.Next() & 7) == 0)
                AfflictMember(i, Ultima4Character.Poisoned);
    }

    // Routine 919a
    private void SleepParty()
    {
        for (var i = Party.Size - 1; i >= 0; i--)
            if (CanAct(i) && (Random.Next() & 3) == 0)
                AfflictMember(i, Ultima4Character.Asleep);
    }

    private void AfflictMember(int member, byte status)
    {
        Party.Members[member].Status = status;
        FlashHurt(member);
        ShowParty();
    }

    // The part of routine 9209 for a fight
    private void BurnMember()
    {
        if (Battlefield.MemberTile[Active] == 0)
            return;
        switch (View[CellIndex(Battlefield.MemberX[Active], Battlefield.MemberY[Active])])
        {
            case Ultima4Tiles.Marsh or Ultima4Tiles.PoisonField when Party.Members[Active].Status == Ultima4Character.Good:
                AfflictMember(Active, Ultima4Character.Poisoned);
                break;
            case Ultima4Tiles.SleepField when CanAct(Active):
                Battlefield.MemberTile[Active] = Ultima4Tiles.Body;
                AfflictMember(Active, Ultima4Character.Asleep);
                break;
            case Ultima4Tiles.EnergyField when !PlaysAsProgram:
            case Ultima4Tiles.FireField or Ultima4Tiles.Lava:
                ScorchMember();
                break;
        }
    }

}
