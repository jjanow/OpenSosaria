namespace OpenSosaria.Core;

/// <summary>What a host needs besides the waits.</summary>
public sealed partial class Ultima4Session
{
    /// <summary>Whether a party was formed. Without one the program sends the player back to the title.</summary>
    public bool HasParty => Party.Size > 0;

    /// <summary>Goes on with the saved game (AVATAR.EXE, after its first picture).</summary>
    public void Play() => Start(RunWorld);

    /// <summary>
    /// Like <see cref="Tick"/>. True when that ended the wait: a delay was over, or a turn passed by itself. What the session
    /// waits for now is then something new, even if it looks the same.
    /// </summary>
    public bool TickEndsWait(double seconds)
    {
        var before = pendingKey;
        Tick(seconds);
        return pendingKey != before;
    }

    /// <summary>A page or a map is shown, and the program only looks at the keyboard.</summary>
    public bool IsQuiet => waitsQuietly;
}
