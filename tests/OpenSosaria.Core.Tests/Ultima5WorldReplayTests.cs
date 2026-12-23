using OpenSosaria.Core;
using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>
/// Compares travel, places, their people and the commands of the world with the DOS program. The recording is world.json of
/// tools/scripts/ultima5_world_replay.py.
/// </summary>
public class Ultima5WorldReplayTests(ITestOutputHelper output)
{
    [Fact]
    public void RecordedRoutinesMatch() => Ultima5Replay.Check("world.json", output, name => (session, arguments, _) => session.RunWorld(name, arguments), new()
    {
        ["spellSkip"] = ((session, value) => session.SkipsForSpell = value[0] != 0, session => [Flag(session.SkipsForSpell)]),
        ["mountSkip"] = ((session, value) => session.SkipsForMount = value[0] != 0, session => [Flag(session.SkipsForMount)]),
        ["extraTurn"] = ((session, value) => session.HasExtraTurn = value[0] != 0, session => [Flag(session.HasExtraTurn), 0]),
        ["leftCell"] = ((session, value) => (session.LeftX, session.LeftY) = (value[0], value[1]), session => [session.LeftX, session.LeftY]),
        ["arrived"] = ((session, value) => session.HasJustArrived = value[0] != 0, session => [Flag(session.HasJustArrived)]),
        ["notes"] = ((session, value) => session.NotesRight = value[0], session => [session.NotesRight])
    });

    private static byte Flag(bool value) => value ? (byte)1 : (byte)0;
}
