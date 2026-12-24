namespace OpenSosaria.Core;

/// <summary>What the session is waiting for.</summary>
public enum Ultima5Wait
{
    /// <summary>Nothing: the session has ended.</summary>
    None,
    /// <summary>A key. The view moves on meanwhile (routine 266c).</summary>
    Key,
    /// <summary>A key, with the screen at rest (routine 1dda).</summary>
    StillKey,
    /// <summary>The program only looks for a key and goes on at once: the host gives one that was typed, or a tick that takes no time.</summary>
    Look
}

/// <summary>What a waiting routine can use. It refuses other keys itself; this tells a host what to offer.</summary>
public enum Ultima5Input { Command, Direction, Aim, Choice, YesNo, Text, Number, Member, List, AnyKey }

/// <summary>The display by the program's own numbers. The Hercules is 3 and not offered.</summary>
public enum Ultima5Adapter { Cga, Ega, Tandy }

/// <summary>
/// Whose places the texts of the transfer and the certificate have, and whose way the figures of the title's show come and go. The rules, the words and
/// the keys are the DOS edition's either way.
/// </summary>
public enum Ultima5Layout { Dos, FmTowns }

/// <summary>One thing for the host to show, play or wait for, in the order the original does it.</summary>
public abstract record Ultima5Event;

/// <summary>A character in a cell of the 40 by 25 screen. The letters' font is 0, the runes' 1.</summary>
public sealed record Ultima5CharacterEvent(int Row, int Column, byte Code, byte Colour, byte Ground, byte Font, Ultima5Style Style) : Ultima5Event;

[Flags]
public enum Ultima5Style { Plain = 0, Underlined = 1, Centred = 2, Inverse = 4 }

/// <summary>The display driver's drawing operations, by the program's own numbers. Co-ordinates are pixels of 320 by 200.</summary>
public enum Ultima5Drawing
{
    /// <summary>Which page is drawn on: 0 is the one shown.</summary>
    Page = 0x0F,
    /// <summary>A rectangle of one page appears on the other: left, top, right, bottom, and 1 from the hidden page.</summary>
    CopyArea = 0x18,
    /// <summary>A whole page to the other: from, to.</summary>
    CopyPage = 0x1B,
    /// <summary>A rectangle moves by a number of rows, upwards when negative: left, top, right, bottom, rows.</summary>
    Scroll = 0x27,
    Colour = 0x2D,
    Point = 0x30,
    Line = 0x33,
    /// <summary>left, row, right.</summary>
    Row = 0x39,
    /// <summary>column, top, bottom.</summary>
    Column = 0x3C,
    /// <summary>left, top, right, bottom, and 1 to turn the colours over instead of filling.</summary>
    Area = 0x3F,
    /// <summary>A picture's part with see-through pixels: picture, part, 1 to turn it upside down, x, y. The pictures are those of <see cref="Ultima5PictureFile"/>.</summary>
    Sprite = 0x4B,
    /// <summary>A picture's part: picture, part, x, y.</summary>
    Picture = 0x4E,
    /// <summary>One tile outside the drawing of the whole view: row and column in one word, tile.</summary>
    Tile = 0x51,
    /// <summary>The program lets go of its tiles. When it needs them again it loads them anew, without the changes that <see cref="Effect"/> made.</summary>
    ReleaseTiles = 0x5A,
    /// <summary>The flowing tiles move on, or with a carry a tile is drawn partly: height, column, row, carry.</summary>
    Flow = 0x60,
    /// <summary>The mirror image of what <see cref="Sprite"/> draws, with the same numbers.</summary>
    Mirrored = 0x63,
    /// <summary>
    /// One pixel of a tile appears: column, row, tile, step, 1. Or a rectangle of the hidden page appears dot by dot, with a noise,
    /// unless a key is typed: left, top, right, bottom, 0.
    /// </summary>
    Dissolve = 0x66,
    /// <summary>The title's flames show their next picture: 0. Or words are burnt into the hidden page's flames: 1, picture.</summary>
    Flames = 0x69,
    /// <summary>0 and 1 join the ladders' tiles to those above and part them again, 2 sets the clock tile's hands to an hour and minute,
    /// 3 changes green and red in the tiles of plants, for dungeons.</summary>
    Effect = 0x6C,
    /// <summary>A line of the logo turns about its middle: the line, and which of its 13 pictures.</summary>
    Spin = 0x6F
}

/// <summary>A drawing operation and its numbers, as listed in <see cref="Ultima5Drawing"/>.</summary>
public sealed record Ultima5DrawEvent(Ultima5Drawing Operation, params int[] Numbers) : Ultima5Event
{
    /// <summary>The tiles of the show under the title lie half a tile lower than those of the view (52BE is 16 instead of 8).</summary>
    public bool IsInShow { get; init; }
}

/// <summary>
/// The view of 11 by 11 cells drawn whole, row by row: a tile from 0 to 511, <see cref="Hidden"/> for a cell left as it was,
/// or <see cref="Rising"/> or <see cref="RisingIndoors"/> and the height of a moongate that comes out of the ground.
/// </summary>
public sealed record Ultima5ViewEvent(ushort[] Cells) : Ultima5Event
{
    public const ushort Hidden = 0xFFFF, Rising = 0x8000, RisingIndoors = 0xC000;
    public const int Size = 11;
}

/// <summary>
/// The sight stands on a cell of the view: at every drawing of a fight while one aims. The DOS edition draws it with lines, and only every
/// second time; an edition that keeps it in sight goes by this.
/// </summary>
public sealed record Ultima5SightEvent(int X, int Y) : Ultima5Event;

/// <summary>What flies is drawn from here on, or was. An edition may use a thicker pen for it.</summary>
public sealed record Ultima5FlightEvent(bool Begins) : Ultima5Event;

/// <summary>The program waits for a number of the timer's ticks, 18.2 to the second.</summary>
public sealed record Ultima5PauseEvent(int Ticks) : Ultima5Event;
/// <summary>The program waits by counting, about a millisecond a count.</summary>
public sealed record Ultima5CountEvent(int Count, int Shift = 1) : Ultima5Event;
/// <summary>Random pitches from 100 to the highest, one for each step, until the length is over. The game stands still.</summary>
public sealed record Ultima5NoiseEvent(int Highest, int Length, int Step, ushort Seed, bool IsHeard) : Ultima5Event;
/// <summary>A tone whose pulse width sweeps: the threshold starts at a value and changes by a step each time round.</summary>
public sealed record Ultima5SweepEvent(int Step, int Start, int Count, int Delay, int Added, bool IsHeard) : Ultima5Event;
/// <summary>The speaker sounds at a frequency until it is silenced.</summary>
public sealed record Ultima5ToneEvent(int Frequency) : Ultima5Event;
public sealed record Ultima5SilenceEvent : Ultima5Event;

/// <summary>Work of the program that shows nothing but takes long enough to be seen in its pace.</summary>
public enum Ultima5Work
{
    /// <summary>What is in sight (routine 5d0a).</summary>
    Sight,
    /// <summary>What the lamps of the loaded map light (routine 5e4a).</summary>
    Light,
    /// <summary>The party, creatures and things are put into the view (routine 5394).</summary>
    Objects,
    /// <summary>What is heard near by is looked for (routine 4102).</summary>
    Surroundings,
    /// <summary>The party's numbers are turned into text (routine 2900).</summary>
    Party
}
/// <param name="Steps">How many steps a search took from one cell to the next.</param>
/// <param name="Cells">How many cells it looked at.</param>
/// <param name="Lamps">How many lamps it went out from.</param>
public sealed record Ultima5WorkEvent(Ultima5Work Work, int Steps = 0, int Cells = 0, int Lamps = 0) : Ultima5Event;

/// <summary>What the drawing that follows shows, for a host that has pictures of its own. The original has no counterpart.</summary>
public enum Ultima5Scene
{
    View, Dungeon, GemMap, Entrance, Statistics,
    /// <summary>The opening, or with a detail 1 the acknowledgements, 2 the name of the game over the menu, 3 the transfer.</summary>
    Title,
    /// <summary>The name of a new character with a detail 0, 1 the visit to the gypsy, 2 a question with its two virtues, 3 the end.</summary>
    Creation,
    Introduction,
    /// <summary>A page of the ending. The one after the last is the picture under the certificate.</summary>
    Ending,
    /// <summary>The frame of the game is drawn from a detail 0 to a detail 1.</summary>
    Frame
}
/// <param name="Details">Which one, where a scene has several: a place, a page or a member.</param>
public sealed record Ultima5SceneEvent(Ultima5Scene Scene, params int[] Details) : Ultima5Event;

/// <summary>What an edition with music plays a song for. DOS has none.</summary>
public enum Ultima5Music
{
    /// <summary>The song ends.</summary>
    Silence,
    /// <summary>The menu of the title is shown. What plays there goes on, or begins if nothing does.</summary>
    Title,
    /// <summary>The show under the title begins.</summary>
    Show,
    Introduction, Britannia, Underworld,
    /// <summary>On board a ship or a skiff.</summary>
    Water,
    Towne,
    /// <summary>Huts, keeps and villages.</summary>
    Dwelling,
    Castle, BritishsCastle, BlackthornsCastle, Lighthouse, Dungeon, Fight, Victory,
    /// <summary>Sleep in a camp, a bed or an inn, and shrines.</summary>
    Rest,
    /// <summary>The ending: Lord British's box is there, he comes free, and the pages of the story.</summary>
    Box, Rescue, Epilogue
}

/// <summary>A song begins, also one that plays already, or music ends. The original for DOS has no counterpart.</summary>
public sealed record Ultima5MusicEvent(Ultima5Music Music) : Ultima5Event;

/// <summary>
/// Occasions of sound that the speaker's own numbers do not tell apart or that other editions sound differently. See
/// docs/re/ultima5/fmtowns-audio.md.
/// </summary>
public enum Ultima5Cue
{
    Blocked,
    /// <summary>A clock ticks (0) or tocks (1).</summary>
    Clock,
    ClockStrikes,
    /// <summary>A note of the tune that somebody near by plays, from 1.</summary>
    TuneNote,
    /// <summary>A key of the harpsichord, from 0.</summary>
    HarpsichordKey,
    /// <summary>Nothing near the party sounds any more.</summary>
    Quiet,
    MirrorBreaks, Cannon, Drop, WaterFalls, Thunder,
    /// <summary>Someone appears or is gone by magic, in a dream, a fight's mirror or the ending.</summary>
    Apparition,
    /// <summary>The apparition in the camp heals a member.</summary>
    Blessing,
    /// <summary>A fight is over, and all its sounds with it.</summary>
    FightEnds
}

/// <summary>What the sounds that follow are for, for a host that has sounds of its own. The original has no counterpart.</summary>
public sealed record Ultima5CueEvent(Ultima5Cue Cue, int Number = 0) : Ultima5Event;

