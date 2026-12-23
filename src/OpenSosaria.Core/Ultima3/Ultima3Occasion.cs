namespace OpenSosaria.Core;

/// <summary>
/// What a sound is for. The DOS edition uses one cue for several things that other editions tell apart, and plays some
/// sounds in parts where another has a single one.
/// </summary>
public enum Ultima3Occasion
{
    /// <summary>The cue's number says enough.</summary>
    AsCue,
    /// <summary>A further part of the sound before it.</summary>
    Continued,
    Horse,
    Swing,
    FoeSpell,
    DragonFire,
    Trap,
    TrapEvaded,
    Alarm,
    Gremlins,
    Conflict,
    Victory,
    Spell,
    SpellHit,
    SpellFailed,
    MoonGate,
    Snake,
    Raised,
    Treated,
    /// <summary>A shrine takes an offering.</summary>
    Blessed,
    /// <summary>The oracle or the stable is offered more gold than there is.</summary>
    OfferRefused,
    /// <summary>The weapon or armour shop does not trade.</summary>
    TradeRefused,
    // Occasions for which the DOS edition has no sound of its own.
    DoorUnlocked,
    ShopEntered,
    ShopLeft,
    AudienceBegun,
    EndingBegun
}

/// <summary>
/// Something other editions have a sound or a song for and the DOS edition does not. Reported only when
/// <see cref="Ultima3Session.ReportsOccasions"/> is set.
/// </summary>
public sealed record Ultima3OccasionEvent(Ultima3Occasion Occasion) : Ultima3Event;

/// <summary>
/// A page with everything about one character, or null when it is closed. Reported in place of the list of Ztats when
/// <see cref="Ultima3Session.ShowsCharacterPages"/> is set.
/// </summary>
public sealed record Ultima3CharacterPageEvent(Ultima3Character? Member) : Ultima3Event;
