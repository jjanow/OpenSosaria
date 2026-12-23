using System.Text.Json;
using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

/// <summary>Runs a recorded case of tools/scripts/ultima4_title_replay.py and compares everything it did with the original.</summary>
internal sealed class Ultima4TitleReplay(JsonElement root)
{
    private readonly Ultima4Text text = new(root.GetProperty("text").Deserialize<Dictionary<string, string>>()!);
    private readonly Ultima4TitleRules rules = new(root.GetProperty("tables").Deserialize<Dictionary<string, byte[]>>()!);
    private readonly byte[] newParty = root.GetProperty("newParty").GetBytesFromBase64();

    private sealed class NoMoreKeysException : Exception;

    /// <summary>The first difference, or null.</summary>
    internal string? Run(JsonElement item)
    {
        var files = new Ultima4MemoryFiles(new() { ["PARTY.NEW"] = newParty });
        var idle = item.GetProperty("idle").GetInt32();
        int looks = idle, waiting = item.GetProperty("keys").GetArrayLength(), seconds = 0;
        Ultima4TitleSession session = null!;
        session = new Ultima4TitleSession(files, text, rules, new Ultima4Random(item.GetProperty("random").GetBytesFromBase64()))
        {
            Speed = item.GetProperty("speed").GetInt32(),
            Clock = () => seconds++ % 60,
            KeyIsThere = KeyIsThere,
            ReportsMoments = true
        };
        foreach (var key in item.GetProperty("keys").EnumerateArray())
            session.Press(key.GetUInt16());
        List<Ultima4Event> events = [];
        try
        {
            session.Start(() => session.RunRoutine(item.GetProperty("routine").GetString()!));
            while (session.Waiting != Ultima4TitleWait.None)
            {
                events.AddRange(session.TakeEvents());
                session.Continue();
            }
        }
        catch (NoMoreKeysException)
        {
        }
        events.AddRange(session.TakeEvents());
        var ours = events.Where(value => value is not Ultima4TitleMomentEvent).Select(Describe).ToList();
        var theirs = item.GetProperty("events").EnumerateArray().Where(line => line[0].GetString() is not ("pause" or "screen"))
            .Select(line => string.Join(' ', line.EnumerateArray())).ToList();
        for (var i = 0; i < Math.Max(ours.Count, theirs.Count); i++)
            if (i >= ours.Count || i >= theirs.Count || ours[i] != theirs[i])
                return $"event {i} of {theirs.Count}: original {theirs.ElementAtOrDefault(i) ?? "none"}, ours {ours.ElementAtOrDefault(i) ?? "none"}" +
                    $"; before it {string.Join(" | ", theirs.Take(i).TakeLast(3))}";
        var written = item.GetProperty("written").Deserialize<Dictionary<string, byte[]>>()!;
        foreach (var name in new[] { "PARTY.SAV", "MONSTERS.SAV" })
            if (Bytes(name, written.GetValueOrDefault(name, []), files.Files.GetValueOrDefault(name, [])) is { } difference)
                return difference;
        return Bytes("random", item.GetProperty("after").GetBytesFromBase64(), session.Random.Snapshot());

        bool KeyIsThere()
        {
            if (session.KeysWaiting != waiting)
                (waiting, looks) = (session.KeysWaiting, idle);
            if (looks == 0 && waiting == 0)
                throw new NoMoreKeysException();
            return looks == 0 || looks-- < 0;
        }
    }

    private static string? Bytes(string name, byte[] expected, byte[] actual)
    {
        if (expected.Length != actual.Length)
            return $"{name}: original {expected.Length} bytes, ours {actual.Length}";
        var at = expected.AsSpan().CommonPrefixLength(actual);
        return at == expected.Length ? null : $"{name} at {at}: original {expected[at]:X2}, ours {actual[at]:X2}";
    }

    private static string Describe(Ultima4Event value) => value switch
    {
        Ultima4TextEvent text => $"text {text.Row} {text.Column} {(int)text.Text[0]}",
        Ultima4SoundEvent => "beep",
        Ultima4FlowTileEvent flow => $"flow {flow.Tile}",
        Ultima4FlickerTilesEvent => "flicker",
        Ultima4TitlePictureEvent picture => $"picture {picture.File}",
        Ultima4TitleCopyEvent copy =>
            $"copy {copy.File} {copy.Width} {copy.Rows} {copy.FromColumn} {copy.FromRow} {copy.Row} {copy.Column}",
        Ultima4TitleDissolveEvent copy =>
            $"dissolve {copy.File} {copy.Width} {copy.Rows} {copy.FromColumn} {copy.FromRow} {copy.Row} {copy.Column} {copy.Step}",
        Ultima4TitlePointEvent point => $"point {point.Row} {point.Column} {point.Colour}",
        Ultima4TitleViewEvent { IntoPicture: { } file } view => $"view-into {Convert.ToHexStringLower(view.Tiles)} {file}",
        Ultima4TitleViewEvent view => $"view {Convert.ToHexStringLower(view.Tiles)} ",
        Ultima4TitleClearEvent { InsideFrame: true } => "clear-menu",
        Ultima4TitleClearEvent { FirstRow: 0 } => "clear",
        Ultima4TitleClearEvent => "clear-text",
        _ => value.ToString()
    };
}

/// <summary>Needs OPENSOSARIA_U4_TITLE_REPLAY, the output of tools/scripts/ultima4_title_replay.py.</summary>
public sealed class Ultima4TitleReplayTests
{
    [Fact]
    public void Title_AgreesWithTheOriginal()
    {
        var path = Environment.GetEnvironmentVariable("OPENSOSARIA_U4_TITLE_REPLAY");
        if (string.IsNullOrEmpty(path))
            return;
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var replay = new Ultima4TitleReplay(document.RootElement);
        var cases = document.RootElement.GetProperty("cases").EnumerateArray().ToList();
        var failures = cases.Select((item, i) => (item, i, difference: replay.Run(item))).Where(run => run.difference is not null).ToList();
        Assert.True(failures.Count == 0, $"{failures.Count} of {cases.Count} differ:\n" + string.Join('\n',
            failures.Take(8).Select(run => $"case {run.i} {run.item.GetProperty("routine")} ({run.item.GetProperty("end")}): {run.difference}")));
    }
}
