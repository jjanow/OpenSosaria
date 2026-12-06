namespace OpenSosaria.Core;

public readonly record struct Ultima1MondainLine(int Column, int Row, string Text);

internal enum Ultima1MondainText
{
    Pass, Unrecognized, Noise, SoundOn, SoundOff, Blocked, Burned, Damage, Missed, HitMondain,
    InvalidDirection, Attack, UnavailableWeapon, DirectionPrompt, SpellDone, SpellFailed, Cast, SpellExhausted,
    Get, GemMissing, GemDamage, GemDestroyed, Inform, Board, Drop, Enter, Fire, HyperJump, Klimb,
    Open, Quit, Steal, StealWarning, Transact, TransactRefusal, Unlock, View, Exit, Dead,
    HitPlayer, Melee, EnemyCast, EnemyMissile, MindBlaster, ReducedStats, PsionicShock, Chant,
    MondainFallen, StillAlive, Victorious, Restart, Continue
}

internal sealed record Ultima1MondainRules(
    byte[] Chamber, byte[] GraphicsLengthBytes, (int X, int Y) Arrival, (int X, int Y) MondainStart, short MondainHitPoints,
    ushort[] WeaponRanges, string[] AttackWeapons, string[] Directions, Func<Ultima1MondainText, string> ReadText,
    IReadOnlyList<IReadOnlyList<Ultima1MondainLine>> ArrivalPanels, IReadOnlyList<Ultima1MondainLine> DefeatPanel,
    IReadOnlyList<string> GemIntact, IReadOnlyList<string> GemGone, IReadOnlyList<string> KillStrengthened)
{
    internal const int Width = 19;
    internal const int Height = 9;
}
