using System.Text.Json;
using OpenSosaria.Core;

namespace OpenSosaria.Core.Tests;

public class Ultima3StartupTests
{
    private const ushort Enter = 0x1C0D, Escape = 0x011B, Erase = 0x0E08;

    [Fact]
    public void CreatesACharacterWithTheStartValues()
    {
        var files = new Files();
        var startup = Create(files);
        Type(startup, "  O\rC\r7\rAbby\rf\re\rw\r25\r10\r10\r5\ry\r");
        var record = new Ultima3Character(files.Content["ROSTER.ULT"].AsSpan(6 * 64, 64));
        Assert.Equal("Abby", record.Name);
        Assert.Equal(((byte)'F', (byte)'E', (byte)'W', (byte)'G'), (record.Sex, record.Race, record.Profession, record.Status));
        Assert.Equal((0x25, 0x10, 0x10, 0x05), (record.Strength, record.Dexterity, record.Intelligence, record.Wisdom));
        Assert.Equal((0x150, 0x150, 0x150, 0x150),
            (record.HitPoints, record.MaximumHitPoints, record.Food, record.Gold));
        Assert.Equal((1, 1), (record.Weapons[1], record.Armour[1]));
        Assert.False(files.Content.ContainsKey("PARTY.ULT"));
    }

    [Fact]
    public void AttributesKeepEnoughPointsForTheOnesAfterThem()
    {
        var files = new Files();
        var startup = Create(files);
        // 26 and 4 are outside the limits. After 25 for strength, 16 would leave less than ten points.
        Type(startup, "  O\rC\r1\rA\rm\rh\rf\r26\r4\r25\r16\r15\r6\r5\r6\r5\ry\r");
        var record = new Ultima3Character(files.Content["ROSTER.ULT"].AsSpan(0, 64));
        Assert.Equal((0x25, 0x15, 0x05, 0x05), (record.Strength, record.Dexterity, record.Intelligence, record.Wisdom));
        // Such a number is asked for again without a sound.
        Assert.Empty(startup.TakeEvents());
    }

    [Fact]
    public void FormsDispersesAndRefusesParties()
    {
        var files = new Files();
        files.Content["ROSTER.ULT"] = new byte[1280];
        foreach (var number in new[] { 3, 20 })
        {
            var record = files.Content["ROSTER.ULT"].AsSpan((number - 1) * 64, 64);
            record[0] = (byte)'A';
            record[0x11] = (byte)'G';
        }
        var startup = Create(files);
        Type(startup, "  J\r O\rF\r3\r3\r");
        Assert.False(files.Content.ContainsKey("PARTY.ULT"));
        Type(startup, " F\r20\r3\r0\r");
        var party = files.Content["PARTY.ULT"];
        Assert.Equal([0x3F, 0, 0], party[..3]);
        Assert.Equal([2, 44, 20, 20, 3, 0, 0], party[7..14]);
        Assert.Equal(0xFF, party[18 + 0x10]);
        Type(startup, " D\r");
        Assert.Equal([0, 44, 20, 0, 0, 0, 0], files.Content["PARTY.ULT"][7..14]);
        Assert.Equal(1, files.Content["PARTY.ULT"][2]);
        Assert.Equal(0, files.Content["ROSTER.ULT"][2 * 64 + 0x10]);
        Type(startup, " F\r3\r0\r M\rJ\r");
        Assert.Equal(Ultima3StartupStage.Journey, startup.Stage);
        Assert.Throws<InvalidOperationException>(() => startup.Press(Enter));
    }

    [Fact]
    public void ViewPlaysGroundWithoutABeatAndHoldsOnPauses()
    {
        var files = new Files();
        var moves = new byte[1024];
        (moves[1], moves[513]) = (4, 1 * 2);
        (moves[2], moves[514]) = (5, 20 * 2);
        (moves[3], moves[515]) = (0xFF, 7);
        files.Content["MOVES.ULT"] = moves;
        var startup = Create(files);
        Assert.Equal(Ultima3StartupStage.InsertDisk, startup.Stage);
        Type(startup, " ");
        Assert.Equal(Ultima3StartupStage.View, startup.Stage);
        Assert.Equal(1, startup.AdvanceView());
        Assert.Equal((1, 20), (startup.View[4], startup.View[5]));
        Assert.Equal(7, startup.AdvanceView());
    }

    /// <summary>
    /// Compares screens, sounds and saved files with the original program. Generate the cases with
    /// tools/scripts/ultima3_startup_replay.py and give the text resource of an imported module.
    /// </summary>
    [Fact]
    public void MatchesTheOriginalWhenProvided()
    {
        var casesPath = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_STARTUP_REPLAY");
        var modulePath = Environment.GetEnvironmentVariable("OPENSOSARIA_U3_MODULE");
        if (string.IsNullOrEmpty(casesPath) || string.IsNullOrEmpty(modulePath))
            return;
        var text = new Ultima3Text(JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllBytes(Path.Combine(modulePath, "data/string-table/base/bootup.json")))!);
        var number = 0;
        foreach (var replay in JsonSerializer.Deserialize<Case[]>(File.ReadAllBytes(casesPath),
                     new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!)
        {
            var files = new Files();
            files.Content["ROSTER.ULT"] = Convert.FromBase64String(replay.Roster);
            files.Content["PARTY.ULT"] = Convert.FromBase64String(replay.Party);
            var startup = new Ultima3Startup(files, text);
            var asking = text["confirm"];
            foreach (var key in replay.Keys)
            {
                startup.Press(key);
                // Only we ask before a character is terminated; its title is on row 15 and the question on row 21.
                if (RowText(startup, 21).Contains(asking) && RowText(startup, 15).Contains(text["terminate-title"]))
                    Type(startup, "y\r");
            }
            Assert.True((replay.End == "journey") == (startup.Stage == Ultima3StartupStage.Journey), $"case {number}: end");
            Assert.True(replay.RosterAfter == Convert.ToBase64String(files.Content["ROSTER.ULT"]), $"case {number}: roster");
            Assert.True(replay.PartyAfter == Convert.ToBase64String(files.Content["PARTY.ULT"]), $"case {number}: party");
            Assert.True(replay.Writes.SequenceEqual(files.Writes), $"case {number}: order of writes");
            Assert.True(replay.Sounds == startup.TakeEvents().Count(value => value is Ultima3SoundEvent), $"case {number}: sounds");
            for (var cell = 0; cell < replay.Cells.Length; cell++)
            {
                var actual = startup.Screen[cell / 40, cell % 40];
                if (actual == Ultima3TextScreen.Diamond)
                    actual = '*';
                Assert.True(replay.Cells[cell] == actual,
                    $"case {number}: row {cell / 40} column {cell % 40} holds {actual:X} instead of {replay.Cells[cell]:X}");
            }
            number++;
        }
        Assert.NotEqual(0, number);
    }

    private static string RowText(Ultima3Startup startup, int row) =>
        string.Concat(Enumerable.Range(0, 40).Select(column => (char)startup.Screen[row, column]));

    [Fact]
    public void NamesHaveThirteenLettersAndLongOnesGiveTheRegisterTwoPages()
    {
        var files = new Files();
        var startup = Create(files);
        Type(startup, "  O\rC\r3\rAbcdefghijklmn\rf\re\rw\r25\r10\r10\r5\ry\r E\r");
        var record = files.Content["ROSTER.ULT"].AsSpan(2 * 64, 64);
        Assert.Equal("Abcdefghijklm", new Ultima3Character(record).Name);
        Assert.Equal((0, 0), (record[13], record[14]));
        Assert.Contains("03- FEWG Abcdefghijklm", RowText(startup, 15));
        Assert.DoesNotContain("13", RowText(startup, 15));
        Type(startup, " ");
        Assert.Contains("13", RowText(startup, 15));
    }

    [Fact]
    public void ShortNamesKeepTheTwoColumnsAndMembersHaveADiamond()
    {
        var files = new Files { Content = { ["ROSTER.ULT"] = Roster(1, 11) } };
        var startup = Create(files);
        Type(startup, "  O\rF\r1\r0\r E\r");
        Assert.Equal((Ultima3TextScreen.Diamond, '-'), (startup.Screen[13, 3], (char)startup.Screen[13, 22]));
    }

    [Fact]
    public void AfterQuitTheMainMenuIsShownAndTheSavedPartyJourneysOn()
    {
        var files = new Files { Content = { ["ROSTER.ULT"] = Roster(1) } };
        var first = Create(files);
        Type(first, "  O\rF\r1\r0\r M\r");

        var again = Create(files, atMenu: true);

        Assert.Equal((Ultima3StartupStage.Menu, Ultima3StartupInput.Choice), (again.Stage, again.Expects));
        // Below the title picture nothing tells the two menus apart.
        for (var row = 10; row < Ultima3TextScreen.Rows; row++)
            Assert.Equal(RowText(first, row), RowText(again, row));
        Type(again, "J\r");
        Assert.Equal(Ultima3StartupStage.Journey, again.Stage);
    }

    [Fact]
    public void TheViewCanBeSeenFromTheMenuAfterQuit()
    {
        var startup = Create(new Files(), atMenu: true);
        Type(startup, "R\r");
        Assert.Equal(Ultima3StartupStage.View, startup.Stage);
        Type(startup, " ");
        Assert.Equal(Ultima3StartupStage.Menu, startup.Stage);
    }

    [Fact]
    public void TerminateAsksFirst()
    {
        var files = new Files { Content = { ["ROSTER.ULT"] = Roster(4) } };
        var startup = Create(files);
        Type(startup, "  O\rT\r4\r");
        Assert.Equal((byte)'A', files.Content["ROSTER.ULT"][3 * 64]);
        Assert.Contains("A", RowText(startup, 20));
        Type(startup, "n\r");
        Assert.Empty(files.Writes);
        Type(startup, " T\r4\ry\r");
        Assert.All(files.Content["ROSTER.ULT"], value => Assert.Equal(0, value));
    }

    private static byte[] Roster(params int[] numbers)
    {
        var roster = new byte[1280];
        foreach (var number in numbers)
            (roster[(number - 1) * 64], roster[(number - 1) * 64 + 0x11]) = ((byte)'A', (byte)'G');
        return roster;
    }

    private sealed record Case(string Roster, string Party, ushort[] Keys, string End, int[] Cells, int Sounds,
        string RosterAfter, string PartyAfter, string[] Writes);

    private static Ultima3Startup Create(Files files, bool atMenu = false)
    {
        var words = new[] { "main-choice", "party-choice", "sex-choice", "race-choice", "profession-choice", "confirm-choice" };
        var strings = new Dictionary<string, string>
        {
            ["main-choice-keys"] = "ROJ\x1b", ["party-choice-keys"] = "ECFDTMQL\x1b", ["sex-choice-keys"] = "MFO",
            ["race-choice-keys"] = "HEDBF", ["profession-choice-keys"] = "FCWTPLBDIAR", ["confirm-choice-keys"] = "YN"
        };
        foreach (var word in words)
            for (var i = 0; i < strings[word + "-keys"].Length; i++)
                strings.Add($"{word}-{i}", $"word {i}");
        foreach (var name in new[] { "insert-disk", "banner", "press-space", "credit-first", "credit-second", "omen-first",
                     "omen-second", "main-option", "main-view", "main-organize", "main-journey", "party-title",
                     "party-option", "party-examine", "party-create", "party-form", "party-disperse", "party-terminate",
                     "party-look", "party-main", "entry", "create-title", "points", "name", "sex", "race", "profession",
                     "allot-strength", "allot-dexterity", "allot-intelligence", "allot-wisdom", "confirm", "form-title",
                     "register-title", "terminate-title", "terminated", "player", "already-selected", "formed", "no-one-there", "no-party", "disperse-title", "dispersed" })
            strings.Add(name, name);
        return new(files, new(strings), atMenu);
    }

    private static void Type(Ultima3Startup startup, string keys)
    {
        foreach (var key in keys)
            startup.Press(key switch { '\r' => Enter, '\x1b' => Escape, '\b' => Erase, _ => (ushort)(0x1E00 | key) });
    }

    private sealed class Files : IUltima3Files
    {
        public Dictionary<string, byte[]> Content { get; } = [];
        public List<string> Writes { get; } = [];

        public byte[] Read(string name) => Content.TryGetValue(name, out var value) ? [.. value] : new byte[name switch
        {
            "DEMO.ULT" => 114, "MOVES.ULT" => 1024, "PARTY.ULT" => Ultima3Party.Length, _ => 1280
        }];

        public void Write(string name, ReadOnlySpan<byte> content)
        {
            Content[name] = content.ToArray();
            Writes.Add(name);
        }
    }
}
