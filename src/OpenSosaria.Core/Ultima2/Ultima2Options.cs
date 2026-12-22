namespace OpenSosaria.Core;

/// <summary>Optional Ultima II rules for a session. The default keeps the 1983 DOS edition's rules.</summary>
public readonly record struct Ultima2Options
{
    /// <summary>Gives a new Fighter the Sierra manual's +10 Strength instead of the DOS program's +15.
    /// Male characters get +5 either way.</summary>
    public bool ManualStrengthBonuses { get; init; }
}
