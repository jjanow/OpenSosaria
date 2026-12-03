namespace OpenSosaria.Client.Tests;

public sealed class PreviewTextGridTests
{
    [Fact]
    public void DialogueWrapsAtWordsAndPreservesParagraphBreaks()
    {
        Assert.Equal(["Take the", "north path.", "", "Come back."],
            PreviewTextGrid.Wrap("Take the north path.\n\nCome back.", 11, atWords: true));
    }

    [Fact]
    public void LongNameKeepsAllItsTextElements()
    {
        var name = string.Concat(Enumerable.Repeat("e\u0301", 119)) + "a";
        var rows = PreviewTextGrid.Wrap(name, 36).ToArray();

        Assert.Equal(name, string.Concat(rows));
        Assert.Equal([72, 72, 72, 23], rows.Select(row => row.Length));
    }
}
