using System.Text.Json;
using OpenSosaria.Core;
using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>
/// Compares waiting, drawing and prompts with the DOS program. Make the file with tools/scripts/ultima4_shared_replay.py
/// and name it in OPENSOSARIA_U4_SHARED_REPLAY. It holds the player's data and is never committed.
/// </summary>
public class Ultima4SharedReplayTests(ITestOutputHelper output)
{
    [Fact]
    public void RecordedRoutinesMatch()
    {
        var path = Environment.GetEnvironmentVariable("OPENSOSARIA_U4_SHARED_REPLAY");
        if (string.IsNullOrEmpty(path))
            return;
        using var replay = JsonDocument.Parse(File.ReadAllBytes(path));
        var runner = new Ultima4Replay(replay.RootElement);
        var failures = new List<string>();
        foreach (var group in replay.RootElement.GetProperty("cases").EnumerateArray().GroupBy(item => item.GetProperty("routine").GetString()!))
        {
            var differences = group.Select(item =>
            {
                var session = runner.Load(item);
                var arguments = item.GetProperty("arguments").EnumerateArray().Select(value => value.GetInt32()).ToArray();
                try
                {
                    return runner.Run(item, session, () => session.RunShared(group.Key, arguments));
                }
                catch (Exception error) when (error is not OutOfMemoryException)
                {
                    return error.ToString();
                }
            }).ToArray();
            output.WriteLine($"{group.Key}: {differences.Count(difference => difference is null)} of {differences.Length} match");
            if (Array.FindIndex(differences, difference => difference is not null) is >= 0 and var first)
                failures.Add($"{group.Key} case {first}: {differences[first]}");
        }
        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }
}
