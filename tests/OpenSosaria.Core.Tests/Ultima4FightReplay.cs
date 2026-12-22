using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenSosaria.Core;
using Xunit.Abstractions;

namespace OpenSosaria.Core.Tests;

/// <summary>
/// Runs the cases of the replay scripts of fights, spells and dungeons. Besides the shared state it compares the
/// battlefield and what a dungeon keeps.
/// </summary>
internal static class Ultima4FightReplay
{
    /// <summary>Compares every case of a file that a variable names. Without the variable there is nothing to do.</summary>
    internal static void Check(string variable, ITestOutputHelper output)
    {
        var path = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrEmpty(path))
            return;
        using var file = File.OpenRead(path);
        using var replay = JsonDocument.Parse(file);
        var runner = new Ultima4Replay(replay.RootElement);
        var failures = new List<string>();
        foreach (var group in replay.RootElement.GetProperty("cases").EnumerateArray().GroupBy(item => item.GetProperty("routine").GetString()!))
        {
            var differences = group.Select(item => (Case: item.GetProperty("id").GetInt32(), Difference: Run(runner, item, group.Key))).ToArray();
            var wrong = differences.Where(item => item.Difference is not null).ToArray();
            output.WriteLine($"{group.Key}: {differences.Length - wrong.Length} of {differences.Length} match");
            failures.AddRange(wrong.Take(6).Select(item => $"{group.Key} case {item.Case}: {item.Difference}"));
        }
        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    private static string? Run(Ultima4Replay runner, JsonElement item, string routine)
    {
        var session = runner.Load(item);
        Load(item.GetProperty("fightBefore"), session);
        var arguments = item.GetProperty("arguments").EnumerateArray().Select(value => value.GetInt32()).ToArray();
        try
        {
            return runner.Run(item, session, () => session.RunFightRoutine(routine, arguments)) ?? Difference(item.GetProperty("fightAfter"), session);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return error.ToString();
        }
    }

    internal static void Load(JsonElement state, Ultima4Session session)
    {
        var field = session.Battlefield;
        var places = Bytes("places");
        places.AsSpan(0, 16).CopyTo(field.X);
        places.AsSpan(16, 16).CopyTo(field.Y);
        places.AsSpan(32, 8).CopyTo(field.MemberX);
        places.AsSpan(40, 8).CopyTo(field.MemberY);
        Bytes("previous").AsSpan(0, 16).CopyTo(field.PreviousX);
        Bytes("previous").AsSpan(16, 16).CopyTo(field.PreviousY);
        Bytes("field").CopyTo(session.View, 0);
        Bytes("hitPoints").CopyTo(field.HitPoints, 0);
        Bytes("tiles").CopyTo(field.Tile, 0);
        Bytes("shown").CopyTo(field.Shown, 0);
        Bytes("asleep").Select(value => value != 0).ToArray().CopyTo(field.Asleep, 0);
        Bytes("members").CopyTo(field.MemberTile, 0);
        Bytes("membersShown").CopyTo(field.MemberShown, 0);
        Bytes("triggers").CopyTo(session.RoomTriggers, 0);
        (session.Attacker, session.Enemy, session.FightGround) = (Byte("attacker"), Byte("enemy"), Byte("ground"));
        session.FightPlace = (Byte("placeX"), Byte("placeY"));
        session.SceneBefore = (Ultima4Scene)Number("sceneBefore");
        (session.Active, session.AltarPrinciple) = (Number("active"), Number("principle"));
        (session.Effect, session.EffectAt) = (Byte("effect"), (Byte("effectX"), Byte("effectY")));
        (session.ExitRow, session.ExitColumn) = (Byte("exitRow"), Byte("exitColumn"));
        (session.Under, session.Ahead, session.Behind) = (Byte("under"), Byte("ahead"), Byte("behind"));
        (session.SecondAhead, session.ThirdAhead) = (Byte("second"), Byte("third"));

        byte[] Bytes(string name) => state.GetProperty(name).GetBytesFromBase64();
        int Number(string name) => state.GetProperty(name).GetInt32();
        byte Byte(string name) => (byte)Number(name);
    }

    internal static string? Difference(JsonElement state, Ultima4Session session)
    {
        var field = session.Battlefield;
        return Bytes("places", [.. field.X, .. field.Y, .. field.MemberX, .. field.MemberY]) ??
            Bytes("previous", [.. field.PreviousX, .. field.PreviousY]) ?? Bytes("field", session.View) ??
            Bytes("hitPoints", field.HitPoints) ?? Bytes("tiles", field.Tile) ?? Bytes("shown", field.Shown) ??
            Bytes("asleep", [.. field.Asleep.Select(value => (byte)(value ? 1 : 0))]) ?? Bytes("members", field.MemberTile) ??
            Bytes("membersShown", field.MemberShown) ?? Bytes("triggers", session.RoomTriggers) ??
            Number("attacker", session.Attacker) ?? Number("enemy", session.Enemy) ?? Number("ground", session.FightGround) ??
            Number("placeX", session.FightPlace.X) ?? Number("placeY", session.FightPlace.Y) ??
            Number("sceneBefore", (int)session.SceneBefore) ?? Number("active", session.Active) ?? Number("effect", session.Effect) ??
            Number("exitRow", session.ExitRow) ?? Number("exitColumn", session.ExitColumn) ??
            Number("principle", session.AltarPrinciple) ?? Number("under", session.Under) ??
            // Out of the dungeon the program reads the cells around the party from before the level. Nothing uses them.
            (session.Party.Location is < 17 or > 24 ? null : Number("ahead", session.Ahead) ??
            Number("behind", session.Behind) ?? Number("second", session.SecondAhead) ?? Number("third", session.ThirdAhead));

        string? Bytes(string name, byte[] actual)
        {
            var expected = state.GetProperty(name).GetBytesFromBase64();
            var at = expected.AsSpan().CommonPrefixLength(actual);
            return at == expected.Length ? null : $"{name} at {at}: original {expected[at]:X2}, ours {actual[at]:X2}";
        }

        string? Number(string name, int actual) => state.GetProperty(name).GetInt32() is var expected && expected == actual ? null :
            $"{name}: original {expected}, ours {actual}";
    }

    /// <summary>The short form of a view in a recording that has no whole ones.</summary>
    internal static string Digest(byte[] tiles) => "V #" + Convert.ToHexStringLower(SHA1.HashData(tiles))[..10];
}
