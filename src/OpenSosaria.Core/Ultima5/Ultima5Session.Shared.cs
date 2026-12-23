namespace OpenSosaria.Core;

/// <summary>Routines that many commands share: choosing members and directions, finding objects, and where one can go.</summary>
public sealed partial class Ultima5Session
{
    internal const int NoMember = -1, NobodyChosen = -2;

    /// <summary>
    /// Chooses a member with the arrows or a digit in the party's window (routine 2d7a).
    /// </summary>
    /// <returns>A place from 0, <see cref="NoMember"/> for Escape, or <see cref="NobodyChosen"/> for the digit 0 where it is allowed.</returns>
    internal async Task<int> ChooseMember(bool allowsNobody = false)
    {
        int chosen = 0, marked = -1;
        if (State.IsInFight && State.Acting != None && Actor(State.Acting & 31).IsMember)
            TurnMemberOver(Actor(State.Acting & 31).Number);
        ShowTitle(text["select"]);
        while (true)
        {
            if (marked != chosen)
            {
                TurnMemberOver(chosen);
                marked = chosen;
            }
            int key;
            do
                key = await ReadCommandKey(Ultima5Input.Member);
            while (key > '7');
            var isDone = false;
            switch (key)
            {
                case >= '1' and <= '6' when key - '1' < State.PartyCount:
                    chosen = key - '1';
                    break;
                case South or East:
                    chosen = Math.Min(chosen + 1, State.PartyCount - 1);
                    break;
                case North or West:
                    chosen = Math.Max(chosen - 1, 0);
                    break;
                case Ultima5Keys.Escape:
                    (chosen, isDone) = (NoMember, true);
                    break;
                case '0' when allowsNobody:
                    (chosen, isDone) = (NobodyChosen, true);
                    break;
                case Ultima5Keys.Enter or Ultima5Keys.Space:
                    isDone = true;
                    break;
            }
            if (marked != chosen)
                TurnMemberOver(marked);
            if (!isDone)
                continue;
            if (chosen >= 0)
                TurnMemberOver(chosen);
            ClearTitle();
            return chosen;
        }
    }

    /// <summary>
    /// Who does something: the active player, the one on turn in a fight, the only one who can, or one who is asked for
    /// (routine 4988).
    /// </summary>
    internal async Task<int> ChooseActor()
    {
        var chosen = NoMember;
        if (State.Location > FirstFight)
            chosen = Actor(State.Acting).Number;
        else if (State.ActivePlayer != None)
            chosen = State.ActivePlayer;
        else
        {
            var able = 0;
            for (var index = 0; index < State.PartyCount; index++)
                if (State.Character(index).CanAct)
                    (able, chosen) = (able + 1, index);
            while (able > 1)
            {
                PrintText("player");
                chosen = await ChooseMember();
                if (chosen < 0)
                    break;
                if (!State.Character(chosen).CanAct)
                {
                    PrintText("player-disabled");
                    continue;
                }
                Print(State.Character(chosen).Name);
                if (Current.Column != 0)
                    Put((byte)'\n');
                break;
            }
        }
        if (chosen == NoMember)
            PrintText("player-none");
        else if (chosen == NobodyChosen)
            Put((byte)'\n');
        return chosen;
    }

    /// <summary>
    /// A direction by the arrows (routine 35ec), left in <see cref="Ultima5State.StepX"/> and <see cref="Ultima5State.StepY"/>.
    /// Space and Escape pass, which is 0.
    /// </summary>
    internal async Task<bool> ChooseDirection()
    {
        (State.StepX, State.StepY) = (0, 0);
        int key;
        do
            key = await ReadCommandKey(Ultima5Input.Direction);
        while (key is not (' ' or North or South or West or East));
        switch (key)
        {
            case West:
                PrintText("west");
                State.StepX--;
                return true;
            case East:
                PrintText("east");
                State.StepX++;
                return true;
            case North:
                PrintText("north");
                State.StepY--;
                return true;
            case South:
                PrintText("south");
                State.StepY++;
                return true;
            default:
                PrintText("pass");
                return false;
        }
    }

    /// <summary>A digit makes a member the active player, and 0 none (routine 4080).</summary>
    /// <returns>Whether the digit was refused.</returns>
    private bool SetActivePlayer(int digit)
    {
        var member = digit - '1';
        PrintText("set-active");
        if (digit == '0')
        {
            PrintText("active-none");
            State.ActivePlayer = None;
        }
        else if (member >= State.PartyCount || State.Character(member).Status is Ultima5Character.Dead or Ultima5Character.Asleep)
        {
            PrintText("active-invalid");
            return true;
        }
        else
        {
            State.ActivePlayer = (byte)member;
            Print(State.Character(member).Name);
            Put((byte)'\n');
        }
        ShowParty();
        return false;
    }

    /// <summary>Whether anyone can act: 0 with the first who can in StepX, 1 if all sleep, -1 if all are dead (routine 39fc).</summary>
    internal int FindFirstAble()
    {
        var asleep = 0;
        for (var index = 0; index < State.PartyCount; index++)
        {
            var character = State.Character(index);
            if (character.CanAct)
            {
                State.StepX = (short)index;
                return 0;
            }
            if (character.Status == Ultima5Character.Asleep)
                asleep++;
        }
        return asleep == 0 ? -1 : 1;
    }

    private bool IsAt(Ultima5Object thing, int x, int y, int floor) => thing.X == x && thing.Y == y &&
        (State.IsInFight || thing.Floor == floor);

    /// <summary>
    /// The tile of the first object from the first on, or from the last back, that stands in a cell, or 0 (routines 368e and 3702). The
    /// program leaves its number in StepX, also the one past the end of the search.
    /// </summary>
    internal byte FindObject(int x, int y, int floor)
    {
        for (var index = 1; index < Ultima5Object.Count; index++)
            if (IsAt(State.Object(index), x, y, floor))
                return Found(index);
        State.StepX = Ultima5Object.Count;
        return 0;
    }

    internal byte FindObjectBackwards(int x, int y, int floor)
    {
        for (var index = Ultima5Object.Count - 1; index >= 0; index--)
            if (IsAt(State.Object(index), x, y, floor))
                return Found(index);
        State.StepX = -1;
        return 0;
    }

    private byte Found(int index)
    {
        State.StepX = (short)index;
        return State.Object(index).Tile;
    }

    /// <summary>An unused record, or one with a given tile that is out of sight, from the last back, or -1 (routine 3776).</summary>
    internal int FindFreeOrFar(byte tile)
    {
        for (var index = Ultima5Object.Count - 1; index >= 0; index--)
        {
            var thing = State.Object(index);
            if (thing.Tile == 0)
                return index;
            if (thing.Tile != tile)
                continue;
            if (thing.Floor != State.Floor || Math.Abs(State.X - thing.X) > ViewMiddle && Math.Abs(State.Y - thing.Y) > ViewMiddle)
                return index;
        }
        return -1;
    }

    /// <summary>The first of records 1 to 23 with a tile in a range, except B5, and if asked for out of sight (routine 3868). 0 for none.</summary>
    private int FindReplaceable(int first, int last, bool outOfSight)
    {
        const int end = 24;
        const byte kept = 0xB5;
        for (var index = 1; index < end; index++)
        {
            var thing = State.Object(index);
            if (thing.Tile >= first && thing.Tile <= last && thing.Tile != kept && (!outOfSight ||
                (byte)(thing.X - State.X + ViewMiddle) >= ViewSide || (byte)(thing.Y - State.Y + ViewMiddle) >= ViewSide))
                return index;
        }
        return 0;
    }

    /// <summary>A record for a new object. If none is free, what is least missed makes room (routine 38e4).</summary>
    internal int FindFreeObject()
    {
        ReadOnlySpan<(int First, int Last, bool OutOfSight)> order =
        [
            (0, 0, false), (1, 0x0F, true), (0x80, 0xFF, true), (0x10, 0x11, true), (0x30, 0x7F, true),
            (1, 0x0F, false), (0x80, 0xFF, false), (0x10, 0x11, false), (0x30, 0x7F, false), (0, 0xFF, false)
        ];
        foreach (var (first, last, outOfSight) in order)
            if (FindReplaceable(first, last, outOfSight) is not 0 and var index)
                return index;
        return 0;
    }

    /// <summary>Fills an object's record but for its animation and last byte (routine 3a74).</summary>
    internal void SetObject(int index, byte tile, byte shown, byte x, byte y, byte floor, byte quality)
    {
        var thing = State.Object(index);
        (thing.Tile, thing.Shown, thing.X, thing.Y, thing.Floor, thing.Quality) = (tile, shown, x, y, floor, quality);
    }

    /// <summary>Changes a cell of a place, unless the tile is 0 (routine 39cc).</summary>
    private void SetPlaceCell(int row, int column, byte tile)
    {
        if (State.IsInPlace && tile != 0)
            State.Cell(row, column) = tile;
    }

    /// <summary>A hit shows over a cell (routine 3522).</summary>
    private void FlashCell(int row, int column)
    {
        if (!State.IsInFight)
            (row, column) = (row - (State.Y - ViewMiddle), column - (State.X - ViewMiddle));
        DrawTile(row, column, HitTile);
        Noise(2000, 3000, 10);
        Redraw();
    }

    private const int HitTile = 0;

    /// <summary>A hit shows over an object, or over one in a fight and then in the party's window too (routine 3564).</summary>
    private void FlashObject(int index)
    {
        var member = -1;
        if (State.IsInFight)
        {
            var actor = Actor(index);
            if (actor.IsMember)
                member = actor.Number;
            index = actor.Thing;
        }
        DrawTile(State.Object(index).Y, State.Object(index).X, HitTile);
        if (member < 0)
            Noise(2000, 3000, 10);
        else
        {
            TurnMemberOver(member);
            Noise(500, 3000, 40);
            TurnMemberOver(member);
        }
        Redraw();
    }

    /// <summary>Whether a tile lets a walker through (routine 2bd4). Only people and ghosts can sit down.</summary>
    private bool LetsWalk(int tile, byte mover)
    {
        if ((mover & 0xFE) != 0x1C && (mover & 0xF0) != 0x40 && (tile & 0xFC) == 0x90)
            return false;
        return (rules.SolidTiles[tile >> 3] & 0x80 >> (tile & 7)) == 0;
    }

    /// <summary>Water and coast (routine 2c2e).</summary>
    private static bool IsWater(int tile) => tile < 4 || (byte)(tile & 0xF0) == 0x60;

    /// <summary>Whether a mover, by its tile, can enter a tile (routine 2c4c).</summary>
    internal bool CanEnter(int tile, byte mover)
    {
        const int swamp = 4, grass = 5, lava = 0x8F;
        var side = 8 >> (mover & 3);
        return rules.MovementKinds[mover >> 2] switch
        {
            0 => LetsWalk(tile, mover),
            1 => IsWater(tile),
            2 => (tile & 0xF0) == 0x60 || IsWater(tile) || LetsWalk(tile, mover),
            3 => LetsWalk(tile, mover) && tile is not (lava or swamp),
            4 => !IsWater(tile),
            5 when (tile & 0xFC) == 0x34 => (rules.CoastSides[tile - 0x34] & side) != 0,
            5 => IsWater(tile) && (tile < 0x60 || (rules.ShoreSides[tile - 0x60] & side) != 0),
            6 => tile < 3,
            7 => tile == swamp,
            8 => tile == grass,
            9 => tile == 1,
            10 => tile == 7,
            _ => false
        };
    }
}
