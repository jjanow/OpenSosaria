using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>What can be answered now, for whoever plays with a mouse or a gamepad.</summary>
internal static class Ultima5Choices
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyz", Digits = "0123456789", Commands = "abcefghijklmnopqrstuvxyz";
    private static readonly Ultima3Choice enter = new("enter", Ultima5Keys.Enter, true), erase = new("erase", Ultima5Keys.Backspace, true),
        space = new("space", Ultima5Keys.Space, true), escape = new("escape", Ultima5Keys.Escape, true);
    private static readonly Ultima3Choice[] arrows =
        [new("north", Ultima5Keys.Up, true), new("south", Ultima5Keys.Down, true), new("east", Ultima5Keys.Right, true),
            new("west", Ultima5Keys.Left, true)];
    /// <summary>In a dungeon's corridor the arrows step and turn, and directions are those of the view.</summary>
    private static readonly Ultima3Choice[] steps =
        [new("forward", Ultima5Keys.Up, true), new("back", Ultima5Keys.Down, true), new("left", Ultima5Keys.Left, true), new("right", Ultima5Keys.Right, true)];
    private static readonly Ultima3Choice[] sides = [.. steps[..2], new("to-left", Ultima5Keys.Left, true), new("to-right", Ultima5Keys.Right, true)];
    private static readonly Ultima3Choice[] lines =
        [new("up", Ultima5Keys.Up, true), new("down", Ultima5Keys.Down, true), new("page-up", Ultima5Keys.PageUp, true),
            new("page-down", Ultima5Keys.PageDown, true)];

    internal static bool TakesDirections(Ultima5Session session) => session is { Waiting: not Ultima5Wait.None,
        Expects: Ultima5Input.Command or Ultima5Input.Direction or Ultima5Input.Aim };

    /// <summary>Whether a gamepad's cross gives the game's arrows: also in lists and among the party's members, where they move the mark.</summary>
    internal static bool TakesArrows(Ultima5Session session) => TakesDirections(session) ||
        session is { Waiting: not Ultima5Wait.None, Expects: Ultima5Input.List or Ultima5Input.Member };

    /// <summary>What a gamepad's button gives while the cross moves a mark. In the statistics nothing is marked, and it closes them.</summary>
    internal static ushort? FirstKey(Ultima5Input input, string keys) => input switch
    {
        Ultima5Input.List when HasPages(keys) => Ultima5Keys.Space,
        Ultima5Input.List or Ultima5Input.Member or Ultima5Input.Aim => Ultima5Keys.Enter,
        _ => null
    };

    private static bool HasPages(string keys) => keys.Contains((char)Ultima5Keys.Right, StringComparison.Ordinal);

    internal static bool TakesText(Ultima5Session session) => session is { Waiting: not Ultima5Wait.None, Expects: Ultima5Input.Text };

    internal static Ultima3Choice[] For(Ultima5Session session, bool capitals) => session.IsHeldForEver ? [] :
        For(session.Waiting, session.Expects, session.ChoiceKeys, session.State.PartyCount, capitals,
            session.State is { IsInDungeon: true, IsInFight: false });

    internal static Ultima3Choice[] For(Ultima5Wait wait, Ultima5Input input, string keys, int members, bool capitals, bool inCorridor = false) => wait switch
    {
        Ultima5Wait.None => [],
        Ultima5Wait.Look => [space],
        _ => input switch
        {
            Ultima5Input.Command => [.. Characters(keys.Length > 0 ? keys.ToLowerInvariant() : Commands), .. inCorridor ? steps : arrows, space, escape,
                .. Characters(Digits[..(members + 1)])],
            Ultima5Input.Direction => [.. inCorridor ? sides : arrows, space],
            Ultima5Input.Aim => [.. arrows, enter, escape],
            Ultima5Input.Choice => [.. Asked(keys)],
            Ultima5Input.YesNo => [.. Asked(keys.Length > 0 ? keys : "yn")],
            Ultima5Input.Text => [.. Characters(capitals ? Letters.ToUpperInvariant() : Letters), .. Characters(Digits), space, erase, enter, escape],
            Ultima5Input.Number => [.. Characters(Digits), erase, enter, escape],
            Ultima5Input.Member => [.. Characters(Digits[1..(members + 1)]), .. lines[..2], enter, escape],
            Ultima5Input.List when HasPages(keys) => [.. Asked(keys), .. lines, space, escape],
            Ultima5Input.List => [.. Asked(keys), .. lines, enter, space, escape],
            _ => [space]
        }
    };

    private static IEnumerable<Ultima3Choice> Characters(string characters) =>
        characters.Select(character => new Ultima3Choice(character.ToString(), character));

    /// <summary>The keys that the session asks for, which are letters, digits, Space, Escape and arrows.</summary>
    private static IEnumerable<Ultima3Choice> Asked(string keys) => keys.Select(key => key switch
    {
        ' ' => space,
        (char)Ultima5Keys.Escape => escape,
        (char)Ultima5Keys.Left => sides[2],
        (char)Ultima5Keys.Right => sides[3],
        _ => new Ultima3Choice(char.ToLowerInvariant(key).ToString(), char.ToLowerInvariant(key))
    });
}
