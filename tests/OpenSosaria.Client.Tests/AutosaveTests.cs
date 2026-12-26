using System.Text.Json;
using OpenSosaria.Client;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// Autosaves and slots. The tests of the games play modules imported from the player's files, named in OPENSOSARIA_AK_MODULE and
/// OPENSOSARIA_U1_MODULE to OPENSOSARIA_U5_MODULE; without one there is nothing to test.
/// </summary>
public sealed class AutosaveTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("opensosaria-autosave-").FullName;
    private readonly ClientSettings before = ClientSettings.Current;

    public void Dispose()
    {
        ClientSettings.Current = before;
        Directory.Delete(root, recursive: true);
    }

    private static string? Module(string name) => Environment.GetEnvironmentVariable($"OPENSOSARIA_{name}_MODULE");

    private string Slot(params (string Name, string Text)[] files)
    {
        var slot = Path.Combine(root, "1");
        Directory.CreateDirectory(slot);
        foreach (var (name, text) in files)
        {
            var path = Path.Combine(slot, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }
        return slot;
    }

    private static Dictionary<string, string> Texts(string folder) => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
        .ToDictionary(path => Path.GetRelativePath(folder, path), File.ReadAllText);

    [Fact]
    public void AnAutosaveHasTheWholeFolderAndLeavesThePlayersAlone()
    {
        var slot = Slot(("party.sav", "old"), ("explored.json", "cells"), (Path.Combine("more", "notes"), "mine"), (".x.tmp", "half"));
        var own = Texts(slot);
        ClientSettings.Current = new() { Autosave = true };
        var canSave = false;
        var saver = new Autosaver(slot, () => canSave, () => new Dictionary<string, byte[]> { ["PARTY.SAV"] = "new"u8.ToArray() });
        saver.Pass(Autosaver.Interval);
        saver.Finish();
        Assert.False(Directory.Exists(AutosaveFolder.For(slot)));
        canSave = true;
        saver.Pass(0.01);
        saver.Finish();
        Assert.Equal(new() { ["party.sav"] = "new", ["explored.json"] = "cells", [Path.Combine("more", "notes")] = "mine" }, Texts(AutosaveFolder.For(slot)));
        Assert.Equal(own, Texts(slot));
        // The next one waits its time.
        File.WriteAllText(Path.Combine(slot, "explored.json"), "more cells");
        saver.Pass(Autosaver.Interval - 1);
        saver.Finish();
        Assert.Equal("cells", Texts(AutosaveFolder.For(slot))["explored.json"]);
        saver.Pass(1.1);
        saver.Finish();
        Assert.Equal("more cells", Texts(AutosaveFolder.For(slot))["explored.json"]);
        Assert.Equal(["1", "1.auto"], Directory.EnumerateDirectories(root).Select(path => Path.GetFileName(path)!).Order());
    }

    [Fact]
    public void OffIsTheDefaultAndAsksTheGameNothing()
    {
        ClientSettings.Current = new();
        var saver = new Autosaver(Slot(), () => throw new InvalidOperationException(), () => throw new InvalidOperationException());
        saver.Pass(10 * Autosaver.Interval);
        saver.Finish();
        Assert.Equal([Path.Combine(root, "1")], Directory.EnumerateDirectories(root));
    }

    [Theory]
    [InlineData(new[] { "1.auto", "1.auto.new" }, "1.auto")]
    [InlineData(new[] { "1.auto.old", "1.auto.new" }, "1.auto.old")]
    [InlineData(new[] { "1.auto.old", "1.auto" }, "1.auto")]
    public void AnExchangeCutOffAnywhereLeavesAWholeAutosave(string[] folders, string whole)
    {
        foreach (var folder in folders)
        {
            Directory.CreateDirectory(Path.Combine(root, folder));
            File.WriteAllText(Path.Combine(root, folder, "game"), folder);
        }
        var auto = Path.Combine(root, "1.auto");
        AutosaveFolder.Repair(auto);
        Assert.Equal(whole, File.ReadAllText(Path.Combine(auto, "game")));
        AutosaveFolder.Exchange(auto, [new("game", "next"u8.ToArray(), DateTime.UtcNow)]);
        Assert.Equal("next", File.ReadAllText(Path.Combine(auto, "game")));
        Assert.Equal([auto], Directory.EnumerateDirectories(root));
    }

    [Fact]
    public void ThePlayersOwnSavedGameSurvivesEveryExchange()
    {
        var slot = Slot(("PARTY.SAV", "mine"));
        AutosaveFolder.Exchange(slot, [new("PARTY.SAV", "auto"u8.ToArray(), DateTime.UtcNow)], keeps: true);
        Assert.Equal(("auto", "mine"), (Party(slot), Party(AutosaveFolder.ReplacedOf(slot))));

        // Cut off after the first move, and an empty folder made by starting the game.
        Directory.Move(slot, slot + ".old");
        Directory.CreateDirectory(slot);
        AutosaveFolder.Repair(slot, keeps: true);
        Assert.Equal("auto", Party(slot));

        // Cut off, and played on: both stay.
        Directory.Move(slot, slot + ".old");
        Slot(("PARTY.SAV", "later"));
        AutosaveFolder.Repair(slot, keeps: true);
        Assert.Equal(("later", "auto"), (Party(slot), Party(AutosaveFolder.ReplacedOf(slot))));

        static string Party(string folder) => File.ReadAllText(Path.Combine(folder, "PARTY.SAV"));
    }

    [Fact]
    public void NothingThatGoesWrongWithAnAutosaveStopsTheGame()
    {
        ClientSettings.Current = new() { Autosave = true };
        var saver = new Autosaver(Slot(("PARTY.SAV", "mine")), () => true, () => throw new InvalidOperationException());
        saver.Pass(Autosaver.Interval);
        saver.Finish();
        var files = Autosaver.Merge([new("party.sav", [1], default), new("PARTY.SAV", [2], default)],
            new Dictionary<string, byte[]> { ["PARTY.SAV"] = [3] }, default);
        Assert.Equal([1, 3], files.Select(file => (int)file.Content[0]));
    }

    [Fact]
    public void AnAutosaveHasTheMapOfItsMomentAndThePlayersSlotKeepsItsOwn()
    {
        var slot = Slot(("PARTY.SAV", "old"));
        var place = new AutomapPlace("land", 8, 8);
        var map = new Automap("test", new AutomapFolder(slot));
        map.Load("2", ["Bob"]);
        map.SeeTile(place, 7, 7, 3);
        map.Save("2", ["Bob"]);
        map.Load("", ["Ann"]);
        map.SeeTile(place, 1, 1, 5);
        map.Save("", ["Ann"], turns: 10);
        var own = File.ReadAllBytes(Path.Combine(slot, AutomapFolder.FileName));
        map.SeeTile(place, 2, 1, 6);
        ClientSettings.Current = new() { Autosave = true };
        var saver = new Autosaver(slot, () => true, () => ScaledGame.WithMap(new() { ["PARTY.SAV"] = "new"u8.ToArray() }, map.Copy("", ["Ann"], turns: 20)));
        saver.Pass(Autosaver.Interval);
        saver.Finish();
        Assert.Equal(own, File.ReadAllBytes(Path.Combine(slot, AutomapFolder.FileName)));
        Assert.Equal((5, null), Seen(slot, 10));
        Assert.Equal((5, 6), Seen(AutosaveFolder.For(slot), 20));
        // The other characters of the folder have theirs in both.
        var other = new Automap("test", new AutomapFolder(AutosaveFolder.For(slot)));
        other.Load("2", ["Bob"]);
        Assert.Equal(3, other[place, 7, 7]);
        // Without a game there is nothing to copy.
        map.Close();
        Assert.Null(map.Copy("", ["Ann"], turns: 20));

        (int?, int?) Seen(string folder, long turns)
        {
            var kept = new Automap("test", new AutomapFolder(folder));
            kept.Load("", ["Ann"], turns);
            return (kept[place, 1, 1], kept[place, 2, 1]);
        }
    }

    [Fact]
    public void AkalabethGoesOnExactlyWhereItWasSaved()
    {
        if (Module("AK") is not { } directory)
            return;
        var startup = AkalabethStartup.Load(directory);
        var dungeons = 0;
        for (var lucky = 1; lucky < 30; lucky++)
        {
            var session = startup.StartSession();
            session.Creation.SubmitNumber(lucky.ToString());
            session.Creation.SubmitNumber("3");
            session.Creation.ReviewRoll(accept: true);
            session.Creation.SelectClass(AkalabethClass.Fighter);
            var shop = session.OpenShop();
            for (var i = 0; i < 8; i++)
                shop.Buy(startup.FoodItemKey);
            shop.Leave();
            var surface = session.StartSurface();
            var steps = new Random(lucky);
            Play(surface, steps, 40);
            if (!surface.CanSave)
                continue;
            dungeons += surface.Step == AkalabethSurfaceStep.DungeonCommand ? 1 : 0;
            var random = surface.ToSave().Random;
            AkalabethGameFile.Write(root, surface.ToSave());
            Assert.Equal(random, surface.ToSave().Random);
            var restored = startup.Resume(AkalabethGameFile.Read(root)).StartSurface();
            Assert.Equal(Text(surface), Text(restored));
            var rest = lucky * 7;
            Play(surface, new(rest), 60);
            Play(restored, new(rest), 60);
            Assert.Equal((surface.Step, surface.Attributes), (restored.Step, restored.Attributes));
            if (surface.CanSave)
                Assert.Equal(Text(surface), Text(restored));
        }
        Assert.True(dungeons > 3, $"{dungeons} in dungeons");

        static string Text(AkalabethSurface surface) => JsonSerializer.Serialize(surface.ToSave());

        // Walks to the nearest dungeon and about in it.
        static void Play(AkalabethSurface surface, Random steps, int count)
        {
            for (var i = 0; i < count; i++)
                switch (surface.Step)
                {
                    case AkalabethSurfaceStep.Command when surface.World[surface.Position.X, surface.Position.Y] == AkalabethOverworldTile.Dungeon:
                        surface.TakeCommand(AkalabethSurfaceAction.Enter);
                        break;
                    case AkalabethSurfaceStep.Command:
                        surface.TakeCommand((AkalabethSurfaceAction)steps.Next((int)AkalabethSurfaceAction.North, (int)AkalabethSurfaceAction.South + 1));
                        break;
                    case AkalabethSurfaceStep.DungeonCommand:
                        surface.TakeDungeonCommand((AkalabethDungeonAction)steps.Next((int)AkalabethDungeonAction.Forward, (int)AkalabethDungeonAction.Attack + 1));
                        break;
                    case AkalabethSurfaceStep.DungeonWeapon:
                        surface.ChooseWeapon(AkalabethWeapon.Hands);
                        break;
                    default: return;
                }
        }
    }

    [Fact]
    public void Ultima1CopiesWhatItsQuitSaves()
    {
        if (Module("U1") is not { } directory)
            return;
        var startup = Ultima1WithAnn(directory, root);
        var client = new Ultima1SurfaceClient(startup.StartSession(), _ => { });
        client.Input('\0', OverworldAction.East);
        client.Input(' ');
        Assert.True(client.CanSaveCopy && client.KeepsTime);
        client.Input('a');
        Assert.False(client.CanSaveCopy);
        client.Input('\0', OverworldAction.Wait);
        using var copy = new MemoryStream();
        client.Session.CaptureCharacter().WriteTo(copy);
        client.Input('q');
        Assert.True(client.Session.HasQuit);
        Assert.Equal(File.ReadAllBytes(Path.Combine(root, "PLAYER1.U1")), copy.ToArray());
        Assert.Equal(["Ann"], SaveSlots.In(GameCatalog.Ultima1, root)!.Names);
    }

    /// <summary>Makes a character and chooses her to play.</summary>
    internal static Ultima1Startup Ultima1WithAnn(string directory, string roster, TimeProvider? clock = null)
    {
        var startup = Ultima1Startup.Load(directory, roster, clock);
        startup.AdvanceTitle(1000);
        for (var i = 0; startup.Stage != Ultima1StartupStage.Menu && i < 50; i++)
        {
            startup.Press(new('\r', ConsoleKey.Enter, false, false, false));
            startup.AdvanceTitle(400);
        }
        Press('a');
        for (var i = 0; startup.Creation?.Step == Ultima1CreationStep.Attributes && i < 100; i++)
            startup.Press(new('\0', i % 40 < 30 ? ConsoleKey.RightArrow : ConsoleKey.DownArrow, false, false, false));
        for (var i = 0; startup.Creation is { Step: not Ultima1CreationStep.Name } && i < 20; i++)
            Press(startup.Creation.Step == Ultima1CreationStep.Attributes ? ' ' : 'a');
        if (startup.Creation?.Step == Ultima1CreationStep.Name)
        {
            foreach (var letter in "Ann")
                Press(letter);
            startup.Press(new('\r', ConsoleKey.Enter, false, false, false));
            Press('y');
        }
        Assert.Equal("Ann", startup.RosterNames[0]);
        Press('b');
        Press('1');
        return startup;

        void Press(char key) => startup.Press(new(key, key == ' ' ? ConsoleKey.Spacebar : 0, false, false, false));
    }

    [Fact]
    public void Ultima2CopiesWhatItsQuitSavesAndKeepsItsMaps()
    {
        if (Module("U2") is not { } directory)
            return;
        var module = Ultima2DosModule.Load(directory);
        var startup = new Ultima2DosStartup(module);
        var creator = startup.BeginCreation();
        foreach (var key in "15151515151511MTEST\rY")
            creator.Press(key);
        startup.SaveCharacter();
        var session = startup.Play().BeginSurface(7);
        var other = startup.Play().BeginSurface(7);
        foreach (var game in new[] { session, other })
            foreach (var step in new[] { Ultima2SurfaceCommand.East, Ultima2SurfaceCommand.South, Ultima2SurfaceCommand.Pass })
                game.Step(step);
        var copy = session.CaptureCopy();
        // The copy uses up no random number: both games go on alike.
        for (var i = 0; i < 20; i++)
            Assert.Equal(other.Step(Ultima2SurfaceCommand.Pass), session.Step(Ultima2SurfaceCommand.Pass));
        Assert.Equal(other.Snapshot().Actors, session.Snapshot().Actors);
        Assert.True(session.CanSave);
        var late = session.CaptureCopy();
        session.Step(Ultima2SurfaceCommand.Quit);
        Assert.Throws<InvalidOperationException>(session.CaptureCopy);
        var saved = session.CaptureSave().Open(module);
        var restored = late.Open(module);
        Assert.Equal((saved.Position, saved.Character.FoodHundredths, saved.Character.HitPoints), (restored.Position, restored.Character.FoodHundredths, restored.Character.HitPoints));
        Assert.Equal(saved.Map.Cells, restored.Map.Cells);
        Assert.Equal(saved.Actors, restored.Actors);
        Assert.Equal("TEST", copy.Player.Name);
    }

    [Fact]
    public void Ultima3CopiesWhatItsQuitSaves()
    {
        if (Module("U3") is not { } directory)
            return;
        var module = Ultima3DosModule.Load(directory);
        var files = new Ultima3QuitTests.Files(module);
        var session = module.CreateSession(files, new byte[16]);
        session.StartWorld();
        session.Press(Ultima3Keys.Right);
        session.TakeEvents();
        var random = session.Random.Snapshot();
        var party = session.Party.ToFile();
        var copy = new CapturedFiles();
        session.SaveCopy(copy);
        Assert.Empty(session.TakeEvents());
        Assert.Equal(random, session.Random.Snapshot());
        Assert.Equal(party, session.Party.ToFile());
        session.Press(0x1051);
        Assert.True(session.HasQuit && !session.CanSaveCopy);
        Assert.Equal(["PARTY.ULT", "SOSARIA.ULT"], copy.Written.Keys.Order());
        foreach (var (name, content) in copy.Written)
            Assert.Equal(files.Read(name), content);
    }

    [Fact]
    public void Ultima4CopiesWhatItsQuitSaves()
    {
        if (Ultima4HostTests.Start() is not var (host, files, _))
            return;
        var party = new Ultima4Party(files.Module.OriginalFile("PARTY.NEW")!) { Size = 1, X = 86, Y = 107 };
        files.Written["PARTY.SAV"] = party.ToFile();
        files.Written["MONSTERS.SAV"] = new byte[Ultima4Objects.Length];
        host.LoadGame();
        Settle();
        Type(Ultima3Keys.Down);
        var session = host.Session!;
        Assert.True(session.CanSaveCopy);
        session.TakeEvents();
        var random = session.Random.Snapshot();
        var copy = new CapturedFiles();
        session.SaveCopy(copy);
        Assert.Empty(session.TakeEvents());
        Assert.Equal(random, session.Random.Snapshot());
        files.Written.Clear();
        Type(Ultima3Keys.ForCharacter('q')!.Value);
        Assert.Equal(files.Written.Keys.Order(), copy.Written.Keys.Order());
        foreach (var (name, content) in copy.Written)
            // Ultima4Party.Polls, the looks at the keyboard.
            Same(name, files.Written[name], [.. content], "PARTY.SAV", sizeof(uint), at: 0);
        // Not in a towne, where the original refuses, nor inside a command.
        Type(Ultima3Keys.ForCharacter('a')!.Value);
        Assert.False(session.CanSaveCopy);

        void Type(ushort key)
        {
            host.Type(key);
            Settle();
        }

        void Settle()
        {
            do
                host.Advance(1.0 / 60);
            while (host.HasKeys || !host.KeepsTime);
        }
    }

    [Fact]
    public void Ultima5CopiesWhatItsQuitSaves()
    {
        if (Ultima5HostTests.Start(Ultima5PresentationChoice.Dos) is not var (host, files, _, module))
            return;
        files.Written["SAVED.GAM"] = Ultima5PaceTests.Party(module, 0, 12);
        files.Written["SAVED.OOL"] = new byte[0x200];
        host.LoadGame();
        Settle();
        Type(Ultima5Keys.Down);
        Assert.True(host.Session.CanSaveCopy);
        var random = host.Session.Random.State;
        var state = host.Session.State.Save.ToArray();
        var copy = new CapturedFiles();
        host.Session.SaveCopy(copy);
        Assert.Equal(random, host.Session.Random.State);
        Assert.Equal(state, host.Session.State.Save);
        Type('Q');
        Assert.False(host.Session.CanSaveCopy);
        Type('Y');
        foreach (var (name, content) in copy.Written)
            // The strokes that the clocks have left to strike (Ultima5State.Strokes).
            Same(name, files.Written[name], [.. content], "SAVED.GAM", 1, at: 0x2DE);
        foreach (var (name, content) in copy.Written)
            files.Written[name] = content;
        var place = (host.Session.State.X, host.Session.State.Y, host.Session.State.Hour);
        host.LoadGame();
        Settle();
        Assert.Null(host.Failure);
        Assert.Equal(place, (host.Session.State.X, host.Session.State.Y, host.Session.State.Hour));

        void Type(ushort key)
        {
            host.Type(key);
            Settle();
        }

        void Settle()
        {
            do
                host.Advance(1.0 / 60);
            while (host.HasKeys || !host.KeepsTime);
        }
    }

    /// <summary>A copy is what the command to quit writes a moment later, but for the counts that go on while that command is given.</summary>
    private static void Same(string name, byte[] saved, byte[] copy, string counting, int length, int at)
    {
        if (name == counting)
            saved.AsSpan(at, length).CopyTo(copy.AsSpan(at));
        Assert.True(saved.AsSpan().SequenceEqual(copy), name);
    }
}
