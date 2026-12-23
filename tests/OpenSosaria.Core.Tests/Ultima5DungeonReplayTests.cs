using OpenSosaria.Core;
using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>Compares dungeons with the DOS program. The recording is dungeon.json of tools/scripts/ultima5_dungeon_replay.py.</summary>
public class Ultima5DungeonReplayTests(ITestOutputHelper output)
{
    [Fact]
    public void RecordedDungeonsMatch() => Ultima5Replay.Check("dungeon.json", output, name => (session, arguments, _) => session.RunDungeon(name, arguments), Ultima5Replay.DungeonBlocks);
}
