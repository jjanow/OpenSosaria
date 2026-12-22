namespace OpenSosaria.Core;

/// <summary>What the title waits for.</summary>
public enum Ultima4TitleWait
{
    /// <summary>Nothing: it has ended. See <see cref="Ultima4TitleSession.Outcome"/>.</summary>
    None,
    /// <summary>Its next step, after <see cref="Ultima4TitleSession.Pause"/>. A key that is typed meanwhile is noticed.</summary>
    Pause,
    /// <summary>A key. The host still goes on after each pause, which turns the pointer and moves the figures.</summary>
    Key
}

public enum Ultima4TitleOutcome { None, Journey, NewGame }

/// <summary>What a key can do now. The title refuses other keys itself.</summary>
public enum Ultima4TitleInput { AnyKey, Menu, Name, Sex, Answer }

/// <summary>A 320 by 200 picture is loaded for the copies that follow.</summary>
public sealed record Ultima4TitlePictureEvent(string File) : Ultima4Event;
/// <summary>A block of a picture is copied to the screen. Columns and widths count eight pixels, rows one.</summary>
public sealed record Ultima4TitleCopyEvent(string File, int Width, int Rows, int FromColumn, int FromRow, int Column, int Row) : Ultima4Event;
/// <summary>The same with only some of the pixels, more of them from step to step, and a hiss from the speaker.</summary>
public sealed record Ultima4TitleDissolveEvent(string File, int Width, int Rows, int FromColumn, int FromRow, int Column, int Row, int Step)
    : Ultima4Event;
/// <summary>A pixel in one of the four colours of the CGA, which each display shows in its own way.</summary>
public sealed record Ultima4TitlePointEvent(int Row, int Column, int Colour) : Ultima4Event;
/// <summary>The small view, five rows of nineteen tiles from row 104: on the screen, or into the picture it is unrolled from.</summary>
public sealed record Ultima4TitleViewEvent(byte[] Tiles, string? IntoPicture = null) : Ultima4Event;
/// <summary>Rows of the screen are cleared, from the first to before the last. The frame is left when <see cref="InsideFrame"/>.</summary>
public sealed record Ultima4TitleClearEvent(int FirstRow, int EndRow, bool InsideFrame = false) : Ultima4Event;
/// <summary>Flags and flames flicker: some pixels of five tiles change places by chance.</summary>
public sealed record Ultima4FlickerTilesEvent : Ultima4Event;
