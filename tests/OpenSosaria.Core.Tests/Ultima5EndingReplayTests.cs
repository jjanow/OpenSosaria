using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>Shrines, the Codex, saving and the ending against recordings of tools/scripts/ultima5_ending_replay.py.</summary>
public sealed class Ultima5EndingReplayTests(ITestOutputHelper output)
{
    [Fact]
    public void EndingMatchesTheOriginal() => Ultima5Replay.Check("ending.json", output, name => (session, _, _) => session.RunEnding(name));
}
