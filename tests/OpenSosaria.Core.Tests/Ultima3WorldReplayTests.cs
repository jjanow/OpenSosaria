using System.Reflection;
using System.Text.Json;
using OpenSosaria.Core;
using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>
/// Compares the world rules with recorded runs of the DOS program. Make the file with
/// tools/scripts/ultima3_world_replay.py and name it in OPENSOSARIA_U3_WORLD_REPLAY. It holds the player's data and
/// is never committed.
/// </summary>
public class Ultima3WorldReplayTests(ITestOutputHelper output)
{
    private const string FileVariable = "OPENSOSARIA_U3_WORLD_REPLAY";
    // Fields the session keeps to itself, by the names the script uses.
    private static readonly (string Name, string Field)[] Counters =
    [
        ("negated", "negatedTurns"), ("windCount", "windCount"), ("cards", "cardsInserted"), ("upkeep", "upkeepCount"),
        ("healing", "healingCount"), ("drift", "whirlpoolCount")
    ];

    [Fact]
    public void RecordedTurnsMatch()
    {
        var path = Environment.GetEnvironmentVariable(FileVariable);
        if (string.IsNullOrEmpty(path))
            return;
        using var stream = File.OpenRead(path);
        using var replay = JsonDocument.Parse(stream);
        var root = replay.RootElement;
        var text = new Ultima3Text(root.GetProperty("text").Deserialize<Dictionary<string, string>>()!);
        var rules = new Ultima3Rules(root.GetProperty("tables").Deserialize<Dictionary<string, byte[]>>()!);
        var files = root.GetProperty("files").Deserialize<Dictionary<string, byte[]>>()!;
        var failures = new Dictionary<string, (int Count, string First)>();
        var totals = new SortedDictionary<string, int>();
        foreach (var item in root.GetProperty("cases").EnumerateArray())
        {
            var group = item.GetProperty("group").GetString()!;
            totals[group] = totals.GetValueOrDefault(group) + 1;
            string? difference;
            try
            {
                difference = Compare(item, text, rules, files);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                difference = error.ToString();
            }
            if (difference is null)
                continue;
            var known = failures.GetValueOrDefault(group);
            failures[group] = (known.Count + 1, known.First ?? $"case {item.GetProperty("id")}: {difference}");
        }
        foreach (var (group, count) in totals)
            output.WriteLine($"{group}: {count - failures.GetValueOrDefault(group).Count} of {count} match");
        Assert.True(failures.Count == 0, string.Join('\n', failures.Select(entry => $"{entry.Key} ({entry.Value.Count}): {entry.Value.First}")));
    }

    private static string? Compare(JsonElement item, Ultima3Text text, Ultima3Rules rules, Dictionary<string, byte[]> disk)
    {
        var fields = item.GetProperty("fields");
        var files = new Recorder(new(disk));
        foreach (var file in item.GetProperty("files").EnumerateObject())
            files.Disk[file.Name] = file.Value.GetBytesFromBase64();
        files.Disk["PARTY.ULT"] = item.GetProperty("party").GetBytesFromBase64();
        var session = new Ultima3Session(files, text, new Ultima3Random(item.GetProperty("random").GetBytesFromBase64()), rules)
        {
            PlaysAsProgram = true
        };
        files.Session = session;
        Set(session, "map", new Ultima3Map(item.GetProperty("map").GetBytesFromBase64()));
        foreach (var (name, field) in Counters)
            Set(session, field, fields.GetProperty(name).GetByte());
        Set(session, "creaturesWait", fields.GetProperty("waiting").GetByte() == 0xFF);
        Set(session, "edgeless", fields.GetProperty("edgeless").GetByte() == 0xFF);
        typeof(Ultima3Session).GetProperty("X")!.SetValue(session, fields.GetProperty("x").GetByte());
        typeof(Ultima3Session).GetProperty("Y")!.SetValue(session, fields.GetProperty("y").GetByte());
        typeof(Ultima3Session).GetProperty("SoundOn")!.SetValue(session, fields.GetProperty("sound").GetByte() != 0);
        typeof(Ultima3Session).GetProperty("Wind")!.SetValue(session, (Ultima3Wind)fields.GetProperty("wind").GetByte());

        var end = item.GetProperty("end").GetString();
        try
        {
            if (item.GetProperty("kind").GetString() == "tick")
            {
                Set(session, "<Waiting>k__BackingField", Ultima3Wait.Command);
                for (var i = item.GetProperty("ticks").GetInt32(); i > 0; i--)
                {
                    session.Drift();
                    session.TurnWind();
                }
            }
            else
            {
                session.Start(session.RunWorld);
                foreach (var key in item.GetProperty("keys").EnumerateArray())
                {
                    if (session.Waiting == Ultima3Wait.None)
                        break;
                    session.Press(key.GetUInt16());
                }
            }
        }
        // A recording ends at the first line of a fight or of the ending, whose text it leaves out, or at the dungeon's file.
        catch (Exception stop) when (end is "combat" && stop.Message.Contains("'combat-start'", StringComparison.Ordinal) ||
            end is "won" && stop.Message.Contains("'ending-won'", StringComparison.Ordinal) ||
            stop is NotSupportedException && (end is "combat" or "dungeon" or "won"))
        {
            if (end == "combat")
                for (var slot = 0; slot < Ultima3Map.CreatureCount; slot++)
                    if (session.Map.CreatureTiles[slot] is 0x48 or 0x4C)
                        session.Map.CreatureFlags[slot] = Ultima3Map.Hostile;
        }
        files.Drain();

        var expected = item.GetProperty("events").EnumerateArray().Select(entry => entry.GetString()!).ToList();
        var actual = files.Events;
        // The combat's own heading and the dungeon's files belong to other routines.
        if (end is "combat" or "dungeon" && actual.Count > expected.Count)
            actual.RemoveRange(expected.Count, actual.Count - expected.Count);
        for (var i = 0; i < Math.Max(expected.Count, actual.Count); i++)
        {
            var (left, right) = (expected.ElementAtOrDefault(i), actual.ElementAtOrDefault(i));
            if (left != right)
                return $"event {i}: program {Show(left)}, engine {Show(right)}, end {end}, keys {item.GetProperty("keys")}";
        }
        if ((end == "out") != session.Ended && end != "won")
            return "the end of the game differs";
        var after = item.GetProperty("fieldsAfter");
        foreach (var (name, field) in Counters)
            if (Convert.ToInt32(Get(session, field)) != after.GetProperty(name).GetByte())
                return $"{name}: program {after.GetProperty(name)}, engine {Get(session, field)}";
        var state = new (string, int)[]
        {
            ("x", session.X), ("y", session.Y), ("level", session.Level), ("wind", (int)session.Wind),
            ("sound", session.SoundOn ? 0xFF : 0), ("waiting", (bool)Get(session, "creaturesWait")! ? 0xFF : 1),
            ("edgeless", (bool)Get(session, "edgeless")! ? 0xFF : 0)
        };
        foreach (var (name, value) in state)
            if (value != after.GetProperty(name).GetByte())
                return $"{name}: program {after.GetProperty(name)}, engine {value}";
        return Bytes("random", item.GetProperty("randomAfter").GetBytesFromBase64(), session.Random.Snapshot())
            ?? Bytes("party", item.GetProperty("partyAfter").GetBytesFromBase64(), session.Party.ToFile())
            ?? Bytes("map", item.GetProperty("mapAfter").GetBytesFromBase64(), session.Map.ToFile())
            ?? item.GetProperty("written").EnumerateObject().Select(file =>
                Bytes(file.Name, file.Value.GetBytesFromBase64(), files.Disk[file.Name])).FirstOrDefault(found => found is not null);
    }

    private static string? Bytes(string name, byte[] program, byte[] engine)
    {
        for (var i = 0; i < program.Length; i++)
            if (program[i] != engine[i])
                return $"{name} byte {i:X}: program {program[i]:X2}, engine {engine[i]:X2}";
        return null;
    }

    private static string Show(string? value) => value is null ? "nothing" : JsonSerializer.Serialize(value);

    private static FieldInfo Field(string name) =>
        typeof(Ultima3Session).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException(name);

    private static object? Get(Ultima3Session session, string name) => Field(name).GetValue(session);
    private static void Set(Ultima3Session session, string name, object value)
    {
        var field = Field(name);
        field.SetValue(session, field.FieldType == typeof(int) ? Convert.ToInt32(value) : value);
    }

    /// <summary>Keeps files in memory and turns events into the notes the script makes.</summary>
    private sealed class Recorder(Dictionary<string, byte[]> disk) : IUltima3Files
    {
        public Dictionary<string, byte[]> Disk { get; } = disk;
        public List<string> Events { get; } = [];
        public Ultima3Session? Session { get; set; }

        /// <summary>The recording stops where a fight or a dungeon starts, so their files end the case here too.</summary>
        public byte[] Read(string name) => name.StartsWith("CNFLCT-", StringComparison.Ordinal) ||
            Disk[name].Length == Ultima3Dungeon.Length ? throw new NotSupportedException(name) : Disk[name];

        public void Write(string name, ReadOnlySpan<byte> content)
        {
            Drain();
            Disk[name] = content.ToArray();
            Events.Add("W" + name);
        }

        public void Drain()
        {
            const byte transition = 0xFD;
            foreach (var value in Session!.TakeEvents())
                if (value is Ultima3MoonsEvent or Ultima3BlankEvent)
                    continue; // Ultima3PlayReplayTests sees these on the screen.
                else if (value is Ultima3TextEvent { Text: var added } && Events.Count > 0 && Events[^1][0] == 'T')
                    Events[^1] += added;
                else
                    Events.Add(value switch
                    {
                        Ultima3TextEvent text => "T" + text.Text,
                        Ultima3SoundEvent sound => $"S{sound.Cue:X2}{(sound.Cue == transition ? sound.Argument : 0):X4}",
                        Ultima3ViewEvent view => "V" + Convert.ToBase64String([.. view.Tiles]),
                        Ultima3StatusEvent => "A",
                        Ultima3FlashMemberEvent flash => $"F{flash.Member}",
                        Ultima3MarkMemberEvent mark => $"M{mark.Member}",
                        Ultima3InvertViewEvent => "N",
                        Ultima3ClearViewEvent => "C",
                        Ultima3ForgetKeysEvent => "K",
                        Ultima3FrameEvent => "R",
                        Ultima3PlanEvent => "P",
                        Ultima3DelayEvent => "D",
                        Ultima3PictureEvent picture => "I" + picture.File,
                        _ => value.ToString()
                    });
        }
    }
}
