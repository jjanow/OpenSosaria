using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>The keys worth offering at each prompt of Ultima IV, so that no screen needs a keyboard.</summary>
internal static class Ultima4Choices
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyz", Digits = "0123456789";
    private static readonly Ultima3Choice enter = new("enter", Ultima3Keys.Enter, true),
        erase = new("erase", Ultima3Keys.Backspace, true), space = new("space", Ultima3Keys.Space, true),
        escape = new("escape", Ultima3Keys.Escape, true);
    private static readonly Ultima3Choice[] arrows =
        [new("north", Ultima3Keys.Up, true), new("south", Ultima3Keys.Down, true), new("east", Ultima3Keys.Right, true),
            new("west", Ultima3Keys.Left, true)];

    /// <summary>True where the D-pad and a click in the view give directions rather than choose a button.</summary>
    internal static bool TakesDirections(Ultima4Session session) => session.Expects is Ultima4Input.Command or Ultima4Input.Direction;

    /// <summary>True where the button for capitals is worth having.</summary>
    internal static bool TakesText(Ultima4Host host) => host.Failure is null &&
        (host.Title?.Expects == Ultima4TitleInput.Name || host.Session is { Expects: Ultima4Input.Text });

    internal static Ultima3Choice[] For(Ultima4Host host, bool capitals) => host switch
    {
        { Failure: not null } => [],
        { Title: { } title } => For(title.Expects, capitals),
        { Session: { } session } => For(session, capitals),
        _ => []
    };

    internal static Ultima3Choice[] For(Ultima4TitleInput input, bool capitals) => input switch
    {
        Ultima4TitleInput.Menu => [.. Characters("rij")],
        Ultima4TitleInput.Name => Writing(capitals),
        Ultima4TitleInput.Sex => [.. Characters("mf")],
        Ultima4TitleInput.Answer => [.. Characters("ab")],
        _ => [space]
    };

    private static Ultima3Choice[] For(Ultima4Session session, bool capitals) =>
        For(session.Waiting, session.Expects, session.ChoiceKeys, session.DelayEndsOnKey, capitals);

    internal static Ultima3Choice[] For(Ultima4Wait wait, Ultima4Input input, string keys, bool endsDelay, bool capitals) => wait switch
    {
        Ultima4Wait.None => [],
        // A key ends only some delays, and does nothing in the others.
        Ultima4Wait.Delay => endsDelay ? [space] : [],
        Ultima4Wait.AnyKey => [space],
        _ => input switch
        {
            Ultima4Input.Command => [.. Characters(keys.ToLowerInvariant()), .. arrows, space],
            Ultima4Input.Direction => [.. arrows, escape],
            Ultima4Input.Choice or Ultima4Input.YesNo => [.. Characters(keys.ToLowerInvariant()), enter, escape],
            Ultima4Input.Text => Writing(capitals),
            Ultima4Input.Number => [.. Characters(Digits), erase, enter],
            _ => [space]
        }
    };

    private static Ultima3Choice[] Writing(bool capitals) =>
        [.. Characters(capitals ? Letters.ToUpperInvariant() : Letters), .. Characters(Digits), space, erase, enter];

    private static IEnumerable<Ultima3Choice> Characters(string characters)
    {
        foreach (var character in characters)
            yield return new(character.ToString(), Ultima3Keys.ForCharacter(character) ??
                throw new InvalidDataException($"No key types the choice U+{(int)character:X4}."));
    }
}
