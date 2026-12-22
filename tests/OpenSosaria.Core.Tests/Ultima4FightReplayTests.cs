using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>
/// Compares fights, spells and dungeons with the DOS program. Each file is made by the script of the same name in
/// tools/scripts, holds the player's data and is never committed.
/// </summary>
public class Ultima4FightReplayTests(ITestOutputHelper output)
{
    /// <summary>tools/scripts/ultima4_battle_replay.py</summary>
    [Fact]
    public void RecordedFightsMatch() => Ultima4FightReplay.Check("OPENSOSARIA_U4_BATTLE_REPLAY", output);

    /// <summary>tools/scripts/ultima4_magic_replay.py</summary>
    [Fact]
    public void RecordedSpellsMatch() => Ultima4FightReplay.Check("OPENSOSARIA_U4_MAGIC_REPLAY", output);

    /// <summary>tools/scripts/ultima4_dungeon_replay.py</summary>
    [Fact]
    public void RecordedDungeonsMatch() => Ultima4FightReplay.Check("OPENSOSARIA_U4_DUNGEON_REPLAY", output);
}
