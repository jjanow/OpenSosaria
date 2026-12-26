using Microsoft.Xna.Framework.Input;
using OpenSosaria.Client;
using OpenSosaria.Importer;

namespace OpenSosaria.Client.Tests;

public sealed class LauncherTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("opensosaria-launcher-").FullName;
    private readonly ClientSettings settings = new();
    private readonly StartupControls controls = new();
    private GameLibrary Library => new(Path.Combine(root, "library"));

    public void Dispose() => Directory.Delete(root, recursive: true);

    private Launcher Start(string? message = null) => new(Library, settings, controls, message);

    private static void Choose(Launcher launcher, string label)
    {
        var row = launcher.Page.Rows.ToList().FindIndex(row => row.Label.Trim() == label);
        Assert.True(row >= 0, $"No '{label}' among: {string.Join(" | ", launcher.Page.Rows.Select(row => row.Label))}");
        launcher.Click(row);
    }

    private static async Task Finish(Launcher launcher)
    {
        for (var wait = 0; wait < 500 && launcher.Page.Title == Launcher.Own("wait"); wait++)
        {
            await Task.Delay(10);
            launcher.Update();
        }
        Assert.NotEqual(Launcher.Own("wait"), launcher.Page.Title);
    }

    private string MakeModule(string game, params string[] packs)
    {
        var folder = Path.Combine(Library.Root, "modules", game, "module");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "module.json"), "{\"presentationPacks\":[" +
            string.Join(',', packs.Select(pack => $"{{\"id\":\"{pack}\"}}")) + "]}");
        return folder;
    }

    [Fact]
    public void EveryTextOfTheCatalogueExists()
    {
        foreach (var game in GameCatalog.All)
        {
            Launcher.Own("game-" + game.Id);
            Launcher.Own("needs-" + game.Id);
            foreach (var art in game.Art)
                Launcher.Own("art-" + art.Name);
            foreach (var option in game.Options)
            {
                Launcher.Own("option-" + option.Name);
                Launcher.Own($"option-{option.Name}-help");
                foreach (var value in option.Values)
                    Launcher.Own(value);
            }
            foreach (var part in GameImports.Needed(game.Id))
                Launcher.Own("part-" + part);
        }
        foreach (var part in new[] { SourcePart.PlayerFiles, SourcePart.Pc98, SourcePart.FmTowns, SourcePart.Amiga, SourcePart.IigsResources, SourcePart.IigsProgram })
            Launcher.Own("part-" + part);
        foreach (var action in StartupControls.KeyActions)
            Launcher.Own("key-" + action);
        foreach (var action in StartupControls.PadActions)
            Launcher.Own("pad-" + action);
    }

    [Fact]
    public void EveryButtonOfTheGamepadHasALine() =>
        Assert.Equal(new StartupControls { HasMap = true }.PadBindings.Values.Order(), StartupControls.PadActions.Order());

    [Fact]
    public void TheFocusPassesOverNotesAndGoesRound()
    {
        var launcher = Start();
        Choose(launcher, Launcher.Own("game-ultima1"));
        Assert.False(launcher.Page.Rows[0].TakesFocus);
        Assert.Equal(1, launcher.Focus);
        launcher.Move(-1);
        Assert.Equal(launcher.Page.Rows.Count - 1, launcher.Focus);
        launcher.Move(1);
        Assert.Equal(1, launcher.Focus);
        launcher.MoveFar(-5);
        Assert.Equal(1, launcher.Focus);
        launcher.MoveFar(50);
        Assert.Equal(launcher.Page.Rows.Count - 1, launcher.Focus);
    }

    [Fact]
    public void BackLeavesAPageAndThenTheLauncher()
    {
        var launcher = Start("The last game failed.");
        Assert.Equal("The last game failed.", launcher.Message);
        Choose(launcher, Launcher.Own("settings"));
        Assert.Null(launcher.Message);
        launcher.Back();
        Assert.Equal((Launcher.Own("title"), LauncherOutcome.Open), (launcher.Page.Title, launcher.Outcome));
        launcher.Back();
        Assert.Equal(LauncherOutcome.Quit, launcher.Outcome);
    }

    [Fact]
    public void ChangedSettingsAreKeptInTheLibrary()
    {
        var windows = 0;
        var launcher = new Launcher(Library, settings, controls) { WindowChanged = () => windows++ };
        Choose(launcher, Launcher.Own("settings"));
        launcher.Change(-1);
        launcher.Move(1);
        launcher.Activate();
        Choose(launcher, Launcher.Own("volume"));
        launcher.Change(-1);
        launcher.Change(-1);

        var read = ClientSettings.Load(Library.SettingsPath);
        Assert.Equal((ClientSettings.LargestScale, true, 90), (read.WindowScale, read.FullScreen, read.Volume));
        Assert.Equal(2, windows);
    }

    [Fact]
    public void ANewKeyChangesPlacesWithTheOldAndCanBeTakenBack()
    {
        var launcher = Start();
        Choose(launcher, Launcher.Own("settings"));
        Choose(launcher, Launcher.Own("keys"));
        launcher.Activate();
        Assert.Equal((StartupAction.Previous, false), launcher.Capturing);
        launcher.Capture(Keys.K);
        Assert.NotNull(launcher.Capturing);
        Assert.NotNull(launcher.Message);
        launcher.Capture(Keys.Down);
        Assert.Null(launcher.Capturing);

        var again = new StartupControls(ClientSettings.Load(Library.SettingsPath));
        Assert.Equal((Keys.Down, Keys.Up), (again.KeyFor(StartupAction.Previous), again.KeyFor(StartupAction.Next)));
        Assert.Equal((Keys.Up, Keys.Down), (again.Known(Keys.Down), again.Known(Keys.Up)));

        Choose(launcher, Launcher.Own("usual"));
        Assert.Empty(ClientSettings.Load(Library.SettingsPath).Keyboard);
        Assert.Equal(Keys.Up, controls.Known(Keys.Up));
    }

    [Fact]
    public void ANewButtonIsKept()
    {
        var launcher = Start();
        Choose(launcher, Launcher.Own("settings"));
        Choose(launcher, Launcher.Own("buttons"));
        Choose(launcher, Launcher.Own("pad-Confirm"));
        launcher.Capture(Buttons.B);
        var again = new StartupControls(ClientSettings.Load(Library.SettingsPath));
        Assert.Equal((Buttons.B, Buttons.A), (again.ButtonFor(StartupAction.Confirm), again.ButtonFor(StartupAction.Erase)));
        Assert.Equal(new StartupControls().PadBindings.Count, again.PadBindings.Count);
        Choose(launcher, Launcher.Own("pad-Confirm"));
        launcher.StopCapturing();
        Assert.Equal(Buttons.B, controls.ButtonFor(StartupAction.Confirm));
    }

    [Fact]
    public void AKeyOfTheNumberPadStandsForAnArrow()
    {
        Assert.True(controls.ChooseKey(StartupAction.Previous, Keys.NumPad8));
        Assert.Equal(Keys.Up, controls.Known(Keys.NumPad8));
        Assert.Null(controls.Known(Keys.Up));
        Assert.False(controls.ChooseKey(StartupAction.Previous, ScaledGame.FullScreenKey));
    }

    [Fact]
    public async Task AFolderWithoutGamesSaysSo()
    {
        settings.LastFolder = root;
        Directory.CreateDirectory(Path.Combine(root, "inner"));
        var launcher = Start();
        Choose(launcher, Launcher.Own("import"));
        Choose(launcher, "inner" + Path.DirectorySeparatorChar);
        Assert.Equal(Path.Combine(root, "inner"), launcher.Page.Rows[0].Label);
        Choose(launcher, Launcher.Own("folder-above"));
        Assert.Equal(root, launcher.Page.Rows[0].Label);
        Choose(launcher, Launcher.Own("use-folder"));
        await Finish(launcher);
        Assert.Equal(Launcher.Own("nothing-found"), launcher.Page.Rows[0].Label);
    }

    [Fact]
    public async Task ACopyThatCannotBeUsedIsNamedWithItsFault()
    {
        settings.LastFolder = root;
        var copy = Directory.CreateDirectory(Path.Combine(root, "u3")).FullName;
        File.WriteAllBytes(Path.Combine(copy, "EXODUS.COM"), [1]);
        File.WriteAllBytes(Path.Combine(copy, "BOOTUP.COM"), [1]);
        var launcher = Start();
        Choose(launcher, Launcher.Own("import"));
        Choose(launcher, Launcher.Own("use-folder"));
        await Finish(launcher);
        Assert.Equal(Launcher.Own("game-ultima3"), launcher.Page.Rows[0].Label);
        Assert.Contains(copy, launcher.Page.Rows[1].Label);
        Assert.DoesNotContain(launcher.Page.Rows, row => row.Label.Contains(Launcher.Own("import-game", Launcher.Own("game-ultima3"))));
    }

    [Fact]
    public void AFontFileIsCheckedBeforeItIsKept()
    {
        // The page of a module that cannot be read offers no choices.
        MakeModule(GameCatalog.Ultima1);
        var launcher = Start();
        Choose(launcher, Launcher.Own("game-ultima1"));
        Assert.DoesNotContain(launcher.Page.Rows, row => row.Label == Launcher.Own("play"));

        var file = Path.Combine(root, "font.bin");
        File.WriteAllBytes(file, new byte[3]);
        Assert.Throws<InvalidDataException>(() => GameCatalog.CheckFile(GameCatalog.AdapterFont, file));
        File.WriteAllBytes(file, new byte[2048]);
        GameCatalog.CheckFile(GameCatalog.AdapterFont, file);
    }

    [Fact]
    public void OnlyArtInTheModuleIsOffered()
    {
        var game = GameCatalog.Find(GameCatalog.Ultima2);
        Assert.Empty(GameCatalog.ArtFor(game, new HashSet<string> { "dos" }));
        Assert.Contains(GameCatalog.ArtFor(game, new HashSet<string> { "dos", OpenSosaria.Data.Ultima2Pc98Presentation.PackId }),
            art => art.Name == "pc98");
    }

    [Fact]
    public void PartsUsedBeforeAreAddedToThoseFoundNow()
    {
        var there = Directory.CreateDirectory(Path.Combine(root, "dos")).FullName;
        var before = new Dictionary<string, string>
        {
            [SourcePart.Rules] = there, [SourcePart.PlayerFiles] = Path.Combine(root, "gone"), [SourcePart.Amiga] = "old.adf"
        };
        var sources = GameLibrary.Combine(before, new Dictionary<string, string> { [SourcePart.Amiga] = "new.adf" }, out var gone);
        Assert.Equal((there, "new.adf", 2), (sources[SourcePart.Rules], sources[SourcePart.Amiga], sources.Count));
        Assert.Equal([SourcePart.PlayerFiles], gone);
    }

    [Fact]
    public void AFailedImportKeepsTheModuleBefore()
    {
        var module = MakeModule(GameCatalog.Ultima3, "dos");
        var empty = Directory.CreateDirectory(Path.Combine(root, "empty")).FullName;
        var refusal = Assert.ThrowsAny<Exception>(() =>
            Library.Import(GameCatalog.Ultima3, new Dictionary<string, string> { [SourcePart.Rules] = empty }));
        Assert.True(GameImports.IsRefusal(refusal));
        Assert.Equal(module, Library.ModuleOf(GameCatalog.Ultima3));
        Assert.Equal([module], Directory.GetDirectories(Path.GetDirectoryName(module)!));
    }

    [Fact]
    public void AnExchangeCutOffIsPutRight()
    {
        var module = MakeModule(GameCatalog.Ultima4, "dos");
        Directory.Move(module, module + ".old");
        Assert.Null(Library.ModuleOf(GameCatalog.Ultima4));
        Library.Repair();
        Assert.Equal(module, Library.ModuleOf(GameCatalog.Ultima4));
    }

    [Fact]
    public void TheHostStartsNothingElseWhenTheLauncherIsLeft()
    {
        List<IReadOnlyList<string>> started = [];
        Assert.Equal(0, LauncherHost.Run(Library, arguments => { started.Add(arguments); return (0, ""); }));
        Assert.Equal([LauncherHost.WindowCommand, "--library", Library.Root], Assert.Single(started));
    }

    [Fact]
    public void TheHostShowsWhyAGameDidNotStart()
    {
        settings.LastGame = GameCatalog.Ultima1;
        settings.Save(Library.SettingsPath);
        List<IReadOnlyList<string>> started = [];
        Assert.Equal(0, LauncherHost.Run(Library, arguments =>
        {
            started.Add(arguments);
            return (started.Count == 1 ? LauncherHost.PlayCode : 0, "");
        }));
        Assert.Equal(2, started.Count);
        Assert.Equal(LauncherHost.MessageOption, started[1][3]);
    }

    [Theory]
    [InlineData("ALSA lib: no card\nUltima I preview failed. No map.\nAL lib: closed\n", "Ultima I preview failed. No map.")]
    [InlineData("Unhandled exception. System.Exception: x\n   at A()\n", "Unhandled exception. System.Exception: x")]
    [InlineData("  \n", null)]
    public void TheErrorLineIsFoundAmongTheRest(string errors, string? line) => Assert.Equal(line, LauncherHost.ErrorLine(errors));

    [Fact]
    public void CommonOptionsAreTakenOffTheCommandLine()
    {
        var taken = ClientOptions.Take(["--preview-ultima1", "m", "--settings", "s.json", "p"])!;
        Assert.Equal(["--preview-ultima1", "m", "p"], taken.Rest);
        Assert.Equal("s.json", taken.SettingsPath);
        Assert.Null(ClientOptions.Take(["--library"]));
        Assert.Null(ClientOptions.Take(["--settings", "a", "--settings", "b"]));
    }

    [Fact]
    public void TheLookIsChosenHereOrInAGameAndAnUnknownOneIsPassedOver()
    {
        var launcher = Start();
        Choose(launcher, Launcher.Own("settings"));
        Choose(launcher, Launcher.Own("look"));
        Assert.Equal("greyscale", ClientSettings.Load(Library.SettingsPath).Look);
        launcher.Change(-1);
        Assert.Equal(ColorLook.Plain, settings.Look);
        SharedOption.For(settings)[0].Next();
        Assert.Equal("greyscale", settings.Look);
        settings.Look = "gone";
        settings.Save(Library.SettingsPath);
        Assert.Equal(ColorLook.Plain, ClientSettings.Load(Library.SettingsPath).Look);
    }

    /// <summary>The list of a module imported from the player's files, which is all the launcher reads, or null without one.</summary>
    private string? UseModule(string game, string name)
    {
        if (Environment.GetEnvironmentVariable($"OPENSOSARIA_{name}_MODULE") is not { } directory)
            return null;
        var module = MakeModule(game);
        File.Copy(Path.Combine(directory, "module.json"), Path.Combine(module, "module.json"), overwrite: true);
        return module;
    }

    private void MakeSave(string game, string folder, string name)
    {
        Directory.CreateDirectory(folder);
        var party = new OpenSosaria.Core.Ultima4Party(new byte[OpenSosaria.Core.Ultima4Party.Length]) { Size = 1 }.ToFile();
        System.Text.Encoding.ASCII.GetBytes(name).CopyTo(party, NameAt(party));
        File.WriteAllBytes(Path.Combine(folder, "PARTY.SAV"), party);
        Assert.Equal([name], SaveSlots.In(game, folder)!.Names);

        static int NameAt(byte[] party)
        {
            for (var at = 0; at < party.Length; at++)
            {
                var changed = party.ToArray();
                changed[at] = (byte)'A';
                if (new OpenSosaria.Core.Ultima4Party(changed).Members[0].Name == "A")
                    return at;
            }
            throw new InvalidOperationException();
        }
    }

    [Fact]
    public void AnAutosaveReplacesNothingUnasked()
    {
        if (UseModule("ultima4", "U4") is null)
            return;
        var (own, second) = (Library.PlayerFolder("ultima4", 1), Library.PlayerFolder("ultima4", 2));
        MakeSave("ultima4", own, "Ann");
        // A slot with a file of any kind is not free.
        Directory.CreateDirectory(second);
        File.WriteAllText(Path.Combine(second, "map"), "explored");
        MakeSave("ultima4", AutosaveFolder.For(own), "Bob");
        var launcher = Start();
        Choose(launcher, Launcher.Own("game-ultima4"));
        Assert.Contains("Ann", launcher.Page.Rows.Single(row => row.Label == Launcher.Own("option-save-folder")).Value);
        Choose(launcher, Launcher.Own("autosave-continue"));
        Assert.Contains(launcher.Page.Rows, row => row.Label.Contains("Ann") && !row.TakesFocus);
        Choose(launcher, Launcher.Own("autosave-to-free", 3));
        Assert.Equal((LauncherOutcome.Play, "ultima4", "3"), (launcher.Outcome, settings.LastGame, settings.Game("ultima4").Options[GameCatalog.SaveFolder]));
        Assert.Equal(["Bob"], SaveSlots.In("ultima4", Library.PlayerFolder("ultima4", 3))!.Names);
        Assert.Equal(["Ann"], SaveSlots.In("ultima4", own)!.Names);
        settings.Game("ultima4").Options[GameCatalog.SaveFolder] = "1";
        launcher = Start();
        Choose(launcher, Launcher.Own("game-ultima4"));
        Choose(launcher, Launcher.Own("option-save-folder"));
        Assert.Contains(launcher.Page.Rows, row => row.Label == Launcher.Own("slot", 5, Launcher.Own("slot-empty")));
        launcher.Back();
        Choose(launcher, Launcher.Own("autosave-continue"));
        Choose(launcher, Launcher.Own("autosave-replace", 1));
        Assert.Equal(["Bob"], SaveSlots.In("ultima4", own)!.Names);
    }

    [Fact]
    public void AkalabethKeepsGamesOnlyIfAsked()
    {
        if (UseModule("akalabeth", "AK") is not { } module)
            return;
        var game = GameCatalog.Find("akalabeth");
        Assert.Equal(["--preview-title", module], GameCatalog.Arguments(game, Library, settings));
        settings.Game("akalabeth").Options[GameCatalog.KeepGame] = GameCatalog.On;
        settings.Resumes = true;
        var folder = Library.PlayerFolder("akalabeth", 1);
        Assert.Equal(["--preview-title", module, "--saves", folder], GameCatalog.Arguments(game, Library, settings));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, SaveSlots.AkalabethFile), "{}");
        Assert.Equal(["--preview-title", module, "--saves", folder, "--resume"], GameCatalog.Arguments(game, Library, settings));
        var launcher = Start();
        Choose(launcher, Launcher.Own("game-akalabeth"));
        Choose(launcher, Launcher.Own("new-game"));
        Assert.Equal(LauncherOutcome.Open, launcher.Outcome);
        Choose(launcher, Launcher.Own("new-game-start"));
        Assert.Equal((LauncherOutcome.Play, false), (launcher.Outcome, settings.Resumes));
        Assert.True(Program.TryReadAkalabethOptions(["--saves", folder, "--resume"], out _, out var saves, out var resumes) && saves == folder && resumes);
        Assert.False(Program.TryReadAkalabethOptions(["--resume"], out _, out _, out _));
    }

    [Fact]
    public void DamagedSettingsAreRefused()
    {
        var path = Path.Combine(root, "settings.json");
        File.WriteAllText(path, "{ nonsense");
        Assert.Throws<InvalidDataException>(() => ClientSettings.Load(path));
    }

    [Theory]
    [InlineData("one two three", 7, "one two|three")]
    [InlineData("/home/player/games", 6, "/home/|player|/games")]
    [InlineData("  a b", 3, "  a|b")]
    [InlineData("", 5, "")]
    public void LongTextsGoOnBelow(string text, int width, string lines) =>
        Assert.Equal(lines.Split('|'), LauncherLayout.Wrap(text, width, part => part.Length));

    [Fact]
    public void ALongListScrollsToTheFocusAndIsHitWhereItShows()
    {
        var page = new LauncherPage("", [new("note"), .. Enumerable.Range(0, 40).Select(number => new LauncherRow($"{number}", "x", Change: _ => { }))]);
        var layout = new LauncherLayout(page, text => text.Length);
        Assert.True(layout.Scrolls);
        Assert.Equal(0, layout.ScrollTo(1, 100));
        var bottom = layout.ScrollTo(40, 0);
        Assert.Equal(layout.LargestScroll, bottom);
        Assert.Equal(40, layout.InSight(bottom).Last().Row);
        Assert.Equal(40, layout.At(new(100, layout.ListBottom - 1), bottom)!.Value.Row);
        Assert.Equal((1, -1), layout.At(new(LauncherLayout.ValueLeft + 2, LauncherLayout.ListTop + LauncherLayout.LineHeight), 0));
        Assert.Null(layout.At(new(100, layout.ListBottom + 1), 0));
    }

    [Fact]
    public void ThePictureStandsInTheMiddleOfTheScreen()
    {
        Assert.Equal(new(160, 0, 1600, 1200), ScaledGame.Place(new(400, 300), new(1920, 1200), wholeMultiples: true));
        Assert.Equal(new(310, 0, 1300, 975), ScaledGame.Place(new(400, 300), new(1920, 975), wholeMultiples: false));
        Assert.Equal(new(200, 150), ScaledGame.ToPicture(new(960, 600), new(400, 300), new(1920, 1200), true));
        Assert.Null(ScaledGame.ToPicture(new(10, 600), new(400, 300), new(1920, 1200), true));
        Assert.Equal(1, ScaledGame.LargestScaleFor(new(1088, 704), new(1920, 1080)));
    }

    [Fact]
    public void ALongMessageMakesTheListShorter()
    {
        var page = new LauncherPage("", [.. Enumerable.Range(0, 17).Select(number => new LauncherRow($"{number}", Activate: () => { }))]);
        Assert.False(new LauncherLayout(page, text => text.Length, "a\nb").Scrolls);
        var layout = new LauncherLayout(page, text => text.Length, string.Join('\n', Enumerable.Repeat("line", 10)));
        Assert.True(layout.Scrolls);
        Assert.True(layout.FootTop + layout.Foot.Count * LauncherLayout.LineHeight <= LauncherLayout.Height - LauncherLayout.LineHeight);
        Assert.Null(layout.At(new(100, layout.FootTop + 1), 0));
        Assert.Equal(16, layout.InSight(layout.ScrollTo(16, 0)).Last().Row);
    }

    [Fact]
    public void NoFileEndsTheSearch()
    {
        var random = new Random(204);
        foreach (var (name, length) in new[] { ("a.adf", 901_120), ("b.adf", 700), ("c.ipf", 5_000), ("d.dsk", 143_360), ("e.d13", 116_480), ("f#b3db02r", 90), ("f#b3db02", 90) })
        {
            var bytes = new byte[length];
            random.NextBytes(bytes);
            if (name == "a.adf")
                "DOS\0"u8.CopyTo(bytes);
            if (name == "c.ipf")
                "CAPS"u8.CopyTo(bytes);
            File.WriteAllBytes(Path.Combine(root, name), bytes);
        }
        foreach (var name in new[] { "OUT.EXE", "TCD.BIN", "ULTIMAII.COM", "U2TILE.BIN", "SCORE.DAT", "EXODUS.COM", "BOOTUP.COM", "AVATAR.EXE", "TITLE.EXE" })
        {
            var bytes = new byte[random.Next(50_000)];
            random.NextBytes(bytes);
            File.WriteAllBytes(Path.Combine(root, name), bytes);
        }
        var found = GameImports.Find(root);
        Assert.All(found.Sources, source => Assert.NotNull(source.Problem));
        Assert.DoesNotContain(found.Sources, source => source.Path.EndsWith(".dsk", StringComparison.Ordinal));
    }

    [Fact]
    public void TheQuestionToQuitFitsTheSmallestWindow()
    {
        var window = new Microsoft.Xna.Framework.Point(Apple2HighResolution.Width, StartupTextView.Height);
        Assert.Equal(LeaveBox.BoxPlace(window), Microsoft.Xna.Framework.Rectangle.Intersect(new(0, 0, window.X, window.Y), LeaveBox.BoxPlace(window)));
        Assert.False(LeaveBox.Stay.Intersects(LeaveBox.Quit));
        Assert.False(StartupControls.CanChoose(ScaledGame.LeaveKey));
    }

    [Fact]
    public void ThePlayerDiskGoesWithTheFilesItWasFoundWith()
    {
        Dictionary<string, string> before = new() { [SourcePart.Rules] = root, [SourcePart.PlayerFiles] = root, [SourcePart.FmTowns] = root };
        Dictionary<string, string> whole = new() { [SourcePart.Rules] = "new" };
        Assert.Equal([SourcePart.FmTowns, SourcePart.Rules], GameLibrary.Combine(before, whole, out _).Keys.Order(StringComparer.Ordinal));
        Dictionary<string, string> art = new() { [SourcePart.FmTowns] = "new" };
        Assert.Equal(root, GameLibrary.Combine(before, art, out _)[SourcePart.PlayerFiles]);
    }

    /// <summary>Finds and imports the player's own copies in the folder that OPENSOSARIA_GAMES names.</summary>
    [Fact]
    public void TheGamesInAFolderAreFoundImportedAndCanBeStarted()
    {
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_GAMES") is not { Length: > 0 } folder)
            return;
        var found = GameImports.Find(folder);
        var games = GameCatalog.All.Where(game => GameImports.Needed(game.Id).All(found.Of(game.Id).ContainsKey)).ToArray();
        Assert.NotEmpty(games);
        foreach (var game in games)
        {
            Library.Import(game.Id, found.Of(game.Id));
            Library.Import(game.Id, found.Of(game.Id));
            var art = GameCatalog.ArtFor(game, GameCatalog.Packs(Library.ModuleOf(game.Id)!));
            foreach (var (part, name) in new[] { (SourcePart.Amiga, "amiga"), (SourcePart.Pc98, "pc98"), (SourcePart.FmTowns, "fmtowns"), (SourcePart.IigsResources, "dos") })
                if (found.Of(game.Id).ContainsKey(part))
                    Assert.Contains(art, choice => choice.Name == name);
            foreach (var choice in art)
            {
                settings.Game(game.Id).Options[GameCatalog.Art] = choice.Name;
                var arguments = GameCatalog.Arguments(game, Library, settings);
                Assert.Equal(choice.Argument is not null, choice.Argument is not null && arguments.Contains(choice.Argument));
            }
            TryToPlay(game.Id, LauncherOutcome.Play);
        }
        // With a folder in the place of the settings, the choice cannot be kept, and no other game must start instead.
        File.Delete(Library.SettingsPath);
        Directory.CreateDirectory(Library.SettingsPath);
        TryToPlay(games[0].Id, LauncherOutcome.Open);

        void TryToPlay(string game, LauncherOutcome outcome)
        {
            var launcher = Start();
            Choose(launcher, Launcher.Own("game-" + game));
            Choose(launcher, Launcher.Own("play"));
            Assert.Equal(outcome, launcher.Outcome);
        }
    }
}
