namespace OpenSosaria.Client;

/// <summary>
/// The button of the strip that a gamepad's button presses. It stays while the same buttons are offered, so that a word can be spelled
/// from letter to letter, and when the game asks for a command again it is back on the last one.
/// </summary>
internal sealed class StripMarker
{
    private (string Label, ushort? Key)[] offered = [];
    private bool forCommand;
    private ushort? command;

    internal int Index { get; private set; }

    /// <summary>The buttons shown now. Those that type no key, as the options, are no commands.</summary>
    /// <param name="first">Where the marker begins at other prompts.</param>
    internal void Offer(IReadOnlyList<(string Label, ushort? Key)> buttons, bool isCommand, int first = 0)
    {
        if (isCommand == forCommand && (buttons.Select(Name).SequenceEqual(offered.Select(Name)) || AreOptions(buttons) && AreOptions(offered) &&
            buttons.Count == offered.Length))
        {
            // The label of an option holds its value, which changes when it is pressed.
            // Capitals and small letters are the same buttons with other keys.
            offered = [.. buttons];
            return;
        }
        if (forCommand && Index < offered.Length && offered[Index].Key is { } key)
            command = key;
        (offered, forCommand, Index) = ([.. buttons], isCommand, first);
        if (isCommand && command is { } last && Array.FindIndex(offered, button => button.Key == last) is >= 0 and var place)
            Index = place;
    }

    internal void Move(int by)
    {
        if (offered.Length > 0)
            Index = (Index + by + offered.Length) % offered.Length;
    }

    internal void MoveTo(int index) => Index = index;

    /// <summary>For a game that starts again.</summary>
    internal void Forget() => (offered, forCommand, command, Index) = ([], false, null, 0);

    private static bool AreOptions(IReadOnlyList<(string Label, ushort? Key)> buttons) => buttons.All(button => button.Key is null);

    private static string Name((string Label, ushort? Key) button) => button.Label.ToUpperInvariant();
}
