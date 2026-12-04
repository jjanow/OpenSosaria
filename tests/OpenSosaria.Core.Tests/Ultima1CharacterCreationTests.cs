namespace OpenSosaria.Core.Tests;

public sealed class Ultima1CharacterCreationTests
{
    [Fact]
    public void AllocatesStaminaAndWrapsSelectionBeforeRequiringTheFullPoolToBeSpent()
    {
        var creation = new Ultima1CharacterCreation();
        Press(creation, ConsoleKey.UpArrow);
        Assert.Equal(Ultima1Attribute.Intelligence, creation.SelectedAttribute);
        Press(creation, ConsoleKey.DownArrow);
        Assert.Equal(Ultima1Attribute.Strength, creation.SelectedAttribute);
        Press(creation, ConsoleKey.DownArrow);
        Press(creation, ConsoleKey.DownArrow);
        Press(creation, ConsoleKey.LeftArrow);
        Assert.Equal(30, creation.PointsRemaining);
        Press(creation, ConsoleKey.RightArrow);
        Assert.Equal(11, creation.Attributes[(int)Ultima1Attribute.Stamina]);
        Assert.Equal(29, creation.PointsRemaining);
        Assert.Equal(Ultima1CreationResult.UnspentPoints, Press(creation, ConsoleKey.Spacebar));
        Assert.Equal(Ultima1CreationStep.Attributes, creation.Step);
        Press(creation, ConsoleKey.LeftArrow);
        Assert.Equal(30, creation.PointsRemaining);
        Assert.Equal(Ultima1CreationResult.Cancel, Press(creation, ConsoleKey.Escape));
    }

    [Theory]
    [InlineData('a', 'a', 35, 35, 10, 10, 15)]
    [InlineData('b', 'd', 25, 40, 10, 10, 10)]
    [InlineData('c', 'c', 30, 25, 10, 10, 20)]
    [InlineData('d', 'b', 20, 25, 10, 30, 10)]
    public void AppliesRaceAndClassAfterAllocation(char race, char profession,
        int strength, int agility, int stamina, int wisdom, int intelligence)
    {
        var creation = new Ultima1CharacterCreation();
        for (var i = 0; i < 16; i++)
            Press(creation, ConsoleKey.RightArrow);
        Assert.Equal(15, creation.PointsRemaining);
        Press(creation, ConsoleKey.DownArrow);
        for (var i = 0; i < 15; i++)
            Press(creation, ConsoleKey.RightArrow);
        Press(creation, ConsoleKey.DownArrow);
        Press(creation, ConsoleKey.RightArrow);
        Press(creation, ConsoleKey.Spacebar);
        Press(creation, ConsoleKey.Escape);
        Assert.Equal(Ultima1CreationStep.Race, creation.Step);
        Press(creation, character: race);
        Press(creation, character: 'B');
        Press(creation, character: profession);
        Assert.Equal(1, creation.SexIndex);
        Assert.Equal([strength, agility, stamina, 10, wisdom, intelligence], creation.Attributes);
        Assert.Equal(Ultima1CreationStep.Name, creation.Step);

        Press(creation, ConsoleKey.Enter);
        Press(creation, character: ' ');
        Press(creation, character: '☃');
        Assert.Empty(creation.Name);
        foreach (var character in "Élan! 123456789xyz")
            Press(creation, character: character);
        Assert.Equal("Élan! 12345678", creation.Name);
        Press(creation, ConsoleKey.Backspace);
        Press(creation, ConsoleKey.LeftArrow);
        Assert.Equal("Élan! 123456", creation.Name);
        Press(creation, ConsoleKey.Enter);
        Assert.Equal(Ultima1CreationResult.Save, Press(creation, character: 'Y'));
        Press(creation, character: 'n');
        Assert.Equal(Ultima1CreationStep.Attributes, creation.Step);
        Assert.Equal(Ultima1Attribute.Strength, creation.SelectedAttribute);
        Assert.Equal(30, creation.PointsRemaining);
        Assert.Equal([10, 10, 10, 10, 10, 10], creation.Attributes);
        Assert.Empty(creation.Name);
    }

    private static Ultima1CreationResult Press(Ultima1CharacterCreation creation, ConsoleKey key = 0, char character = '\0') =>
        creation.Press(new ConsoleKeyInfo(character, key, shift: false, alt: false, control: false));
}
