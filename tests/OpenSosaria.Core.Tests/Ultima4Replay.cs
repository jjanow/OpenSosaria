using System.Text.Json;
using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

/// <summary>Files in memory. What a session writes replaces them.</summary>
internal sealed class Ultima4MemoryFiles(Dictionary<string, byte[]> files) : IUltima4Files
{
    internal Dictionary<string, byte[]> Files { get; } = files;
    internal Action<string>? Written { get; set; }
    public byte[] Read(string name) => Files.TryGetValue(name, out var file) ? [.. file] : throw new FileNotFoundException(name);
    public void Write(string name, ReadOnlySpan<byte> content)
    {
        Files[name] = content.ToArray();
        Written?.Invoke(name);
    }
}

/// <summary>
/// Runs a recorded case of tools/scripts/ultima4_machine.py in a session and compares everything it did with the original:
/// characters, driver calls, sounds, views, the party, objects, cells and the random generator.
/// </summary>
internal sealed class Ultima4Replay(JsonElement root)
{
    private readonly Ultima4Text text = new(root.GetProperty("text").Deserialize<Dictionary<string, string>>()!);
    private readonly Ultima4Rules rules = new(root.GetProperty("tables").Deserialize<Dictionary<string, byte[]>>()!);

    /// <summary>The files besides the party and objects. WORLD.MAP is needed.</summary>
    internal Dictionary<string, byte[]> Disk { get; } = root.TryGetProperty("files", out var files) ?
        files.Deserialize<Dictionary<string, byte[]>>()! : new() { ["WORLD.MAP"] = root.GetProperty("world").GetBytesFromBase64() };

    /// <summary>
    /// Answers for routines that the case does not run, as the script does: with an event, or null to run the routine. It may
    /// throw <see cref="Ultima4ReplayStop"/> where the recording stops.
    /// </summary>
    internal Func<Ultima4Session, string, int, Ultima4Event?>? StandIn { get; init; }
    private Ultima4MemoryFiles files = null!;
    private readonly List<string> written = [];

    /// <summary>The session as it was before the case.</summary>
    internal Ultima4Session Load(JsonElement item)
    {
        var before = item.GetProperty("before");
        var disk = new Dictionary<string, byte[]>(Disk)
        {
            ["PARTY.SAV"] = before.GetProperty("party").GetBytesFromBase64(),
            ["MONSTERS.SAV"] = before.GetProperty("objects").GetBytesFromBase64()
        };
        if (item.TryGetProperty("disk", out var own))
            foreach (var file in own.EnumerateObject())
                disk[file.Name] = file.Value.GetBytesFromBase64();
        files = new Ultima4MemoryFiles(disk) { Written = name => written.Add(name) };
        written.Clear();
        Ultima4Session session = null!;
        session = new Ultima4Session(files, text, rules,
            new Ultima4Random(before.GetProperty("random").GetBytesFromBase64()))
        {
            PlaysAsProgram = true,
            StandIn = StandIn is null ? null : (routine, argument) => StandIn(session, routine, argument),
            TicksPerSecond = 1,
            // The music of another edition changes nothing that the program does.
            ReportsMusic = true,
            Speed = item.GetProperty("speed").GetUInt16(),
            Scene = (Ultima4Scene)before.GetProperty("scene").GetInt32(),
            Wind = before.GetProperty("wind").GetInt32(),
            Aura = before.GetProperty("aura").GetByte(),
            AuraTurns = before.GetProperty("auraTurns").GetUInt16(),
            SoundOn = before.GetProperty("sound").GetInt32() != 0,
            HasLineOfSight = before.GetProperty("sight").GetInt32() != 0,
            Row = before.GetProperty("row").GetInt32(),
            Column = before.GetProperty("column").GetInt32()
        };
        session.PrepareMoonGate();
        session.LoadSurroundings();
        before.GetProperty("cells").GetBytesFromBase64().CopyTo(session.Cells, 0);
        if (session.Scene == Ultima4Scene.Building)
            session.Local = (session.Party.X, session.Party.Y);
        if (item.TryGetProperty("moons", out var moons) && moons.ValueKind == JsonValueKind.Array)
            session.MoonSteps = (moons[0].GetByte(), moons[1].GetByte(), moons[2].GetByte());
        return session;
    }

    /// <summary>Runs the routine with the case's keys and tells the first difference, or null.</summary>
    internal string? Run(JsonElement item, Ultima4Session session, Func<Task> routine)
    {
        try
        {
            Play(item, session, routine);
        }
        catch (Ultima4ReplayStop stop)
        {
            return item.GetProperty("end").GetString() == stop.Message ? CompareEvents(item, session) ?? CompareState(item, session) :
                $"ours stops at '{stop.Message}'";
        }
        catch (Ultima4Session.TurnsRestart)
        {
            // Outside the main loop a recording ends where the turns would begin again.
            var end = item.GetProperty("end").GetString();
            if (end != "restart")
                return $"the original ended with '{end}', ours begins the turns again";
        }
        return Difference(item, session);
    }

    /// <summary>Looks at the keyboard in vain. A plain pause does not look, so it passes besides.</summary>
    private static void Idle(Ultima4Session session, int looks)
    {
        for (; ; looks--)
        {
            while (session.Waiting == Ultima4Wait.Delay && !session.DelayEndsOnKey)
                session.Tick();
            if (looks <= 0 || session.Waiting == Ultima4Wait.None)
                return;
            var isCommand = session.Waiting == Ultima4Wait.Command;
            // After a command that nobody gave the main loop looks once more (19c2), before the turn passes.
            if (session.TickEndsWait(1) && isCommand)
                looks--;
        }
    }

    private static void Play(JsonElement item, Ultima4Session session, Func<Task> routine)
    {
        session.Start(routine);
        var idle = item.GetProperty("idle").GetInt32();
        foreach (var key in item.GetProperty("keys").EnumerateArray())
        {
            Idle(session, idle);
            while (session.Waiting == Ultima4Wait.Delay)
                if (session.DelayEndsOnKey)
                    session.CutDelay();
                else
                    session.Tick();
            if (session.Waiting == Ultima4Wait.None)
                break;
            session.Press(key.GetUInt16());
        }
        while (session.Waiting == Ultima4Wait.Delay && !session.DelayEndsOnKey)
            session.Tick();
        // Without more keys the recording stops in the next wait, at the look that would have found one.
        if (session.Waiting != Ultima4Wait.None && item.GetProperty("end").GetString() == "keys")
        {
            Idle(session, idle);
            session.Look();
        }
        while (session.Waiting == Ultima4Wait.Delay && item.GetProperty("end").GetString() != "keys")
            session.Tick();
    }

    private string? Difference(JsonElement item, Ultima4Session session)
    {
        var end = item.GetProperty("end").GetString();
        if ((end == "keys") == (session.Waiting == Ultima4Wait.None))
            return $"the original ended with '{end}', ours waits for {session.Waiting}; {CompareEvents(item, session)}";
        return CompareEvents(item, session) ?? CompareState(item, session);
    }

    // Driver call 1E, as the recordings write it.
    private const string BlinkingPoint = "O 30";

    private static string? CompareEvents(JsonElement item, Ultima4Session session)
    {
        var ours = session.TakeEvents().Select(Describe).Where(line => line.Length > 0).ToList();
        // The party's mark on the map from above blinks with each look at the keyboard. The client does that by itself.
        var theirs = item.GetProperty("events").EnumerateArray().Select(Describe).Where(line => line != BlinkingPoint).ToList();
        // A recording has either whole views or short digests of them.
        if (theirs.Any(line => line.StartsWith("V #", StringComparison.Ordinal)))
            ours = [.. ours.Select(line => line.StartsWith("V ", StringComparison.Ordinal) ?
                Ultima4FightReplay.Digest(Convert.FromHexString(line.AsSpan(2))) : line)];
        for (var i = 0; i < Math.Max(ours.Count, theirs.Count); i++)
            if (i >= ours.Count || i >= theirs.Count || ours[i] != theirs[i])
                return $"event {i}: original {theirs.ElementAtOrDefault(i) ?? "none"}, ours {ours.ElementAtOrDefault(i) ?? "none"}" +
                    $"; before it {string.Join(" | ", theirs.Take(i).TakeLast(3))}";
        return null;
    }

    private string? CompareState(JsonElement item, Ultima4Session session)
    {
        var after = item.GetProperty("after");
        return Bytes("random", session.Random.Snapshot()) ?? Bytes("party", session.Party.ToFile()) ??
            Bytes("objects", session.Objects.ToFile()) ?? Bytes("cells", session.Cells) ??
            Number("scene", (int)session.Scene) ?? Number("wind", session.Wind) ?? Number("aura", session.Aura) ??
            Number("auraTurns", session.AuraTurns) ?? Number("row", session.Row) ?? Number("column", session.Column) ??
            Files();

        string? Files()
        {
            if (!item.TryGetProperty("written", out var expected))
                return null;
            var theirs = expected.EnumerateObject().ToDictionary(file => file.Name, file => file.Value.GetBytesFromBase64());
            if (!written.ToHashSet().SetEquals(theirs.Keys))
                return $"files: original {string.Join(' ', theirs.Keys)}, ours {string.Join(' ', written)}";
            var different = theirs.Keys.FirstOrDefault(name => !theirs[name].SequenceEqual(files.Read(name)));
            return different is null ? null : $"file {different} differs";
        }

        string? Bytes(string name, byte[] actual)
        {
            var expected = after.GetProperty(name).GetBytesFromBase64();
            var at = expected.AsSpan().CommonPrefixLength(actual);
            return at == expected.Length ? null : $"{name} at {at}: original {expected[at]:X2}, ours {actual[at]:X2}";
        }

        string? Number(string name, int actual) => after.GetProperty(name).GetInt32() is var expected && expected == actual ? null :
            $"{name}: original {expected}, ours {actual}";
    }

    private static string Describe(JsonElement item)
    {
        var kind = item[0].GetString();
        return kind == "V" ? "V " + item[1].GetString() : kind + " " + string.Join(' ', item.EnumerateArray().Skip(1));
    }

    private static string Describe(Ultima4Event value) => value switch
    {
        Ultima4TextEvent text => $"C {text.Row} {text.Column} {(int)text.Text[0]}",
        Ultima4ScrollEvent => "O 16",
        Ultima4InvertViewEvent => "O 18",
        Ultima4ClearViewEvent => "O 20",
        Ultima4InvertMemberEvent member => $"O 22 {member.Member}",
        Ultima4ClearPartyEvent => "O 26",
        Ultima4AnkhEvent => "O 38",
        Ultima4SoundEvent sound => $"S {sound.Cue} {sound.Argument & 0xFF}",
        Ultima4ViewEvent view => "V " + Convert.ToHexStringLower(view.Tiles),
        Ultima4FlowTileEvent or Ultima4PageEvent or Ultima4EndingPageEvent or Ultima4MusicEvent or Ultima4DoorEvent => "",
        Ultima4ShakeEvent => "K ",
        Ultima4PeerEvent => "P ",
        Ultima4PictureEvent picture => "Q " + (picture.Revealed ? "revealed" : picture.Name),
        Ultima4ActiveMarkEvent mark => $"M {mark.Row} {mark.Column}",
        Ultima4DungeonViewEvent view => "D " + string.Join(' ', view.Parts.Select(part => $"[{string.Join(", ", part.Arguments.Prepend(part.Operation))}]")),
        Ultima4ReplayMark mark => $"B {mark.Routine} {mark.Argument}",
        _ => value.ToString()
    };
}

/// <summary>What a replay reports instead of running a routine.</summary>
internal sealed record Ultima4ReplayMark(string Routine, int Argument) : Ultima4Event;

/// <summary>Ends a case where the recording stopped, for a reason in its own words.</summary>
internal sealed class Ultima4ReplayStop(string reason) : Exception(reason);
