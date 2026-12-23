using System.Text.Json;
using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>The title, the story, new characters and the transfer against recordings of tools/scripts/ultima5_title_replay.py.</summary>
public sealed class Ultima5TitleReplayTests(ITestOutputHelper output)
{
    [Fact]
    public void TitleMatchesTheOriginal() => Ultima5Replay.Check("title.json", output, name => (session, _, _) => session.RunTitle(name),
        extraFiles: item => new()
        {
            ["PARTY.SAV"] = item.TryGetProperty("party", out var party) ? party.GetBytesFromBase64() : null,
            ["SAVED.GAM"] = item.TryGetProperty("saved", out var saved) ? saved.GetBytesFromBase64() : null
        });
}
