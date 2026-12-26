namespace OpenSosaria.Core;

/// <summary>A copy of the saved game for a host, besides the player's own.</summary>
public sealed partial class Ultima3Session
{
    /// <summary>Whether the command to quit would save now: at the prompt on the surface.</summary>
    public bool CanSaveCopy => Waiting == Ultima3Wait.Command && Place == Ultima3Place.Sosaria && !Ended;

    /// <summary>Writes what the command to quit writes, and changes nothing in the game.</summary>
    public void SaveCopy(IUltima3Files target)
    {
        if (!CanSaveCopy)
            throw new InvalidOperationException("The game cannot be saved now.");
        target.Write(SosariaFile, map.ToFile());
        target.Write(PartyFile, new Ultima3Party(Party.ToFile()) { SosariaX = X, SosariaY = Y }.ToFile());
    }
}
