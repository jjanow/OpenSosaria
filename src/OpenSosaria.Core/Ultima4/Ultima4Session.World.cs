namespace OpenSosaria.Core;

/// <summary>What several commands of the world share. See docs/re/ultima4/turns.md.</summary>
public sealed partial class Ultima4Session
{
    private const byte HornAura = 1;
    private const int MaximumGold = 9999, MaximumStock = 99;
    private const string OutdoorObjectsFile = "OUTMONST.SAV", ObjectsFile = "MONSTERS.SAV", PartyFile = "PARTY.SAV",
        SavedDungeonFile = "DNGMAP.SAV";

    /// <summary>The program's sounds that the world uses.</summary>
    private static class Cue
    {
        internal const byte Step = 0, Shot = 3, Flash = 7, Evaded = 8, Magic = 9, Rising = 10, Whirlpool = 11, Twister = 12;
    }

    /// <summary>The horses gallop: a step on foot or horseback is taken twice (95c6).</summary>
    private bool gallops;

    /// <summary>
    /// A replay answers here for the routines of the battle rules, which have replays of their own. It returns what to
    /// report instead of running the routine, or null to run it.
    /// </summary>
    internal Func<string, int, Ultima4Event?>? StandIn { get; init; }

    private Task HandOver(string routine, int argument, Func<Task> run)
    {
        if (StandIn?.Invoke(routine, argument) is not { } instead)
            return run();
        Report(instead);
        return Task.CompletedTask;
    }

    /// <summary>Adds an event of a replay.</summary>
    internal void Mark(Ultima4Event value) => Report(value);

    /// <summary>Loads cells for a replay that leaves the dungeon's own rules out.</summary>
    internal void LoadCells(string file, int length) => files.Read(file).AsSpan(0, length).CopyTo(Cells);

    /// <summary>Runs one routine of a dungeon by the name the replay script gives it.</summary>
    internal Task RunInDungeon(string command)
    {
        Under = DungeonCell(Party.X, Party.Y);
        return command switch
        {
            "north" => GoNorth(),
            "south" => GoSouth(),
            "east" => GoEast(),
            "west" => GoWest(),
            "klimb" => Klimb(),
            "descend" => Descend(),
            "chest" => GetChest(),
            "ignite" => Ignite(),
            "peer" => Peer(),
            "quit" => Quit(),
            _ => throw new ArgumentException($"Unknown command '{command}'.", nameof(command))
        };
    }

    private Task MeetInFight(int index) => HandOver("fight", index, () => Fight(index));

    /// <summary>Thrown when the turns begin again from the top, wherever the rules were: the party was revived.</summary>
    internal sealed class TurnsRestart : Exception;

    private Task Say(string name) => Print(text[name]);

    // The short answers that empty the keyboard, routines 1188 to 11cc and 29de.
    private Task RefuseWhat() => Decline("what");
    private Task RefuseCannot() => Decline("cannot");
    private Task RefuseNotHere() => Decline("not-here");
    private Task RefuseDisabled() => Decline("disabled");
    private Task RefuseOnlyOnFoot() => Decline("only-on-foot");
    private Task RefuseDriftOnly() => Decline("drift-only");

    private async Task Decline(string name)
    {
        await Say(name);
        Drain();
    }

    /// <summary>A line across the top of the party window (routine 4649).</summary>
    private void DrawPartyBorder()
    {
        const char line = '\r';
        var (row, column) = (Row, Column);
        for (Row = 0, Column = WindowColumn; Column < LastColumn; Column++)
            PutRaw(line);
        (Row, Column) = (row, column);
    }

    /// <summary>A character as it is at the cursor, which stays (routine 22c0).</summary>
    private void PutRaw(char character) => Report(new Ultima4TextEvent(Row, Column, character.ToString()));

    private void ClearParty() => Report(new Ultima4ClearPartyEvent());
    private void InvertView() => Report(new Ultima4InvertViewEvent());

    /// <summary>The gold in the status line (routine 0e0e).</summary>
    private void ShowGold()
    {
        var (row, column) = (Row, Column);
        (Row, Column) = (10, 35);
        PutNumber(Party.Gold, 4);
        (Row, Column) = (row, column);
    }

    /// <summary>Waits a while or until a key, which is then taken (routine e1fc).</summary>
    private async Task PauseForKey(int seconds = 10)
    {
        Drain();
        if (await Delay(seconds, anyKeyEnds: true) == IdleKey)
            Drain();
        else
        {
            Look();
            await ReadKey(Ultima4Input.AnyKey, wait: Ultima4Wait.AnyKey);
        }
    }

    /// <summary>Empties the keyboard and waits for a key.</summary>
    private Task WaitForKey()
    {
        Drain();
        return ReadKey(Ultima4Input.AnyKey, wait: Ultima4Wait.AnyKey);
    }

    /// <summary>A typed number of up to a number of digits, or -1 for an empty line (routine 169c).</summary>
    private async Task<int> ReadNumber(int digits)
    {
        var typed = await ReadLine(digits, Ultima4Input.Number);
        NewLine();
        if (typed.Length == 0)
            return -1;
        var at = typed[0] is '-' or '+' ? 1 : 0;
        var value = 0;
        for (; at < typed.Length && char.IsAsciiDigit(typed[at]); at++)
            value = value * 10 + typed[at] - '0';
        return typed[0] == '-' ? -value : value;
    }

    /// <summary>Whether two words are the same in their first letters, whatever their case (routine ec39).</summary>
    private static bool SameWord(string first, string second, int length) =>
        string.Equals(first[..Math.Min(first.Length, length)], second[..Math.Min(second.Length, length)],
            StringComparison.OrdinalIgnoreCase);

    /// <summary>The place of a word in a list of texts, looked for from the last to the first. -1 for none.</summary>
    private int FindWord(string word, string list, int count, int length)
    {
        while (--count >= 0 && !SameWord(word, text[list, count], length)) { }
        return count;
    }

    private void Shake() => Report(new Ultima4ShakeEvent());

    /// <summary>
    /// A hit on everyone (routine 1584). A ship takes it on its hull and may sink. Ashore each character is hit half of
    /// the time, and in a fight only those still in it.
    /// </summary>
    private async Task DamageParty()
    {
        const int hullLoss = 10, leastHarm = 10, harmSpread = 15;
        InvertEveryone();
        Sound(HarmCue);
        Shake();
        InvertEveryone();
        if (Scene < Ultima4Scene.Combat && IsSailing)
        {
            // The program lets a ship sail on with a hull of 0.
            if (Party.Hull < hullLoss || !PlaysAsProgram && Party.Hull == hullLoss)
            {
                Party.Hull = 0;
                InvertEveryone();
                ShowParty();
                await Say("ship-sinks");
                await Die();
            }
            Party.Hull -= hullLoss;
        }
        else
            for (var i = Party.Size - 1; i >= 0; i--)
                if ((Random.Next() & 1) != 0 && Party.Members[i].IsAlive)
                {
                    var amount = Random.Next() % harmSpread + leastHarm;
                    if (Scene < Ultima4Scene.Combat || Battlefield.MemberTile[i] != 0)
                        Harm(i, amount);
                }
        ShowParty();
    }

    private void InvertEveryone()
    {
        for (var i = Party.Size - 1; i >= 0; i--)
            InvertMember(i);
    }

    /// <summary>Turns a character's line over and back with a sound (routine 09d9).</summary>
    private void FlashHurt(int member)
    {
        InvertMember(member);
        Sound(Cue.Flash);
        InvertMember(member);
    }

    private void PutOffObject(int index) => (Objects.Shown[index], Objects.Tile[index]) = (0, 0);

    /// <summary>
    /// Creatures that do no evil, and all people: hitting them first is a sin (routine 0afe).
    /// </summary>
    private static bool IsInnocent(byte tile) => tile is < 0x80 or 0x8A or 0x90 or 0x94 or 0x98 or 0xB4 or 0xCC;

    private byte CellAt(int x, int y) => Cells[y * MapSize + x];

    /// <summary>The name of a person, creature or craft by its tile (routine 1513).</summary>
    private string NameOf(byte tile) => tile switch
    {
        Ultima4WorldTiles.Asleep => text["name-asleep"],
        < 0x20 or (>= 0x30 and < 0x50) or (>= 0x60 and < 0x80) => text["name-other"],
        < 0x80 => text["name-person", (tile & 0x1E) / 2],
        < 0x90 => text["name-sea-creature", (tile - 0x80) / 2],
        _ => text["name-creature", (tile - 0x90) / 4]
    };
}

/// <summary>Tiles that rules compare with.</summary>
internal static class Ultima4WorldTiles
{
    internal const byte Water = 1, Shallows = 2, Marsh = 3, Grass = 4, Dungeon = 9, Towne = 0x0A, Castle = 0x0B, Village = 0x0C,
        CastleGate = 0x0E, ShipWest = 0x10, ShipNorth = 0x11, ShipEast = 0x12, ShipSouth = 0x13, HorseWest = 0x14, HorseEast = 0x15,
        FirstNotShip = 0x14, FirstNotHorse = 0x16, BridgeWithTroll = 0x17, LadderUp = 0x1B, LadderDown = 0x1C, Ruin = 0x1D, Shrine = 0x1E,
        Asleep = 0x38, LockedDoor = 0x3A, Door = 0x3B, Chest = 0x3C, OpenDoor = 0x3E, OpenGate = 0x43, EnergyField = 0x45, Fire = 0x46, Lava = 0x4C,
        Shot = 0x4D, Hit = 0x4F, Guard = 0x50, Merchant = 0x52, Beggar = 0x58, LordBritish = 0x5E, FirstLetter = 0x60, LastLetter = 0x7E,
        PirateShip = 0x80, FirstCreature = 0x80, SeaSerpent = 0x88, Whirlpool = 0x8C, Twister = 0x8E, Bat = 0x94, Ghost = 0x9C,
        Insects = 0xB4, Rogue = 0xC8, LavaLizard = 0xE8, Zorn = 0xEC, Daemon = 0xF0, Hydra = 0xF4, Dragon = 0xF8, Balron = 0xFC;
}

/// <summary>The bits of <see cref="Ultima4Party.Items"/> (9316).</summary>
internal static class Ultima4Items
{
    internal const ushort Skull = 1, SkullDestroyed = 2, Candle = 4, Book = 8, Bell = 0x10, CourageKey = 0x20, LoveKey = 0x40, TruthKey = 0x80,
        Horn = 0x100, Wheel = 0x200, CandleUsed = 0x400, BookUsed = 0x800, BellUsed = 0x1000,
        AllKeys = CourageKey | LoveKey | TruthKey, AbyssItems = Candle | Book | Bell, AbyssOpen = CandleUsed | BookUsed | BellUsed;
}
