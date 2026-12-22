using System.Reflection;
using System.Text.Json;

namespace OpenSosaria.Core.Tests;

/// <summary>
/// Compares fights, spells and dungeon visits with what tools/scripts/ultima3_battle_replay.py recorded from the
/// player's own program. Without OPENSOSARIA_ULTIMA3_BATTLE_CASES (one file, or several with a colon between) it does nothing.
/// </summary>
public sealed class Ultima3BattleReplayTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private sealed record Recorded(string How, int KeysLeft, string Party, string Random, byte X, byte Y, byte Light, byte Level,
        byte Negate, byte Facing, string Upkeep, int Cards, string? Map, string? Dungeon, string? Field, string? Screen);
    private sealed record Case(string Kind, byte X, byte Y, byte Negate, bool Sound, bool Edgeless, byte Light, byte Level, byte Facing, int Cards, string Random, int Slot,
        int Member, Dictionary<string, string> Files, ushort[] Keys, string[] Events, Recorded Result);
    private sealed record Cases(Dictionary<string, string> Text, Dictionary<string, string> Tables, Dictionary<string, string> Files,
        Case[] All);

    private sealed record WrittenEvent(string Name) : Ultima3Event;

    private sealed class Disk(Dictionary<string, byte[]> content) : IUltima3Files
    {
        public Ultima3Session? Session { get; set; }
        public byte[] Read(string name) => content[name];
        public void Write(string name, ReadOnlySpan<byte> data)
        {
            content[name] = data.ToArray();
            Get<Queue<Ultima3Event>>(Session!, "events").Enqueue(new WrittenEvent(name));
        }
    }

    [Fact]
    public void Play_matches_the_players_own_program()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_ULTIMA3_BATTLE_CASES") is not { Length: > 0 } paths)
            return;
        var failures = new List<string>();
        var total = 0;
        foreach (var path in paths.Split(':'))
        {
            var json = File.ReadAllText(path).Replace("\"Cases\":", "\"All\":");
            var cases = JsonSerializer.Deserialize<Cases>(json)!;
            for (var i = 0; i < cases.All.Length; i++, total++)
                if (Compare(cases, cases.All[i]) is { } difference)
                    failures.Add($"{cases.All[i].Kind} {i}: {difference}");
        }
        Assert.True(failures.Count == 0, $"{failures.Count} of {total} differ.\n{string.Join('\n', failures.Take(12))}");
    }

    private static string? Compare(Cases cases, Case expected)
    {
        if (expected.Kind == "view")
            return CompareView(cases, expected);
        var session = Prepare(cases, expected);
        var played = new List<string>();
        var how = "wait";
        var left = expected.Keys.Length;
        try
        {
            session.Start(() => Routine(session, expected));
            Take(session, played);
            if (expected.Kind == "dungeon")
            {
                Set(session, "torchTurns", expected.Light);
                Set(session, "Level", expected.Level);
            }
            foreach (var key in expected.Keys)
            {
                if (Finished(session))
                    break;
                session.Press(key);
                left--;
                Take(session, played);
            }
        }
        catch (Exception error)
        {
            return $"{error.GetType().Name} {error.Message} {error.StackTrace?.Split('\n').FirstOrDefault(line => line.Contains("Ultima3Session"))}";
        }
        if (session.Ended && expected.Kind != "insert")
            how = "lost";
        else if (Finished(session))
            how = expected.Result.How == "lost" && session.Ended ? "lost" : "end";
        // Where the original moves a creature to a place left over in memory, or hangs, ours goes its own way.
        var parted = expected.Result.How is "leftover" or "hung";
        for (var i = 0; i < (parted ? expected.Events.Length : Math.Max(played.Count, expected.Events.Length)); i++)
        {
            var (ours, theirs) = (played.ElementAtOrDefault(i), expected.Events.ElementAtOrDefault(i));
            if (parted && i == expected.Events.Length - 1 && ours?.StartsWith(theirs!) == true)
                continue;
            if (ours != theirs)
                return $"event {i} of {expected.Events.Length}: ours {Show(ours)} original {Show(theirs)} after {string.Join(" | ", played.Take(i).TakeLast(5).Select(Show))}";
        }
        if (parted)
            return null;
        var result = expected.Result;
        if (how != result.How || left != result.KeysLeft)
            return $"outcome: ours {how} {left} original {result.How} {result.KeysLeft}";
        return Differ("party", session.Party.ToFile(), result.Party) ?? Differ("random", session.Random.Snapshot(), result.Random) ??
            Differ("position", [session.X, session.Y, session.Level, Get<byte>(session, "negatedTurns")],
                Convert.ToBase64String([result.X, result.Y, result.Level, result.Negate])) ??
            Differ("upkeep", [Get<byte>(session, "upkeepCount"), Get<byte>(session, "healingCount")], result.Upkeep) ??
            (expected.Kind == "dungeon" && how != "end" ? Differ("light and facing", [session.Light, session.Facing],
                Convert.ToBase64String([result.Light, result.Facing])) : null) ??
            (expected.Kind == "insert" && Get<int>(session, "cardsInserted") != result.Cards ? "cards" : null) ??
            (result.Map is null ? null : Differ("map", Get<Ultima3Map>(session, "map").ToFile(), result.Map)) ??
            (result.Dungeon is null ? null :
                Differ("dungeon", Get<Ultima3Dungeon>(session, "dungeon").Raw[..2048].ToArray(), result.Dungeon)) ??
            (result.Field is null ? null : DifferentField(session.Battlefield!, Convert.FromBase64String(result.Field)));
    }

    /// <summary>Paints the view on a CGA screen of 320 by 200 and compares all of it.</summary>
    private static string? CompareView(Cases cases, Case expected)
    {
        var art = new Ultima3DungeonArt(Convert.FromBase64String(cases.Files["DUNGEON.DAT"]));
        var view = art.View(new Ultima3Dungeon(Convert.FromBase64String(expected.Files["D.ULT"])), expected.Level, expected.X,
            expected.Y, expected.Facing);
        var screen = new byte[0x4000];
        view.Paint((x, y, set) =>
        {
            ref var cell = ref screen[(y & 1) * 0x2000 + (y >> 1) * 80 + (x >> 2)];
            var mask = (byte)(0xC0 >> (x & 3) * 2);
            cell = (byte)(set ? cell | mask : cell & ~mask);
        });
        using var stream = new System.IO.Compression.ZLibStream(new MemoryStream(Convert.FromBase64String(expected.Result.Screen!)),
            System.IO.Compression.CompressionMode.Decompress);
        var original = new byte[screen.Length];
        stream.ReadExactly(original);
        return Differ("screen", screen, Convert.ToBase64String(original));
    }

    private static Task Routine(Ultima3Session session, Case expected) => expected.Kind switch
    {
        "fight" => Call(session, "StartCombat", expected.Slot),
        "cast" => Call(session, "CastCommand"),
        "dungeon" => Call(session, "RunDungeon", "D.ULT"),
        "insert" => Call(session, "InsertCard", session.Party.Members[expected.Member]),
        _ => throw new ArgumentOutOfRangeException(nameof(expected))
    };

    private static Ultima3Session Prepare(Cases cases, Case expected)
    {
        var files = cases.Files.Concat(expected.Files).ToDictionary(file => file.Key, file => Convert.FromBase64String(file.Value));
        var disk = new Disk(files);
        var session = new Ultima3Session(disk, new Ultima3Text(cases.Text),
            new Ultima3Random(Convert.FromBase64String(expected.Random)),
            new Ultima3Rules(cases.Tables.ToDictionary(table => table.Key, table => Convert.FromBase64String(table.Value)))) { PlaysAsProgram = true };
        Set(session, "map", new Ultima3Map(files["MAP"]));
        Set(session, "X", expected.X);
        Set(session, "Y", expected.Y);
        Set(session, "negatedTurns", expected.Negate);
        Set(session, "SoundOn", expected.Sound);
        Set(session, "edgeless", expected.Edgeless);
        Set(session, "cardsInserted", expected.Cards);
        disk.Session = session;
        return session;
    }

    private static bool Finished(Ultima3Session session) => Get<Task>(session, "running").IsCompleted || session.Ended;

    private static void Take(Ultima3Session session, List<string> played)
    {
        foreach (var value in session.TakeEvents())
        {
            if (value is Ultima3DelayEvent or Ultima3MoonsEvent or Ultima3BlankEvent)
                continue;
            var shown = value switch
            {
                Ultima3TextEvent text => "T:" + text.Text,
                Ultima3SoundEvent sound => $"S:{sound.Cue:X2}:{(sound.Cue == 0xF5 ? sound.Argument & 15 : sound.Argument):X4}",
                Ultima3StatusEvent => "status",
                Ultima3MarkMemberEvent mark => $"M:{mark.Member}",
                Ultima3FlashMemberEvent flash => $"F:{flash.Member}",
                Ultima3InvertViewEvent => "invert",
                Ultima3ClearViewEvent => "clear",
                Ultima3FrameEvent => "frame",
                Ultima3ForgetKeysEvent => "forget",
                Ultima3PlanEvent => "plan",
                WrittenEvent file => "W:" + file.Name,
                Ultima3PictureEvent picture => "P:" + picture.File,
                Ultima3ViewEvent view => "D:" + Convert.ToBase64String([.. view.Tiles]),
                Ultima3DungeonHeaderEvent header => $"H:{header.Level}:{header.Facing}",
                Ultima3DungeonViewEvent view => $"V:{(view.View is null ? 0 : 1)}",
                Ultima3PlacedTextEvent text => $"A:{text.Column}:{text.Row}:{text.Text}",
                Ultima3ViewPatternEvent pattern => $"X:{pattern.Odd:X2}{pattern.Even:X2}",
                _ => value.ToString()
            };
            if (shown.StartsWith("T:") && played.Count > 0 && played[^1].StartsWith("T:"))
                played[^1] += shown[2..];
            else if (shown != "T:")
                played.Add(shown);
        }
    }

    private static string Show(string? value) => value is null ? "nothing" : value.StartsWith("D:") ?
        "D:" + Convert.ToHexString(Convert.FromBase64String(value[2..])) : value.Replace("\n", "\\n").Replace("\b", "\\b");

    private static string? Differ(string what, ReadOnlySpan<byte> ours, string original)
    {
        var theirs = Convert.FromBase64String(original);
        if (ours.SequenceEqual(theirs))
            return null;
        var places = new List<string>();
        for (var i = 0; i < theirs.Length && places.Count < 8; i++)
            if (ours[i] != theirs[i])
                places.Add($"{i:X}: {ours[i]:X2} not {theirs[i]:X2}");
        return $"{what} {string.Join(", ", places)}";
    }

    private static string? DifferentField(Ultima3Battlefield field, byte[] original)
    {
        if (Differ("field cells", [.. field.Cells], Convert.ToBase64String(original.AsSpan(0, 121))) is { } cells)
            return cells;
        for (var i = 0; i < 8; i++)
        {
            var creature = field.Creatures[i];
            if (creature.HitPoints != original[0x98 + i] || creature.HitPoints != 0 &&
                (creature.X != original[0x80 + i] || creature.Y != original[0x88 + i] || creature.Ground != original[0x90 + i]))
                return $"creature {i}";
        }
        for (var i = 0; i < 4; i++)
            if (field.Members[i].X != original[0xA0 + i] || field.Members[i].Y != original[0xA4 + i])
                return $"member {i}";
        return null;
    }

    private static Task Call(object target, string name, params object[] arguments) =>
        (Task)typeof(Ultima3Session).GetMethod(name, Any)!.Invoke(target, arguments)!;

    private static T Get<T>(object target, string name) => (T)(typeof(Ultima3Session).GetField(name, Any)?.GetValue(target) ??
        typeof(Ultima3Session).GetProperty(name, Any)!.GetValue(target))!;

    private static void Set(object target, string name, object value)
    {
        if (typeof(Ultima3Session).GetField(name, Any) is { } field)
            field.SetValue(target, value);
        else
            typeof(Ultima3Session).GetProperty(name, Any)!.SetValue(target, value);
    }
}
