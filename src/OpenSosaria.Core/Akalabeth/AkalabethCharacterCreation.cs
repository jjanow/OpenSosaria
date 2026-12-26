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

public sealed class AkalabethCreationRules
{
    private const int RetailRollScale = 21;
    internal const int RetailRollOffset = 4;

    internal static AkalabethCreationRules Retail { get; } = new(1, 10, RetailRollScale, RetailRollOffset);

    public AkalabethCreationRules(int minimumDifficulty, int maximumDifficulty, int rollScale, int rollOffset)
    {
        if (minimumDifficulty < 1 || maximumDifficulty < minimumDifficulty)
            throw new InvalidDataException("Character creation difficulty must have positive, ordered bounds.");
        if (rollScale != RetailRollScale || rollOffset != RetailRollOffset)
            throw new InvalidDataException($"Unsupported Akalabeth roll operands: scale {rollScale}, offset {rollOffset}.");

        MinimumDifficulty = minimumDifficulty;
        MaximumDifficulty = maximumDifficulty;
    }

    public int MinimumDifficulty { get; }
    public int MaximumDifficulty { get; }
}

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

    /// <summary>Starts retail character creation with the session's current RNG.</summary>
    public AkalabethCharacterCreation(ApplesoftRandom random) : this(random, AkalabethCreationRules.Retail)
    {
    }

    /// <summary>Starts character creation with the session's current RNG.</summary>
    /// <param name="random">The generator the whole session shares.</param>
    /// <param name="rules">The creation rules read from the module.</param>
    /// <param name="options">The optional rules chosen on the welcome screen.</param>
    public AkalabethCharacterCreation(ApplesoftRandom random, AkalabethCreationRules rules,
        AkalabethOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(rules);
        Random = random;
        Rules = rules;
        Options = options;
    }

    internal ApplesoftRandom Random { get; }
    internal AkalabethCreationRules Rules { get; }

    public AkalabethOptions Options { get; }
    public AkalabethCreationStep Step { get; private set; }
    public double? LuckyNumber { get; private set; }
    public int? Difficulty { get; private set; }
    public AkalabethRoll? Roll { get; private set; }
    public AkalabethClass? Class { get; private set; }

    /// <summary>The finished character of a saved game.</summary>
    internal static AkalabethCharacterCreation Restore(AkalabethSave save, AkalabethCreationRules rules)
    {
        if (save.Attributes.Length != 6)
            throw new InvalidDataException("The saved character is damaged.");
        var random = new ApplesoftRandom(save.Random);
        return new(random, rules, new()
        {
            PlaybookDifficultyScaling = save.PlaybookDifficultyScaling,
            KillOnlyExitHitPoints = save.KillOnlyExitHitPoints,
            RepeatableLuckyNumberZero = save.RepeatableLuckyNumberZero
        })
        {
            Step = AkalabethCreationStep.Complete, LuckyNumber = save.LuckyNumber, Difficulty = save.Difficulty, Class = save.Class,
            Roll = new(save.Attributes[0], save.Attributes[1], save.Attributes[2], save.Attributes[3], save.Attributes[4], (int)save.Attributes[5])
        };
    }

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
        if (difficulty < Rules.MinimumDifficulty || difficulty > Rules.MaximumDifficulty)
        {
            return false;
        }

        Difficulty = (int)difficulty;
        Options.SeedStartup(Random, LuckyNumber!.Value);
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
        var result = AkalabethCreationRules.RetailRollOffset;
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
