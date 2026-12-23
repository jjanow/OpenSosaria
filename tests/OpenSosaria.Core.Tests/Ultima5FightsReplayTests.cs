using OpenSosaria.Core;
using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>Compares fights and camps with the DOS program. The recording is fights.json of tools/scripts/ultima5_fights_replay.py.</summary>
public class Ultima5FightsReplayTests(ITestOutputHelper output)
{
    [Fact]
    public void RecordedFightsMatch() => Ultima5Replay.Check("fights.json", output, name => (session, arguments, _) => session.RunFights(name, arguments), new()
    {
        ["arena"] = ((session, bytes) => bytes.CopyTo(session.State.Arena), session => session.State.Arena.ToArray()),
        ["flight"] = ((session, bytes) => session.FlightRecord = bytes, session => session.FlightRecord)
    });
}
