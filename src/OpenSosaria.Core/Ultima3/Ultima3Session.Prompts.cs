namespace OpenSosaria.Core;

/// <summary>What a waiting routine can use. The routine refuses other keys itself; this only tells a host what to offer.</summary>
public enum Ultima3Input
{
    /// <summary>One of <see cref="Ultima3Session.ChoiceKeys"/>, an arrow or Space.</summary>
    Command,
    /// <summary>An arrow or Escape.</summary>
    Direction,
    /// <summary>One of <see cref="Ultima3Session.ChoiceKeys"/>.</summary>
    Choice,
    /// <summary>Enter to accept the choice shown, or an erasing key.</summary>
    Confirm,
    /// <summary>Enter for the next line of a list, or Escape.</summary>
    More,
    Text,
    Number,
    AnyKey
}

/// <summary>What the prompts tell a host.</summary>
public sealed partial class Ultima3Session
{
    private const string EveryCommand = "ABCDEFGHIJKLMNOPQRSTUVWXYZ", DungeonCommands = "CDGHIJKMNOPRVWYZ", CombatCommands = "ACNRVZ";
    private const string EscapeLetter = "\u001b";
    private Ultima3Input asked;
    private string askedKeys = "";

    /// <summary>The kind of key that would be of use now.</summary>
    public Ultima3Input Expects => Waiting switch
    {
        Ultima3Wait.Command => Ultima3Input.Command,
        Ultima3Wait.Key => asked,
        _ => Ultima3Input.AnyKey
    };

    /// <summary>The letters and digits of a command or a choice, with the escape character where Escape leaves it.</summary>
    public string ChoiceKeys => Expects switch
    {
        Ultima3Input.Command => Place switch
        {
            Ultima3Place.Combat => CombatCommands,
            Ultima3Place.Dungeon => DungeonCommands,
            _ => EveryCommand
        },
        Ultima3Input.Choice => askedKeys,
        _ => ""
    };

    private Task<ushort> ReadKey(Ultima3Input input, string keys = "", bool showsPointer = true)
    {
        (asked, askedKeys) = (input, keys);
        return ReadKey(showsPointer: showsPointer);
    }
}
