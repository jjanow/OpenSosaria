namespace OpenSosaria.Core;

/// <summary>The end of Exodus. See docs/re/ultima3/ending.md.</summary>
public sealed partial class Ultima3Session
{
    private const int EndingLines = 10;
    /// <summary>The text column and row of each line of the closing page.</summary>
    private static readonly (int Column, int Row)[] endingPlaces =
        [(5, 3), (2, 5), (2, 7), (2, 9), (2, 11), (2, 13), (2, 15), (2, 17), (2, 19), (2, 21)];

    /// <summary>The victory, which ends the game after the party is saved.</summary>
    private async Task RunExodusEnding()
    {
        ReportOccasion(Ultima3Occasion.EndingBegun);
        Print(text["ending-won"]);
        Write(string.Concat(Party.Header.Slice(3, 4).ToArray().Reverse().Select(pair => $"{pair:X2}")));
        Print(text["ending-moves"]);
        Print(text["ending-report"]);
        for (var i = 0; i < rules.EndingPatterns.Length; i += 2)
        {
            Sound(Blast);
            Report(new Ultima3ViewPatternEvent(rules.EndingPatterns[i], rules.EndingPatterns[i + 1]));
        }
        Report(new Ultima3ClearViewEvent());
        for (var i = 0; i < EndingLines; i++)
            Report(new Ultima3PlacedTextEvent(endingPlaces[i].Column, endingPlaces[i].Row, text[$"ending-line-{i + 1}"]));
        SaveAfterLoss();
        // As in a dungeon, nothing is drawn while the program waits, so the page stays.
        Party.Place = Ultima3Place.Dungeon;
        await ReadKey(Ultima3Wait.AnyKey);
        Ended = true;
    }
}

/// <summary>
/// Every byte of CGA memory in the view changes by exclusive or: the bytes at even places with the first pattern, those
/// at odd places with the second.
/// </summary>
public sealed record Ultima3ViewPatternEvent(byte Even, byte Odd) : Ultima3Event;
/// <summary>Text at a column and row of the 40 by 25 screen, outside the scrolling window.</summary>
public sealed record Ultima3PlacedTextEvent(int Column, int Row, string Text) : Ultima3Event;
