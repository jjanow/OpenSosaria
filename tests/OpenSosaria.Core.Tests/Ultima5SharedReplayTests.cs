using OpenSosaria.Core;
using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>Compares the shared routines with the DOS program. The recording is shared.json of tools/scripts/ultima5_shared_replay.py.</summary>
public class Ultima5SharedReplayTests(ITestOutputHelper output)
{
    [Fact]
    public void RecordedRoutinesMatch() => Ultima5Replay.Check("shared.json", output,
        name => (session, arguments, item) => session.RunShared(name, arguments, item.TryGetProperty("value", out var value) ? value.GetString()! : ""));
}
