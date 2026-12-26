namespace OpenSosaria.Core;

/// <summary>
/// The cells that the player has seen, each as it was seen last. A game reports what its own view has just shown; people, creatures, secret doors and
/// traps are left out by the game's own rules, so nothing can be read from the map that the view did not show. See docs/automap.md.
/// </summary>
/// <param name="game">The game's name, which stands in the file.</param>
/// <param name="store">Where the record is kept, or null to keep it for the session only.</param>
public sealed class Automap(string game, IAutomapStore? store = null)
{
    /// <summary>The cells of a place, row by row: 0 for unseen, or what was seen and one.</summary>
    private readonly Dictionary<string, AutomapSheet> sheets = new(StringComparer.Ordinal);

    /// <summary>Where the party is, or null in a scene without a map.</summary>
    public AutomapPosition? Position { get; private set; }
    public bool IsEmpty => sheets.Count == 0;

    /// <summary>What was seen of a cell, or null for one that was not.</summary>
    public int? this[AutomapPlace place, int x, int y] =>
        place.Contains(x, y) && Find(place) is { } sheet && sheet.Cells[y * place.Width + x] is > 0 and var value ? value - 1 : null;

    /// <summary>The party is here.</summary>
    public void Arrive(AutomapPlace place, int x, int y, int? facing = null) => Position = new(place, x, y, facing);
    /// <summary>The game shows a scene that has no map.</summary>
    public void LeaveMap() => Position = null;

    /// <summary>The view showed a cell. Cells beyond the edge are passed over.</summary>
    public void SeeTile(AutomapPlace place, int x, int y, int value)
    {
        if (place.Contains(x, y))
            Sheet(place).Cells[y * place.Width + x] = (ushort)(value + 1);
    }

    /// <summary>
    /// The corridor view showed a dungeon's cell with what is in it. A fountain that was found stays, as not every game shows it from afar.
    /// </summary>
    public void See(AutomapPlace place, int x, int y, AutomapCell cell)
    {
        if ((cell & AutomapCell.Floor) != 0 && this[place, x, y] is { } known)
            cell |= (AutomapCell)known & AutomapCell.Fountain;
        SeeTile(place, x, y, (int)cell);
    }

    /// <summary>
    /// The view showed only that a dungeon's cell is open, or the party stands there in the dark. What was seen in it before is still known.
    /// </summary>
    public void Glimpse(AutomapPlace place, int x, int y)
    {
        const AutomapCell solid = AutomapCell.Wall | AutomapCell.Door;
        if (this[place, x, y] is not { } known || ((AutomapCell)known & solid) != 0)
            See(place, x, y, AutomapCell.Floor);
    }

    /// <summary>The party stands on a cell without seeing it. Only that the cell is there becomes known.</summary>
    public void Stand(AutomapPlace place, int x, int y)
    {
        if (this[place, x, y] is null)
            See(place, x, y, AutomapCell.Floor);
    }

    /// <summary>Forgets everything, for a new character.</summary>
    public void Clear()
    {
        sheets.Clear();
        Position = null;
    }

    /// <summary>
    /// Takes up what belongs to a saved game. The map is empty when nothing was kept, or it cannot be read, or it was kept for other people or for
    /// a later moment than the saved game's.
    /// </summary>
    /// <param name="slot">Which of several saved games in the folder.</param>
    /// <param name="owners">Whose game it is: one of them who was there when the map was kept is enough.</param>
    /// <param name="turns">How far the game is, by a count of its own that only grows, or 0 if it has none.</param>
    public void Load(string slot, IReadOnlyCollection<string> owners, long turns = 0)
    {
        Clear();
        IsRunning = true;
        if (AutomapFile.Read(game, store?.Read()).GetValueOrDefault(slot) is not { } record || record.Turns > turns || !record.Owners.Intersect(owners).Any())
            return;
        foreach (var (id, sheet) in record.Sheets)
            sheets.Add(id, sheet);
    }

    /// <summary>Keeps the map beside the saved game, just after that was written. What other slots of the folder hold stays.</summary>
    public void Save(string slot, IReadOnlyCollection<string> owners, long turns = 0)
    {
        if (IsRunning)
            Keep(slot, owners, turns);
    }

    private void Keep(string slot, IReadOnlyCollection<string> owners, long turns)
    {
        store?.Write(Pack(slot, owners, turns));
    }

    private byte[] Pack(string slot, IReadOnlyCollection<string> owners, long turns)
    {
        var records = AutomapFile.Read(game, store?.Read());
        records[slot] = new([.. owners], turns, sheets);
        return AutomapFile.Write(game, records);
    }

    /// <summary>What <see cref="Save"/> would keep now, for a copy of the saved game. Nothing is written. Null without a running game.</summary>
    public byte[]? Copy(string slot, IReadOnlyCollection<string> owners, long turns = 0) =>
        IsRunning ? Pack(slot, owners, turns) : null;

    /// <summary>Begins the map of a new character and keeps it, empty as it is.</summary>
    public void Begin(string slot, IReadOnlyCollection<string> owners)
    {
        Clear();
        Keep(slot, owners, turns: 0);
    }

    /// <summary>Whether a saved game has been taken up. A title that shows the world on its own has none.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>The game has ended or begins anew, and its title has no map.</summary>
    public void Close()
    {
        Clear();
        IsRunning = false;
    }

    /// <summary>The whole record, for whoever keeps it in another way.</summary>
    public byte[] ToFile(IReadOnlyCollection<string> owners, long turns = 0) =>
        AutomapFile.Write(game, new() { [""] = new([.. owners], turns, sheets) });

    /// <summary>Takes up a record from <see cref="ToFile"/>. One that cannot be read, or is of other owners, gives an empty map.</summary>
    public void FromFile(byte[]? file, IReadOnlyCollection<string> owners, long turns = 0)
    {
        var kept = new Automap(game, new Memory(file));
        kept.Load("", owners, turns);
        Clear();
        IsRunning = true;
        foreach (var (id, sheet) in kept.sheets)
            sheets.Add(id, sheet);
    }

    private sealed class Memory(byte[]? file) : IAutomapStore
    {
        public byte[]? Read() => file;
        public void Write(byte[] content) { }
    }

    private AutomapSheet? Find(AutomapPlace place) =>
        sheets.TryGetValue(place.Id, out var sheet) && (sheet.Width, sheet.Height) == (place.Width, place.Height) ? sheet : null;

    private AutomapSheet Sheet(AutomapPlace place) =>
        Find(place) ?? (sheets[place.Id] = new(place.Width, place.Height, new ushort[place.Width * place.Height]));
}

/// <summary>Where a map is kept. Neither method may fail: a map that cannot be read or written never stops a game.</summary>
public interface IAutomapStore
{
    byte[]? Read();
    /// <summary>Replaces what is there whole, or leaves it.</summary>
    void Write(byte[] content);
}

internal sealed record AutomapSheet(int Width, int Height, ushort[] Cells);
internal sealed record AutomapRecord(string[] Owners, long Turns, IReadOnlyDictionary<string, AutomapSheet> Sheets);
