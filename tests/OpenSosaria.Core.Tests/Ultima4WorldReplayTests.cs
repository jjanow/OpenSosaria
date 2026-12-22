using System.Text.Json;
using OpenSosaria.Core;
using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>
/// Compares whole turns in Britannia and its places with the DOS program. Make the file with
/// tools/scripts/ultima4_world_replay.py and name it in OPENSOSARIA_U4_WORLD_REPLAY. It holds the player's data and is never
/// committed.
/// </summary>
public class Ultima4WorldReplayTests(ITestOutputHelper output)
{
    [Fact]
    public void RecordedTurnsMatch() => Check("OPENSOSARIA_U4_WORLD_REPLAY");

    /// <summary>Talk, shops, Lord British, Hawkwind and shrines, from tools/scripts/ultima4_towne_replay.py.</summary>
    [Fact]
    public void RecordedTalkMatches() => Check("OPENSOSARIA_U4_TOWNE_REPLAY");

    /// <summary>
    /// Whole turns in which fights, spells, camps and dungeons run too, from tools/scripts/ultima4_whole_replay.py or from
    /// the two scripts above with --whole.
    /// </summary>
    [Fact]
    public void RecordedWholeTurnsMatch() => Check("OPENSOSARIA_U4_WHOLE_REPLAY");

    private void Check(string variable)
    {
        var path = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrEmpty(path))
            return;
        using var replay = JsonDocument.Parse(File.ReadAllBytes(path));
        var failures = Compare(replay.RootElement, output.WriteLine);
        Assert.True(failures.Length == 0, failures);
    }

    /// <summary>Runs all cases of a file and tells the first failure of each kind.</summary>
    internal static string Compare(JsonElement root, Action<string> write)
    {
        const int shown = 3;
        var dungeons = root.GetProperty("dungeons").Deserialize<string[]>()!;
        var whole = root.TryGetProperty("whole", out var value) && value.GetBoolean();
        var runner = new Ultima4Replay(root) { StandIn = whole ? null : (session, routine, argument) => StandIn(session, routine, argument, dungeons) };
        var failures = new List<string>();
        foreach (var group in root.GetProperty("cases").EnumerateArray().GroupBy(item => item.GetProperty("routine").GetString()!))
        {
            var differences = group.Select(item =>
            {
                var session = runner.Load(item);
                if (whole)
                    Ultima4FightReplay.Load(item.GetProperty("fightBefore"), session);
                Func<Task> routine = item.TryGetProperty("command", out var command) ? () => session.RunInDungeon(command.GetString()!) :
                    item.GetProperty("start").GetBoolean() ? session.RunWorld : session.PlayTurns;
                try
                {
                    return runner.Run(item, session, routine) ??
                        (whole ? Ultima4FightReplay.Difference(item.GetProperty("fightAfter"), session) : null);
                }
                catch (Exception error) when (error is not OutOfMemoryException)
                {
                    return error.ToString();
                }
            }).ToArray();
            write($"{group.Key}: {differences.Count(difference => difference is null)} of {differences.Length} match");
            failures.AddRange(differences.Select((difference, at) => (difference, at)).Where(pair => pair.difference is not null).Take(shown)
                .Select(pair => $"{group.Key} case {pair.at}: {pair.difference}"));
        }
        return string.Join('\n', failures);
    }

    /// <summary>The marks of the script for the routines that other replays cover.</summary>
    internal static Ultima4Event? StandIn(Ultima4Session session, string routine, int argument, string[] dungeons)
    {
        switch (routine)
        {
            case "hazard":
                var random = session.Random.Snapshot();
                var places = session.Objects.ToFile().Skip(32).Take(96).Sum(value => value);
                return new Ultima4ReplayMark(routine, (random[0] | (random[1] & 0x7F) << 8) << 16 | places);
            case "fight":
                session.Objects.Shown[argument] = session.Objects.Tile[argument] = session.Objects.Behaviour[argument] = 0;
                break;
            case "saved dungeon":
                session.Scene = Ultima4Scene.Dungeon;
                session.LoadCells("DNGMAP.SAV", 512);
                session.Mark(new Ultima4ReplayMark("dungeon", 0));
                throw new Ultima4ReplayStop("dungeon");
            case "dungeon":
                session.Mark(new Ultima4ReplayMark("dungeon", 0));
                throw new Ultima4ReplayStop("dungeon");
            case "load dungeon":
                session.LoadCells(dungeons[session.Party.Location - 17], 512);
                session.Objects.Tile.Clear();
                break;
        }
        return new Ultima4ReplayMark(routine, argument);
    }
}
