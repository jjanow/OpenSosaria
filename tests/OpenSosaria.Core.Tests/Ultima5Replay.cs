using System.Security.Cryptography;
using System.Text.Json;
using OpenSosaria.Core;
using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>Files in memory. What a session writes replaces them.</summary>
internal sealed class Ultima5MemoryFiles(Dictionary<string, byte[]> files) : IUltima5Files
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
/// Runs recorded cases of tools/scripts/ultima5_cases.py in a session and compares everything they did with the original:
/// drawing, sounds, pauses, files written, the saved game, the map, the view, fighters and the random generators. The
/// recordings are in the directory named in OPENSOSARIA_U5_REPLAYS. They hold the player's data and are never committed.
/// </summary>
internal sealed class Ultima5Replay
{
    private readonly Ultima5Text text;
    private readonly Ultima5Rules rules;
    private readonly Dictionary<string, byte[]> disk;
    private Func<JsonElement, Dictionary<string, byte[]?>>? extraFiles;
    private Dictionary<string, (Action<Ultima5Session, byte[]> Put, Func<Ultima5Session, byte[]> Get)> blocks = [];

    private Ultima5Replay(JsonElement root)
    {
        text = new(root.GetProperty("text").Deserialize<Dictionary<string, string>>()!);
        rules = new(root.GetProperty("tables").Deserialize<Dictionary<string, byte[]>>()!) { PlaysAsProgram = true };
        disk = root.GetProperty("files").Deserialize<Dictionary<string, byte[]>>()!;
    }

    /// <summary>What Cases.dungeon_state of the scripts keeps.</summary>
    internal static readonly Dictionary<string, (Action<Ultima5Session, byte[]> Put, Func<Ultima5Session, byte[]> Get)> DungeonBlocks = new()
    {
        ["arena"] = ((session, bytes) => bytes.CopyTo(session.State.Arena), session => session.State.Arena.ToArray()),
        ["pictures"] = ((session, bytes) => session.Pictures = (Ultima5Session.DungeonPictures)bytes[0], session => [(byte)session.Pictures]),
        ["fountain"] = ((session, bytes) => session.FountainStep = bytes[0], session => [session.FountainStep]),
        ["step"] = ((session, bytes) => session.StepLoudness = bytes[0], session => [session.StepLoudness]),
        ["stepSounds"] = ((session, bytes) => session.StepSounds = bytes[0] != 0, session => [(byte)(session.StepSounds ? 1 : 0)]),
        ["flight"] = ((session, bytes) => session.FlightRecord = bytes, session => session.FlightRecord)
    };

    /// <summary>Starts a routine with the case's arguments. Its result is compared if it is not null.</summary>
    internal delegate Task<int?> Routine(Ultima5Session session, int[] arguments, JsonElement item);

    /// <summary>Runs all cases of a file, and fails with the first difference of each routine. Without the file it does nothing.</summary>
    /// <param name="extraFiles">Files that a case has of its own.</param>
    /// <param name="blocks">Ways to set and get the memory that the script names with Cases.state.</param>
    internal static void Check(string file, ITestOutputHelper output, Func<string, Routine> find,
        Dictionary<string, (Action<Ultima5Session, byte[]> Put, Func<Ultima5Session, byte[]> Get)>? blocks = null,
        Func<JsonElement, Dictionary<string, byte[]?>>? extraFiles = null)
    {
        var directory = Environment.GetEnvironmentVariable("OPENSOSARIA_U5_REPLAYS");
        var path = Path.Combine(directory ?? "", file);
        if (string.IsNullOrEmpty(directory) || !File.Exists(path))
        {
            output.WriteLine("skipped: no recording");
            return;
        }
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        var replay = new Ultima5Replay(document.RootElement) { blocks = blocks ?? [], extraFiles = extraFiles };
        var failures = new List<string>();
        foreach (var group in document.RootElement.GetProperty("cases").EnumerateArray().GroupBy(item => item.GetProperty("routine").GetString()!))
        {
            var routine = find(group.Key);
            var differences = group.AsParallel().AsOrdered().Select(item => replay.Run(item, routine)).ToArray();
            output.WriteLine($"{group.Key}: {differences.Count(difference => difference is null)} of {differences.Length} match");
            if (Array.FindIndex(differences, difference => difference is not null) is >= 0 and var first)
                failures.Add($"{group.Key} case {first}: {differences[first]}");
        }
        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    private string? Run(JsonElement item, Routine routine)
    {
        var written = new List<string>();
        var files = new Ultima5MemoryFiles(new(disk));
        foreach (var (name, content) in extraFiles?.Invoke(item) ?? [])
            if (content is not null)
                files.Files[name] = content;
        files.Written = name => written.Add(name + " " + Convert.ToHexStringLower(SHA1.HashData(files.Files[name])));
        var session = new Ultima5Session(files, text, rules, new Ultima5Random(0)) { Clock = () => new TimeOnly(12, 0), Adapter = (Ultima5Adapter)item.GetProperty("adapter").GetInt32() };
        Put(session, item.GetProperty("before"));
        foreach (var (name, ways) in blocks)
            ways.Put(session, Block(item.GetProperty("before"), name));
        var arguments = item.GetProperty("arguments").EnumerateArray().Select(value => value.GetInt32()).ToArray();
        int? result = null;
        var end = "return";
        try
        {
            session.Start(async () => result = await routine(session, arguments, item));
            var idle = item.GetProperty("idle").GetInt32();
            foreach (var key in item.GetProperty("keys").EnumerateArray())
            {
                Idle(session, idle);
                if (session.Waiting == Ultima5Wait.None)
                    break;
                session.Press(key.GetUInt16());
            }
            Idle(session, idle);
            if (session.Waiting != Ultima5Wait.None)
            {
                // The recording stops at a look that finds no key, after the cursor was drawn.
                session.ShowCursorOnly();
                end = "keys";
            }
            else if (session.IsOver)
                end = "exit";
            else if (session.HasEnded)
                end = "ended";
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return error.ToString();
        }
        if (CompareEvents(item.GetProperty("events"), session, written) is { } difference)
            return difference;
        if (item.GetProperty("end").GetString() is var theirs && theirs != end)
            return $"the original ended with '{theirs}', ours with '{end}'";
        if (result is { } ours && end == "return" && (ushort)ours != item.GetProperty("result").GetInt32())
            return $"the original's result was {item.GetProperty("result").GetInt32()}, ours {(ushort)ours}";
        return CompareState(item.GetProperty("after"), session) ?? blocks.Select(block =>
        {
            byte[] theirs = Block(item.GetProperty("after"), block.Key), own = block.Value.Get(session);
            return theirs.AsSpan().SequenceEqual(own) ? null : $"{block.Key}: the original has {Convert.ToHexString(theirs)}, ours {Convert.ToHexString(own)}";
        }).FirstOrDefault(difference => difference is not null);
    }

    private static void Idle(Ultima5Session session, int turns)
    {
        for (var i = 0; i < turns && session.Waiting != Ultima5Wait.None; i++)
            session.Tick();
    }

    private static byte[] Block(JsonElement state, string name) => state.GetProperty(name).GetBytesFromBase64();

    private static void Put(Ultima5Session session, JsonElement before)
    {
        var state = session.State;
        Block(before, "save").CopyTo(state.Save, 0);
        Block(before, "cells").CopyTo(state.Cells, 0);
        Block(before, "actors").CopyTo(state.Actors, 0);
        Block(before, "aside").CopyTo(state.Aside);
        Block(before, "view").CopyTo(state.View);
        Block(before, "shown").CopyTo(state.Shown);
        Block(before, "field").CopyTo(state.Field);
        Block(before, "frames").CopyTo(state.Frames);
        session.Random.State = Word(Block(before, "random"), 0);
        session.NoiseState = Word(Block(before, "noise"), 0);
        var beams = Block(before, "beams");
        for (var i = 0; i < 2; i++)
            state.Lamps[i] = ((short)Word(beams, i * 4), (short)Word(beams, i * 4 + 2));
        state.BeamStep = beams[8];
        var windows = Block(before, "windows");
        for (var i = 0; i < session.Windows.Length; i++)
        {
            var from = windows.AsSpan(i * 8, 8);
            var window = session.Windows[i];
            (window.Left, window.Top, window.Right, window.Bottom, window.Column, window.Row) = (from[0], from[1], from[2], from[3], from[4], from[5]);
            (window.Colour, window.Ground, window.Style) = ((byte)(from[6] & 15), (byte)(from[6] >> 4), (Ultima5Style)from[7]);
        }
        var writing = Block(before, "writing");
        (session.WindowNumber, session.Font, session.KeepsKeys) = (writing[0], writing[2], writing[6] == 0);
        var flags = Block(before, "flags");
        (session.SoundOn, session.PartyChanged) = (flags[0x12] != 0, flags[0x3E] != 0);
        session.SightChanged = Block(before, "drawAll")[0];
        session.AmbientStep = Block(before, "chimes")[0];
        session.TuneStep = Block(before, "tune")[0];
        session.FlickerStep = Block(before, "flicker")[0];
        var entries = Block(before, "entries");
        entries.AsSpan(0x00, 16).CopyTo(state.FoeEntryX);
        entries.AsSpan(0x10, 16).CopyTo(state.FoeEntryY);
        entries.AsSpan(0x20, 6).CopyTo(state.PartyEntryX);
        entries.AsSpan(0x28, 6).CopyTo(state.PartyEntryY);
        session.CursorStep = Block(before, "cursor")[0];
        session.DrawingColour = Block(before, "colour")[0];
    }

    private static ushort Word(byte[] bytes, int at) => (ushort)(bytes[at] | bytes[at + 1] << 8);

    private static string? CompareState(JsonElement after, Ultima5Session session)
    {
        var state = session.State;
        var windows = session.Windows.SelectMany(window => new[] { (byte)window.Left, (byte)window.Top, (byte)window.Right, (byte)window.Bottom,
            (byte)window.Column, (byte)window.Row, (byte)(window.Ground << 4 | window.Colour), (byte)window.Style }).ToArray();
        var beams = state.Lamps.SelectMany(lamp => new[] { lamp.X, lamp.Y }).SelectMany(value => BitConverter.GetBytes((short)value)).Append(state.BeamStep).ToArray();
        byte[] writing = Block(after, "writing"), flags = Block(after, "flags");
        return Compare("random", BitConverter.GetBytes(session.Random.State)) ?? Compare("noise", BitConverter.GetBytes(session.NoiseState)) ??
            Compare("save", state.Save, 0x55A6) ?? Compare("cells", state.Cells) ?? Compare("actors", state.Actors) ?? Compare("aside", state.Aside) ??
            Compare("view", state.View) ?? Compare("shown", state.Shown) ?? Compare("field", state.Field) ?? Compare("frames", state.Frames) ??
            Compare("windows", windows) ?? Compare("beams", beams) ?? Compare("drawAll", [session.SightChanged]) ??
            Compare("chimes", [session.AmbientStep]) ?? Compare("tune", [session.TuneStep]) ?? Compare("flicker", [session.FlickerStep]) ??
            Compare("entries", [.. state.FoeEntryX, .. state.FoeEntryY, .. state.PartyEntryX, 0, 0, .. state.PartyEntryY]) ??
            Compare("cursor", [session.CursorStep]) ?? Compare("colour", [(byte)session.DrawingColour, 0]) ??
            CompareOne("window", writing[0], session.WindowNumber) ?? CompareOne("font", writing[2], session.Font) ??
            CompareOne("buffer", writing[6] == 0 ? 1 : 0, session.KeepsKeys ? 1 : 0) ??
            CompareOne("sound", flags[0x12] != 0 ? 1 : 0, session.SoundOn ? 1 : 0) ??
            CompareOne("party changed", flags[0x3E] != 0 ? 1 : 0, session.PartyChanged ? 1 : 0);

        string? Compare(string name, ReadOnlySpan<byte> ours, int start = 0)
        {
            var theirs = Block(after, name);
            for (var i = 0; i < theirs.Length; i++)
                if (theirs[i] != ours[i])
                    return $"{name} at {start + i:x}: the original has {theirs[i]:x2}, ours {ours[i]:x2}";
            return null;
        }
        static string? CompareOne(string name, int theirs, int ours) => theirs == ours ? null : $"{name}: the original has {theirs}, ours {ours}";
    }

    private static string? CompareEvents(JsonElement events, Ultima5Session session, List<string> written)
    {
        var all = events.EnumerateArray().ToArray();
        var saved = all.Where(value => value[0].GetString() == "S").Select(value => value[1].GetString() + " " + value[2].GetString()).ToArray();
        var theirs = all.Where(value => value[0].GetString() is not ("S" or "R")).Select(value => string.Join(' ', value.EnumerateArray())).ToArray();
        var ours = session.TakeEvents().Where(value => value is not (Ultima5SceneEvent or Ultima5WorkEvent or Ultima5MusicEvent or Ultima5CueEvent or Ultima5SightEvent or Ultima5FlightEvent)).Select(Write).ToArray();
        for (var i = 0; i < Math.Max(theirs.Length, ours.Length); i++)
            if (At(theirs, i) != At(ours, i))
                return $"event {i} of {theirs.Length}: the original has '{At(theirs, i)}' before '{At(theirs, i + 1)}', ours '{At(ours, i)}' of {ours.Length}, after '{At(ours, i - 1)}'";
        return saved.SequenceEqual(written) ? null : $"files: the original wrote [{string.Join(", ", saved)}], ours [{string.Join(", ", written)}]";
        static string At(string[] values, int index) => index >= 0 && index < values.Length ? values[index] : "nothing";
    }

    private static string Write(Ultima5Event value) => value switch
    {
        Ultima5CharacterEvent c => $"C {c.Row} {c.Column} {c.Code} {c.Ground << 8 | c.Colour} {c.Font} {(int)c.Style}",
        Ultima5DrawEvent d => string.Join(' ', ["X", ((int)d.Operation).ToString(), .. d.Numbers.Select(number => ((ushort)number).ToString())]),
        Ultima5ViewEvent v => "V " + Convert.ToHexStringLower(v.Cells.SelectMany(BitConverter.GetBytes).ToArray()),
        Ultima5PauseEvent p => $"W {p.Ticks}",
        Ultima5CountEvent b => $"B {b.Count} {b.Shift}",
        Ultima5NoiseEvent n => $"N {n.Highest} {n.Length} {n.Step}",
        Ultima5SweepEvent s => $"U {(ushort)s.Step} {s.Start} {s.Count} {s.Delay} {s.Added}",
        Ultima5ToneEvent t => $"F {t.Frequency}",
        Ultima5SilenceEvent => "Q",
        _ => value.ToString()
    };
}
