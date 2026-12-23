namespace OpenSosaria.Core;

/// <summary>What a sound is for, where the DOS edition uses one cue for things that another edition tells apart.</summary>
public enum Ultima4Occasion
{
    /// <summary>The cue and its argument say enough.</summary>
    AsCue,
    /// <summary>A step on horseback.</summary>
    Ride,
    /// <summary>Something stands in the way of a step.</summary>
    Blocked,
    /// <summary>A character tries to leave a dungeon room on another side than the first did.</summary>
    OtherExit,
    /// <summary>Something flies in a fight, or a halberd strikes.</summary>
    Missile,
    /// <summary>A spell comes to nothing.</summary>
    SpellFailed,
    /// <summary>A creature takes food or gold.</summary>
    Theft,
    /// <summary>A creature leaves the field.</summary>
    CreatureFlees,
    /// <summary>A character leaves the field.</summary>
    MemberLeaves
}

/// <summary>The music that a moment of the game asks for. The DOS edition has none.</summary>
public enum Ultima4Music
{
    Silence,
    /// <summary>The party arrives in Britannia, a towne, a castle or a dungeon, which has music of its own.</summary>
    Place,
    /// <summary>The first song of the music in use, after another of its songs or silence.</summary>
    Resume,
    Fight,
    /// <summary>A gem's or a spell's map, and the meditation in a shrine.</summary>
    Vision,
    Shop,
    /// <summary>Lord British speaks, or brings the party back to life, or the Codex is read.</summary>
    Audience
}

/// <summary>The music changes. <paramref name="Location"/> is the party's place, 0 for Britannia.</summary>
public sealed record Ultima4MusicEvent(Ultima4Music Music, ushort Location) : Ultima4Event;

/// <summary>A door is opened. The DOS edition has no sound for it.</summary>
public sealed record Ultima4DoorEvent : Ultima4Event;

/// <summary>What a sound of the title that the DOS edition does not have can go with.</summary>
public enum Ultima4TitleMoment
{
    /// <summary>The battle in the view starts, and with it the music of the title.</summary>
    ViewStarts,
    /// <summary>The player leaves the menu for a new game or for Britannia.</summary>
    MenuLeft,
    /// <summary>The blue portal begins to rise, and has sunk again.</summary>
    PortalRises, PortalSank,
    /// <summary>The story comes near the fair, and later all questions are answered.</summary>
    FairNears, QuestionsAnswered
}

public sealed record Ultima4TitleMomentEvent(Ultima4TitleMoment Moment) : Ultima4Event;
