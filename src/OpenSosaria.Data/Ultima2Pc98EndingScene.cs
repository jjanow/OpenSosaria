namespace OpenSosaria.Data;

/// <summary>A caption line, with the native pixel position of its first double-width cell.</summary>
public sealed record Ultima2Pc98EndingCaption(int X, int Y, string Text);

/// <summary>One of the illustrated ending's pages: a picture and every caption visible over it.</summary>
public sealed record Ultima2Pc98EndingScene(int PictureIndex, Ultima2Pc98EndingCaption[] Captions);

/// <summary>The message shown between Minax's death and the ending program, and the prompt below it.</summary>
public sealed record Ultima2Pc98CollapseText(string Message, string ContinuePrompt);
