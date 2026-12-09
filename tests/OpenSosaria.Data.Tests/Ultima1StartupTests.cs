using System.Text.Json;
using OpenSosaria.Core;
using static OpenSosaria.Core.Ultima1OutdoorLocations;

namespace OpenSosaria.Data.Tests;

public sealed class Ultima1StartupTests : IDisposable
{
    private static readonly TimeProvider Clock = new FixedClock();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("opensosaria-ultima1-startup-");

    [Fact]
    public void KeyDuringLogoDissolveGoesStraightToTransition()
    {
        var startup = OpenTitle();
        startup.AdvanceTitle(Ultima1Startup.LogoDissolveTicks - 1);
        Assert.True(startup.DissolvingLogo);
        Press(startup, ConsoleKey.Enter);
        Assert.Equal(Ultima1StartupStage.Transition, startup.Stage);
        startup.AdvanceTitle(60);
        Assert.Equal(Ultima1StartupStage.Menu, startup.Stage);
    }

    [Fact]
    public void KeyAfterDissolveWaitsForThePublisherPanelToEnd()
    {
        var startup = OpenTitle();
        startup.AdvanceTitle(Ultima1Startup.LogoDissolveTicks + 4);
        Assert.False(startup.DissolvingLogo);
        Assert.False(startup.ShowsPublisherCaption);
        startup.AdvanceTitle(1);
        Assert.True(startup.ShowsPublisherCaption);
        Press(startup, ConsoleKey.Enter);
        Assert.Equal(Ultima1StartupStage.Copyright, startup.Stage);
        startup.AdvanceTitle(44);
        Assert.Equal(Ultima1StartupStage.Copyright, startup.Stage);
        startup.AdvanceTitle(1);
        Assert.Equal(Ultima1StartupStage.Transition, startup.Stage);
    }

    [Fact]
    public void AttractCycleReturnsToTheDissolveAfterTheCastle()
    {
        var startup = OpenTitle();
        startup.AdvanceTitle(Ultima1Startup.LogoDissolveTicks + 50 + 75 + 75);
        Assert.Equal(Ultima1StartupStage.Castle, startup.Stage);
        startup.AdvanceTitle(300);
        Assert.Equal(Ultima1StartupStage.Copyright, startup.Stage);
        Assert.True(startup.DissolvingLogo);
    }

    [Fact]
    public void EmptyRosterCanReturnToMenuOrCreateAndContinueInSlotOne()
    {
        var startup = OpenMenu();
        Assert.Equal(new string?[4], startup.RosterNames);
        Press(startup, 'b');
        Assert.Equal(Ultima1StartupStage.EmptyRoster, startup.Stage);
        Press(startup, ConsoleKey.Escape);
        Assert.Equal(Ultima1StartupStage.Menu, startup.Stage);

        Press(startup, 'B');
        Press(startup, ConsoleKey.Enter);
        var creation = Assert.IsType<Ultima1CharacterCreation>(startup.Creation);
        Press(startup, ConsoleKey.Spacebar);
        Assert.True(startup.AllocationCue);
        EnterCharacter(startup.Press, "New Hero");
        Assert.Equal(Ultima1CreationStep.Confirm, creation.Step);
        Press(startup, 'y');
        Assert.Equal(Ultima1StartupStage.Menu, startup.Stage);
        Assert.Null(startup.Creation);
        Assert.Null(startup.FileError);
        Assert.Equal(["New Hero", null, null, null], startup.RosterNames);
        Assert.Equal([SlotPath("PLAYER1.U1")], Directory.GetFiles(RosterPath));

        startup = OpenMenu();
        Press(startup, 'B');
        Assert.Equal(Ultima1StartupStage.Continue, startup.Stage);
        Press(startup, '4');
        Assert.Equal(Ultima1StartupStage.Continue, startup.Stage);
        Press(startup, '1');
        Assert.Equal(Ultima1StartupStage.Overworld, startup.Stage);
        var start = Assert.IsType<Ultima1OverworldStart>(startup.Overworld);
        Assert.Equal(1, start.Slot);
        Assert.Equal("New Hero", start.Character.Name);
        Assert.Equal((20, 25, 10, 10, 30, 10), ((int)start.Character.Strength, start.Character.Agility,
            start.Character.Stamina, start.Character.Charisma, start.Character.Wisdom, start.Character.Intelligence));
        Assert.Equal((150, 200, 100, 522), ((int)start.Character.HitPoints, start.Character.Food,
            start.Character.Coin, start.Character.Seed));
        Assert.Equal((49, 40), startup.StartSession().Position);
    }

    [Fact]
    public void NewCharacterUsesFirstFreeSlotInASparseRoster()
    {
        AddCharacter("player1.u1", "First");
        AddCharacter("Player3.U1", "Third");
        var startup = OpenMenu();
        Assert.Equal(["First", null, "Third", null], startup.RosterNames);
        Press(startup, 'B');
        Press(startup, '2');
        Assert.Equal(Ultima1StartupStage.Continue, startup.Stage);
        Press(startup, ConsoleKey.Escape);

        Press(startup, 'a');
        EnterCharacter(startup.Press, "Second");
        Press(startup, 'Y');

        Assert.Equal(Ultima1StartupStage.Menu, startup.Stage);
        Assert.Equal(["First", "Second", "Third", null], startup.RosterNames);
        Assert.Equal("Second", ReadSlot("PLAYER2.U1").Name);
    }

    [Fact]
    public void FullRosterCanCancelOrReplaceTheChosenSlotAndSaveSessionProgressToIt()
    {
        AddCharacter("PLAYER1.U1", "First");
        AddCharacter("player2.u1", "Second");
        AddCharacter("PLAYER3.U1", "Third");
        AddCharacter("PLAYER4.U1", "Fourth");
        var startup = OpenMenu();
        Press(startup, 'A');
        Press(startup, '5');
        Assert.Equal(Ultima1StartupStage.ReplaceSlot, startup.Stage);
        Press(startup, ConsoleKey.Escape);
        Assert.Equal(Ultima1StartupStage.Menu, startup.Stage);

        Press(startup, 'A');
        Press(startup, '2');
        Press(startup, ConsoleKey.Escape);
        Assert.Equal(Ultima1StartupStage.Menu, startup.Stage);
        Assert.Equal("Second", ReadSlot("player2.u1").Name);

        Press(startup, 'A');
        Press(startup, '2');
        EnterCharacter(startup.Press, "Replacement");
        Assert.Equal("Second", ReadSlot("player2.u1").Name);
        Press(startup, 'Y');
        Assert.Equal(["First", "Replacement", "Third", "Fourth"], startup.RosterNames);

        Press(startup, 'B');
        Press(startup, '2');
        Assert.Equal(2, Assert.IsType<Ultima1OverworldStart>(startup.Overworld).Slot);
        var session = startup.StartSession();
        Assert.Same(session, startup.StartSession());
        Assert.Equal(OverworldOutcome.Moved, session.TakeAction(OverworldAction.West));
        Assert.True(session.TrySaveAndQuit());

        var saved = ReadSlot("player2.u1");
        Assert.Equal("Replacement", saved.Name);
        Assert.Equal((48, 40, 1u), ((int)saved.SurfaceX, saved.SurfaceY, saved.SurfaceTurns));
        Assert.Equal("First", ReadSlot("PLAYER1.U1").Name);
        Assert.Equal("Third", ReadSlot("PLAYER3.U1").Name);
        Assert.Equal("Fourth", ReadSlot("PLAYER4.U1").Name);
        Assert.Equal(4, Directory.GetFiles(RosterPath).Length);

        startup.ReturnAfterQuit();
        Assert.Equal(Ultima1StartupStage.Menu, startup.Stage);
        Assert.Null(startup.Overworld);
        Assert.Null(startup.Session);
        Press(startup, 'B');
        Press(startup, '2');
        var resumed = startup.StartSession();
        Assert.NotSame(session, resumed);
        Assert.Equal((48, 40), resumed.Position);
        Assert.Equal(1u, resumed.Turns);
    }

    [Fact]
    public void InvalidSlotLoadCanRetryTheSameFileWithSpace()
    {
        const string slot = "player3.u1";
        using var bytes = new MemoryStream();
        MakeCharacter("Recoverable").WriteTo(bytes);
        var record = bytes.ToArray();
        Directory.CreateDirectory(RosterPath);
        using (var writer = File.Open(SlotPath(slot), FileMode.CreateNew))
            writer.Write(record.AsSpan(0, 16));
        var startup = OpenMenu();
        Assert.Equal("Recoverable", startup.RosterNames[2]);
        Press(startup, 'B');
        Press(startup, '3');
        Assert.Equal(Ultima1StartupStage.LoadError, startup.Stage);
        Assert.IsType<InvalidDataException>(startup.FileError);
        Assert.Null(startup.Overworld);

        using (var writer = File.Open(SlotPath(slot), FileMode.Append))
            writer.Write(record.AsSpan(16));
        Press(startup, ConsoleKey.Enter);
        Assert.Equal(Ultima1StartupStage.LoadError, startup.Stage);
        Press(startup, ConsoleKey.Spacebar);
        Assert.Equal(Ultima1StartupStage.Overworld, startup.Stage);
        Assert.Null(startup.FileError);
        Assert.Equal(3, Assert.IsType<Ultima1OverworldStart>(startup.Overworld).Slot);
    }

    [Fact]
    public void SaveErrorReturnsToMenuOnEnterAndKeepsTheSlotAvailable()
    {
        Directory.CreateDirectory(SlotPath("PLAYER1.U1"));
        var startup = OpenMenu();
        Press(startup, 'A');
        EnterCharacter(startup.Press, "Blocked");
        Press(startup, 'Y');
        Assert.Equal(Ultima1StartupStage.SaveError, startup.Stage);
        Assert.NotNull(startup.FileError);
        Assert.Equal(new string?[4], startup.RosterNames);
        Assert.Empty(Directory.GetFiles(RosterPath));

        Press(startup, ConsoleKey.Enter);
        Assert.Equal(Ultima1StartupStage.Menu, startup.Stage);
        Assert.Null(startup.Creation);
        Assert.Null(startup.FileError);
        Press(startup, 'B');
        Assert.Equal(Ultima1StartupStage.EmptyRoster, startup.Stage);
    }

    private string RosterPath => Path.Combine(root.FullName, "roster");

    private string SlotPath(string fileName) => Path.Combine(RosterPath, fileName);

    private void AddCharacter(string fileName, string name)
    {
        Directory.CreateDirectory(RosterPath);
        using var slot = File.Open(SlotPath(fileName), FileMode.CreateNew);
        MakeCharacter(name).WriteTo(slot);
    }

    private Ultima1DosSave ReadSlot(string fileName)
    {
        using var slot = File.OpenRead(SlotPath(fileName));
        return Ultima1DosSave.Read(slot);
    }

    private Ultima1Startup OpenTitle()
    {
        Directory.CreateDirectory(RosterPath);
        var module = Path.Combine(root.FullName, "module");
        if (!Directory.Exists(module))
            WriteModule(module);
        return Ultima1Startup.Load(module, RosterPath, Clock);
    }

    private Ultima1Startup OpenMenu()
    {
        Directory.CreateDirectory(RosterPath);
        var module = Path.Combine(root.FullName, "module");
        if (!Directory.Exists(module))
            WriteModule(module);
        var startup = Ultima1Startup.Load(module, RosterPath, Clock);
        Press(startup, ConsoleKey.Enter);
        startup.AdvanceTitle(110);
        Assert.Equal(Ultima1StartupStage.Menu, startup.Stage);
        return startup;
    }

    private static Ultima1DosSave MakeCharacter(string name)
    {
        var creation = new Ultima1CharacterCreation();
        EnterCharacter(key => creation.Press(key), name);
        return Ultima1DosSave.Create(creation, Clock.GetLocalNow());
    }

    private static void EnterCharacter(Action<ConsoleKeyInfo> press, string name)
    {
        for (var point = 0; point < 15; point++)
            press(Key(ConsoleKey.RightArrow));
        press(Key(ConsoleKey.DownArrow));
        for (var point = 0; point < 15; point++)
            press(Key(ConsoleKey.RightArrow));
        press(Key(ConsoleKey.Spacebar));
        press(Key(character: 'D')); // Bobbit
        press(Key(character: 'B')); // Female
        press(Key(character: 'B')); // Cleric
        foreach (var letter in name)
            press(Key(character: letter));
        press(Key(ConsoleKey.Enter));
    }

    private static void WriteModule(string module)
    {
        const int width = 168;
        const int height = 156;
        Directory.CreateDirectory(Path.Combine(module, "data"));
        var resources = new[]
        {
            new { key = "rule-table/base/overworld-map", path = "data/map.json" },
            new { key = "rule-table/base/settlement-layouts", path = "data/settlements.json" },
            new { key = Ultima1ModuleRules.SurfaceKey, path = "data/surface.json" },
            new { key = Ultima1ModuleRules.SurfaceTextKey, path = "data/text.json" }
        };
        Write("module.json", new { formatVersion = 1, game = "ultima1", rulesProfile = "ultima1-dos-retail", resources });
        Write("data/map.json", new { width, height, count = 1, tiles = Enumerable.Repeat(1, width * height) });
        Write("data/settlements.json", new
        {
            width = SettlementWidth, height = SettlementHeight, count = SettlementCount,
            tiles = Enumerable.Repeat(1, SettlementWidth * SettlementHeight * SettlementCount)
        });
        Write("data/surface.json", new Ultima1ModuleRules.SurfaceTables(
            SpawnThresholds: new ushort[10], MonsterWeights: new ushort[15], MonsterDamage: new ushort[15],
            WeaponRanges: new ushort[Ultima1DosSave.WeaponCount], PursuitThresholds: new ushort[Ultima1DosSave.TransportCount],
            FoodIntervals: Enumerable.Repeat((ushort)1, Ultima1DosSave.TransportCount).ToArray(),
            LandmarkPositions: new Ultima1ModuleRules.Point[LandmarkCount], SignpostRewardAttributes: new ushort[SignpostCount],
            SettlementActors: Enumerable.Range(0, SettlementCount)
                .Select(_ => new Ultima1SettlementActor[ActorsPerSettlement]).ToArray(),
            DungeonObstacles: Enumerable.Repeat(new Ultima1ModuleRules.Point(1, 1), Ultima1DungeonFloor.ObstacleCount).ToArray()));
        Write("data/text.json", new Ultima1ModuleRules.SurfaceText(
            Enum.GetValues<Ultima1Text>().ToDictionary(id => id, id => id.ToString()),
            Enum.GetValues<Ultima1NameList>().ToDictionary(id => id,
                id => Enumerable.Repeat(id.ToString(), Ultima1ModuleRules.NameCount(id)).ToArray()),
            Enum.GetValues<Ultima1TextBlock>().ToDictionary(id => id,
                id => Enumerable.Repeat(new[] { id.ToString() }, Ultima1ModuleRules.BlockCount(id)).ToArray())));

        void Write<T>(string path, T value) =>
            File.WriteAllText(Path.Combine(module, path), JsonSerializer.Serialize(value, JsonOptions));
    }

    private static void Press(Ultima1Startup startup, char character) => startup.Press(Key(character: character));

    private static void Press(Ultima1Startup startup, ConsoleKey key) => startup.Press(Key(key));

    private static ConsoleKeyInfo Key(ConsoleKey key = 0, char character = '\0') => new(character, key, false, false, false);

    public void Dispose() => root.Delete(recursive: true);

    private sealed class FixedClock : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}
