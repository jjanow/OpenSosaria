namespace OpenSosaria.Core;

public enum AkalabethCreationStep
{
    LuckyNumber,
    Difficulty,
    ReviewRoll,
    SelectClass,
    Complete
}

public enum AkalabethClass
{
    Fighter,
    Mage
}

public readonly record struct AkalabethRoll(double HitPoints, double Strength, double Dexterity, double Stamina, double Wisdom, int Gold);

/// <summary>The retail character creation rules through class selection.</summary>
public sealed class AkalabethCharacterCreation
{
    // Lowest packed RND state for each result from 5 to 25 in the original Applesoft roll.
    private static ReadOnlySpan<ulong> RollBoundaries =>
    [
        0x78149b92dd, 0x7a149b92dd, 0x7b272f0537, 0x7c149b92dd, 0x7c68331579, 0x7d272f0537,
        0x7d638e38e3, 0x7e149b92dd, 0x7e3c14e5df, 0x7e68331579, 0x7f0c7b10d3, 0x7f272f0537,
        0x7f443567e9, 0x7f638e38e3, 0x80029cbc15, 0x80149b92dd, 0x8027c3a0cb, 0x803c14e5df,
        0x80518f6217, 0x8068331579, 0x8100000000
    ];

    internal AkalabethCharacterCreation(ApplesoftRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        Random = random;
    }

    internal ApplesoftRandom Random { get; }

    public AkalabethCreationStep Step { get; private set; }
    public double? LuckyNumber { get; private set; }
    public int? Difficulty { get; private set; }
    public AkalabethRoll? Roll { get; private set; }
    public AkalabethClass? Class { get; private set; }

    /// <summary>Submits the contents of the active numeric field. Returns true when it is accepted.</summary>
    public bool SubmitNumber(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (Step is not (AkalabethCreationStep.LuckyNumber or AkalabethCreationStep.Difficulty))
        {
            throw new InvalidOperationException("Character creation is not waiting for a number.");
        }

        var enteringLuckyNumber = Step == AkalabethCreationStep.LuckyNumber;
        double value;
        try
        {
            value = ApplesoftNumericInput.Parse(field);
            if (enteringLuckyNumber)
            {
                value = ApplesoftNumericInput.RoundForStorage(value);
            }
        }
        catch (OverflowException)
        {
            LuckyNumber = null;
            Step = AkalabethCreationStep.LuckyNumber;
            return false;
        }

        if (enteringLuckyNumber)
        {
            LuckyNumber = value;
            Step = AkalabethCreationStep.Difficulty;
            return true;
        }

        var difficulty = Math.Floor(value);
        if (difficulty is < 1 or > 10)
        {
            return false;
        }

        Difficulty = (int)difficulty;
        Random.Rnd(-Math.Abs(LuckyNumber!.Value));
        Roll = RollAttributes();
        Step = AkalabethCreationStep.ReviewRoll;
        return true;
    }

    public void ReviewRoll(bool accept)
    {
        RequireStep(AkalabethCreationStep.ReviewRoll);
        if (accept)
        {
            Step = AkalabethCreationStep.SelectClass;
        }
        else
        {
            Roll = RollAttributes();
        }
    }

    /// <summary>Pass null for input that does not select a class.</summary>
    public bool SelectClass(AkalabethClass? choice)
    {
        RequireStep(AkalabethCreationStep.SelectClass);
        if (choice is not (AkalabethClass.Fighter or AkalabethClass.Mage))
        {
            return false;
        }

        Class = choice;
        Step = AkalabethCreationStep.Complete;
        return true;
    }

    private AkalabethRoll RollAttributes() =>
        new(RollAttribute(), RollAttribute(), RollAttribute(), RollAttribute(), RollAttribute(), RollAttribute());

    private int RollAttribute()
    {
        Random.Rnd();
        var result = 4;
        foreach (var boundary in RollBoundaries)
        {
            if (Random.State < boundary)
            {
                break;
            }
            result++;
        }
        return result;
    }

    private void RequireStep(AkalabethCreationStep expected)
    {
        if (Step != expected)
        {
            throw new InvalidOperationException($"Character creation is at {Step}, expected {expected}.");
        }
    }
}
