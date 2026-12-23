using OpenSosaria.Core;
using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>
/// Compares talk, shops, looking, searching, statistics and arrest with the DOS program. The recording is people.json of
/// tools/scripts/ultima5_people_replay.py.
/// </summary>
public class Ultima5PeopleReplayTests(ITestOutputHelper output)
{
    [Fact]
    public void RecordedRoutinesMatch() => Ultima5Replay.Check("people.json", output,
        name => (session, arguments, _) => session.RunPeople(name, arguments), new(Ultima5Replay.DungeonBlocks)
        {
            ["talk"] = ((session, data) => data.CopyTo(session.TalkMemory, 0), session => session.TalkMemory),
            ["drinks"] = ((session, data) => session.Drinks = BitConverter.ToInt16(data), session => BitConverter.GetBytes(session.Drinks)),
            ["items"] = ((session, data) => data.CopyTo(session.State.ItemCounts, 0), session => session.State.ItemCounts)
        });
}
