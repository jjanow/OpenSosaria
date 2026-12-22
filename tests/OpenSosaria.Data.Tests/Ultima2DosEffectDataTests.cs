using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Data.Tests;

/// <summary>The lines of the Sierra DOS effects are optional: earlier modules do not hold them.</summary>
public sealed class Ultima2DosEffectDataTests
{
    [Fact]
    public void AModuleWithoutEventLinesIsValidAndPrintsNone()
    {
        var text = Text();
        text.Validate();
        Assert.False(text.HasEventText);
        Assert.All(Enum.GetValues<Ultima2EventMessage>(), message => Assert.Null(text.Message(message)));
    }

    [Fact]
    public void EveryEventLineIsReadOrNone()
    {
        var text = Text();
        foreach (var message in Enum.GetValues<Ultima2EventMessage>())
            text.Lines[message.ToString()] = $"<{message}>";
        text.Validate();
        Assert.True(text.HasEventText);
        Assert.Equal("<Theft>", text.Message(Ultima2EventMessage.Theft));
        text.Lines.Remove(nameof(Ultima2EventMessage.Theft));
        Assert.Throws<InvalidDataException>(text.Validate);
    }

    private static Ultima2DosSharedText Text()
    {
        static Dictionary<string, string> Filled(params string[] keys) => keys.ToDictionary(key => key, key => key);
        static string[] Labels(int count) => [.. Enumerable.Range(0, count).Select(index => $"Label {index}")];
        return new(Filled(Enum.GetNames<Ultima2SharedMessage>()),
            Filled("Level", "Male", "Female", "Weapon", "Armour", "Spell", "Torches", "Keys", "Tools", "Weapons", "Armours",
                "Spells", "Items", "Plural", "Separator"),
            Filled("Title", "Title1", "Title2", "Title3", "Copyright", "Publisher", "Type", "Demo", "Play", "Create", "Choice",
                "Generation", "Points", "Demo1a", "Demo1b", "Demo2a", "Demo2b", "Demo3a", "Demo3b", "Demo4a", "Demo4b",
                "Demo5a", "Demo5b", "Demo6a", "Demo6b"),
            Labels(10), Labels(7), Labels(10), Labels(16), Labels(6), Labels(4), Labels(4));
    }
}
