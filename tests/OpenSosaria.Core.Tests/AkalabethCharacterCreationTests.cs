namespace OpenSosaria.Core.Tests;

public sealed class AkalabethCharacterCreationTests
{
    private static readonly RulesProfile Retail = RulesProfile.Resolve("akalabeth-apple2-retail", "akalabeth");

    [Fact]
    public void FirstRollMatchesTheRetailCheckpoint()
    {
        var random = new ApplesoftRandom();
        var creation = Retail.CreateCharacterCreation(random);

        Assert.Equal(AkalabethCreationStep.LuckyNumber, creation.Step);
        Assert.True(creation.SubmitNumber("42"));
        Assert.Equal(42, creation.LuckyNumber);
        Assert.Equal(AkalabethCreationStep.Difficulty, creation.Step);
        Assert.Equal(0x804fc752fful, random.State);
        Assert.True(creation.SubmitNumber("1"));
        Assert.Equal(1, creation.Difficulty);
        Assert.Equal(AkalabethCreationStep.ReviewRoll, creation.Step);
        var firstRoll = new AkalabethRoll(21, 23, 15, 4, 12, 11);
        Assert.Equal(firstRoll, creation.Roll);
        Assert.Equal(0x7e0bae0e12ul, random.State);

        creation.ReviewRoll(accept: true);
        Assert.Equal(AkalabethCreationStep.SelectClass, creation.Step);
        Assert.True(creation.SelectClass(AkalabethClass.Fighter));
        Assert.Equal(AkalabethCreationStep.Complete, creation.Step);
        Assert.Equal(AkalabethClass.Fighter, creation.Class);
        Assert.Equal(firstRoll, creation.Roll);
        Assert.Equal(0x7e0bae0e12ul, random.State);
    }

    [Fact]
    public void DifficultyRetriesAndInvalidClassChoicesKeepTheRandomState()
    {
        var random = new ApplesoftRandom();
        var creation = Retail.CreateCharacterCreation(random);
        Assert.True(creation.SubmitNumber(" -4 2"));
        Assert.Equal(-42, creation.LuckyNumber);

        Assert.False(creation.SubmitNumber("0"));
        Assert.False(creation.SubmitNumber("11"));
        Assert.Equal(AkalabethCreationStep.Difficulty, creation.Step);
        Assert.Null(creation.Roll);
        Assert.Equal(0x804fc752fful, random.State);
        Assert.True(creation.SubmitNumber("10.9"));
        Assert.Equal(10, creation.Difficulty);
        Assert.Equal(new AkalabethRoll(21, 23, 15, 4, 12, 11), creation.Roll);

        creation.ReviewRoll(accept: false);
        Assert.Equal(AkalabethCreationStep.ReviewRoll, creation.Step);
        var secondRoll = new AkalabethRoll(24, 9, 21, 16, 15, 23);
        Assert.Equal(secondRoll, creation.Roll);
        Assert.Equal(0x8053028cd7ul, random.State);

        creation.ReviewRoll(accept: true);
        Assert.False(creation.SelectClass(null));
        Assert.Equal(AkalabethCreationStep.SelectClass, creation.Step);
        Assert.Null(creation.Class);
        Assert.Equal(secondRoll, creation.Roll);
        Assert.True(creation.SelectClass(AkalabethClass.Mage));
        Assert.Equal(AkalabethClass.Mage, creation.Class);
        Assert.Equal(secondRoll, creation.Roll);
        Assert.Equal(0x8053028cd7ul, random.State);
    }

    [Fact]
    public void SuppliedRulesControlDifficultyWithoutChangingTheRetailRoll()
    {
        var random = new ApplesoftRandom();
        var rules = new AkalabethCreationRules(3, 5, 21, 4);
        var creation = Retail.CreateCharacterCreation(random, rules);

        Assert.True(creation.SubmitNumber("42"));
        Assert.False(creation.SubmitNumber("2.9"));
        Assert.False(creation.SubmitNumber("6"));
        Assert.Equal(0x804fc752fful, random.State);

        Assert.True(creation.SubmitNumber("5.9"));
        Assert.Equal(5, creation.Difficulty);
        Assert.Equal(new AkalabethRoll(21, 23, 15, 4, 12, 11), creation.Roll);
        Assert.Equal(0x7e0bae0e12ul, random.State);
    }

    [Fact]
    public void ZeroOnRestartContinuesFromTheSessionState()
    {
        var random = new ApplesoftRandom();
        var first = Retail.CreateCharacterCreation(random);
        Assert.True(first.SubmitNumber("0"));
        Assert.True(first.SubmitNumber("1"));
        Assert.Equal(new AkalabethRoll(24, 10, 6, 22, 19, 20), first.Roll);
        Assert.Equal(0x801e0f2dc9ul, random.State);
        first.ReviewRoll(accept: true);
        Assert.True(first.SelectClass(AkalabethClass.Fighter));

        var restarted = Retail.CreateCharacterCreation(random);
        Assert.True(restarted.SubmitNumber("no number"));
        Assert.Equal(0, restarted.LuckyNumber);
        Assert.True(restarted.SubmitNumber("1"));
        Assert.Equal(new AkalabethRoll(24, 19, 22, 22, 11, 22), restarted.Roll);
        Assert.Equal(0x804f2aecbful, random.State);
    }

    [Fact]
    public void RollUsesTheApplesoftArithmeticBoundary()
    {
        var random = new ApplesoftRandom(0x6a1bc796ce);
        var creation = Retail.CreateCharacterCreation(random);

        Assert.True(creation.SubmitNumber("0"));
        Assert.True(creation.SubmitNumber("1"));

        Assert.Equal(new AkalabethRoll(20, 17, 14, 11, 10, 18), creation.Roll);
        Assert.Equal(0x7f7cdca709ul, random.State);
    }

    [Fact]
    public void NumericOverflowRestartsAtTheLuckyNumberPrompt()
    {
        var random = new ApplesoftRandom();
        var creation = Retail.CreateCharacterCreation(random);
        Assert.False(creation.SubmitNumber("1E128"));
        Assert.Equal(AkalabethCreationStep.LuckyNumber, creation.Step);

        Assert.True(creation.SubmitNumber("42"));
        Assert.False(creation.SubmitNumber("1E128"));
        Assert.Equal(AkalabethCreationStep.LuckyNumber, creation.Step);
        Assert.Null(creation.LuckyNumber);
        Assert.Null(creation.Difficulty);
        Assert.Equal(0x804fc752fful, random.State);

        Assert.True(creation.SubmitNumber(" + 4.2e1tail"));
        Assert.Equal(42, creation.LuckyNumber);
        Assert.True(creation.SubmitNumber("1.9999999999"));
        Assert.Equal(2, creation.Difficulty);
        Assert.Equal(0x7e0bae0e12ul, random.State);
    }
}
