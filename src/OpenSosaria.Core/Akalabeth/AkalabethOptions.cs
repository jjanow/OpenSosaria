namespace OpenSosaria.Core;

/// <summary>Optional Akalabeth rules for a session. The default uses the retail rules profile.</summary>
public readonly record struct AkalabethOptions
{
    public bool PlaybookDifficultyScaling { get; init; }
    public bool KillOnlyExitHitPoints { get; init; }
    public bool RepeatableLuckyNumberZero { get; init; }

    internal void SeedStartup(ApplesoftRandom random, double luckyNumber)
    {
        if (RepeatableLuckyNumberZero && luckyNumber == 0)
            random.ResetToColdStart();
        else
            random.Rnd(-Math.Abs(luckyNumber));
    }
}
