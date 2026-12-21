namespace OpenSosaria.Data;

public sealed record Ultima2Pc98EndingCaption(int Y, string Text);

/// <summary>One of the illustrated ending's native caption pages.</summary>
public sealed record Ultima2Pc98EndingScene(int PictureIndex, Ultima2Pc98EndingCaption[] Captions)
{
    public const int CaptionX = 368;
}
