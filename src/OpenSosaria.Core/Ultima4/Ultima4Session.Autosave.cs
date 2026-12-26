namespace OpenSosaria.Core;

/// <summary>A copy of the saved game for a host, besides the player's own.</summary>
public sealed partial class Ultima4Session
{
    private bool IsInDungeon => Party.Location is >= Ultima4Places.FirstDungeon and <= Ultima4Places.LastDungeon;

    /// <summary>Whether the command to quit would save now: at the prompt in Britannia or in a dungeon's corridors.</summary>
    public bool CanSaveCopy => Waiting == Ultima4Wait.Command && !HasEnded &&
        (Scene == Ultima4Scene.Outdoors && Party.Location == 0 || Scene == Ultima4Scene.Dungeon && IsInDungeon);

    /// <summary>Writes what the command to quit writes, and changes nothing in the game.</summary>
    public void SaveCopy(IUltima4Files target)
    {
        if (!CanSaveCopy)
            throw new InvalidOperationException("The game cannot be saved now.");
        target.Write(PartyFile, Party.ToFile());
        target.Write(ObjectsFile, Objects.ToFile());
        if (IsInDungeon)
            target.Write(SavedDungeonFile, Cells.AsSpan(0, DungeonLength));
    }
}
