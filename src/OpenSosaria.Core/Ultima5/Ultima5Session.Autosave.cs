namespace OpenSosaria.Core;

/// <summary>A copy of the saved game for a host, besides the player's own.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Whether the command to quit would save now: at the prompt anywhere but in a fight.</summary>
    public bool CanSaveCopy => Waiting is Ultima5Wait.Key or Ultima5Wait.StillKey && Expects == Ultima5Input.Command && !State.IsInFight && !HasEnded;

    /// <summary>Writes what the command to quit writes, and changes nothing in the game.</summary>
    public void SaveCopy(IUltima5Files target)
    {
        const int worldObjects = 0x100;
        if (!CanSaveCopy)
            throw new InvalidOperationException("The game cannot be saved now.");
        byte[] away = [.. State.Away];
        files.Read(BritanniaObjectsFile).AsSpan(0, worldObjects).CopyTo(away);
        files.Read(UnderworldObjectsFile).AsSpan(0, worldObjects).CopyTo(away.AsSpan(worldObjects));
        target.Write(SavedGameFile, State.Save);
        target.Write(SavedObjectsFile, away);
    }
}
