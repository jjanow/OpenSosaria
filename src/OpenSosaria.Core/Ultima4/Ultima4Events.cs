namespace OpenSosaria.Core;

/// <summary>What the session is waiting for.</summary>
public enum Ultima4Wait
{
    /// <summary>Nothing: the session has ended.</summary>
    None,
    /// <summary>A command. The turn passes by itself after <see cref="Ultima4Session.IdleSeconds"/>.</summary>
    Command,
    /// <summary>A key inside a command, without a time limit.</summary>
    Key,
    /// <summary>Any key, to go on after a page of text or a picture.</summary>
    AnyKey,
    /// <summary><see cref="Ultima4Session.DelaySeconds"/> to pass, counted by <see cref="Ultima4Session.Tick"/>.</summary>
    Delay
}

/// <summary>What a waiting routine can use. It refuses other keys itself; this tells a host what to offer.</summary>
public enum Ultima4Input { Command, Direction, Choice, YesNo, Text, Number, AnyKey }

/// <summary>One thing for the host to show or play, in the order the original does it.</summary>
public abstract record Ultima4Event;
/// <summary>Characters written from a cell of the 40 by 25 screen to the right.</summary>
public sealed record Ultima4TextEvent(int Row, int Column, string Text) : Ultima4Event
{
    /// <summary>The kind of dungeon cell that the character stands for on the map of a level.</summary>
    public int? MapCell { get; init; }
    /// <summary>The place of the party on such a map.</summary>
    public const int PartyCell = -1;
}
/// <summary>The message window (columns 24 to 39, rows 12 to 23) moves up a line.</summary>
public sealed record Ultima4ScrollEvent : Ultima4Event;
/// <summary>The party window (columns 24 to 38, rows 1 to 8) is cleared.</summary>
public sealed record Ultima4ClearPartyEvent : Ultima4Event;
/// <summary>What the party window can show instead of the party.</summary>
public enum Ultima4Page { Member, Weapons, Armour, Equipment, Items, Reagents, Mixtures }
/// <summary>
/// A page about a character or the party's things begins in the party window. Its text follows as the DOS edition places it.
/// This is for a presentation that arranges the title in its own way.
/// </summary>
public sealed record Ultima4PageEvent(Ultima4Page Page, string Title, int Member = 0, string Profession = "") : Ultima4Event;
/// <summary>The font's ankh is built from the eighths won, a bit a virtue.</summary>
public sealed record Ultima4AnkhEvent(byte Eighths) : Ultima4Event;
/// <summary>The view (22 by 22 cells from 1, 1) is cleared.</summary>
public sealed record Ultima4ClearViewEvent : Ultima4Event;
/// <summary>The colours of a character's line turn over. A second one restores them.</summary>
public sealed record Ultima4InvertMemberEvent(int Member) : Ultima4Event
{
    /// <summary>It marks whose turn it is in a fight, and is not a hit or a prayer.</summary>
    public bool IsTurn { get; init; }
}
/// <summary>The colours of the view turn over. A second one restores them.</summary>
public sealed record Ultima4InvertViewEvent : Ultima4Event;
/// <summary>The view shakes, for a hit on the party.</summary>
public sealed record Ultima4ShakeEvent : Ultima4Event;
/// <summary>The view is drawn again from <see cref="Ultima4Session.View"/> as it was at that moment.</summary>
public sealed record Ultima4ViewEvent(byte[] Tiles) : Ultima4Event
{
    /// <summary>It shows a battlefield.</summary>
    public bool IsFight { get; init; }
    /// <summary>The party is in a dungeon.</summary>
    public bool IsUnderground { get; init; }
}
/// <summary>A cue by the program's number, 0 to 12, with the word its caller leaves for it.</summary>
public sealed record Ultima4SoundEvent(byte Cue, ushort Argument = 0) : Ultima4Event
{
    /// <summary>The random numbers that a noise took from the game's generator.</summary>
    public IReadOnlyList<byte> Pitches { get; init; } = [];
    public Ultima4Occasion Occasion { get; init; }
}
/// <summary>The rows of a water, field or fire tile move on by one (driver call 2e).</summary>
public sealed record Ultima4FlowTileEvent(byte Tile) : Ultima4Event;
/// <summary>One drawing call of the dungeon view: the driver's operation (0c, 22, 24 ...) and its arguments, in order.</summary>
public sealed record Ultima4DungeonPart(int Operation, params int[] Arguments);
/// <summary>The dungeon view, from the first part drawn to the last. The rules decide the parts, the client paints them.</summary>
public sealed record Ultima4DungeonViewEvent(IReadOnlyList<Ultima4DungeonPart> Parts) : Ultima4Event
{
    /// <summary>The cells the parts come from, for a presentation that has its own way of drawing them.</summary>
    public Ultima4DungeonSight? Sight { get; init; }
}
/// <summary>The four cells ahead, from the party's own, with those to their left and right. Facing counts from west clockwise.</summary>
public sealed record Ultima4DungeonSight(bool Lit, int Facing, byte[] Ahead, byte[] Left, byte[] Right);
