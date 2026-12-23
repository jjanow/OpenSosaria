using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>Compares spells and things in use with the DOS program. The recording is magic.json of tools/scripts/ultima5_magic_replay.py.</summary>
public class Ultima5MagicReplayTests(ITestOutputHelper output)
{
    [Fact]
    public void RecordedMagicMatches() => Ultima5Replay.Check("magic.json", output, name => (session, arguments, _) => session.RunMagic(name, arguments), Ultima5Replay.DungeonBlocks);
}
