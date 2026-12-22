using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>A key offered to the mouse and the gamepad. The label is a character, or a name to translate.</summary>
internal readonly record struct Ultima3Choice(string Label, ushort Key, bool IsNamed = false);

/// <summary>The keys worth offering at each prompt, so that no screen needs a keyboard.</summary>
internal static class Ultima3Choices
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyz", Digits = "0123456789";
    private static readonly Ultima3Choice enter = new("enter", Ultima3Keys.Enter, true),
        erase = new("erase", Ultima3Keys.Backspace, true), space = new("space", Ultima3Keys.Space, true),
        escape = new("escape", Ultima3Keys.Escape, true);
    private static readonly Ultima3Choice[] arrows =
        [new("north", Ultima3Keys.Up, true), new("south", Ultima3Keys.Down, true), new("east", Ultima3Keys.Right, true),
            new("west", Ultima3Keys.Left, true)];

    /// <summary>True where the D-pad and a click in the view give directions rather than choose a button.</summary>
    internal static bool TakesDirections(Ultima3Session session) => session.Expects is Ultima3Input.Command or Ultima3Input.Direction;

    internal static Ultima3Choice[] For(Ultima3Startup startup, bool capitals) => startup.Expects switch
    {
        Ultima3StartupInput.Choice => [.. Characters(startup.ChoiceKeys.ToLowerInvariant())],
        Ultima3StartupInput.Confirm => [enter, erase],
        Ultima3StartupInput.Text => Writing(capitals),
        Ultima3StartupInput.Number => Counting(),
        _ => [space]
    };

    internal static Ultima3Choice[] For(Ultima3Session session, bool capitals) => session.Expects switch
    {
        _ when session.Waiting == Ultima3Wait.None => [],
        Ultima3Input.Command => [.. Characters(session.ChoiceKeys.ToLowerInvariant()), .. arrows, space],
        Ultima3Input.Direction => [.. arrows, escape],
        Ultima3Input.Choice => [.. Characters(session.ChoiceKeys.ToLowerInvariant())],
        Ultima3Input.Confirm => [enter, erase],
        Ultima3Input.More => [enter, escape],
        Ultima3Input.Text => Writing(capitals),
        Ultima3Input.Number => Counting(),
        _ => [space]
    };

    private static Ultima3Choice[] Writing(bool capitals) =>
        [.. Characters(capitals ? Letters.ToUpperInvariant() : Letters), .. Characters(Digits), space, erase, enter];

    private static Ultima3Choice[] Counting() => [.. Characters(Digits), erase, enter];

    private static IEnumerable<Ultima3Choice> Characters(string characters)
    {
        foreach (var character in characters)
            yield return character switch
            {
                '\x1b' => escape,
                ' ' => space,
                '\r' => enter,
                _ => new(character.ToString(), Ultima3Keys.ForCharacter(character) ??
                    throw new InvalidDataException($"No key types the choice U+{(int)character:X4}."))
            };
    }
}
