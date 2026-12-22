namespace OpenSosaria.Core;

/// <summary>
/// The mark on the battlefield cell of the character whose turn it is (driver call 00). It blinks: a view without this
/// event after it is shown without the mark.
/// </summary>
public sealed record Ultima4ActiveMarkEvent(int Row, int Column) : Ultima4Event;
/// <summary>
/// A picture over the view, by its file's name without the extension. <see cref="Revealed"/> is the slower way of the
/// Codex (driver call 22 instead of 20).
/// </summary>
public sealed record Ultima4PictureEvent(string Name, bool Revealed = false) : Ultima4Event;
