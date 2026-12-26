using System.Globalization;
using System.Resources;
using Microsoft.Xna.Framework.Input;
using OpenSosaria.Importer;

namespace OpenSosaria.Client;

/// <summary>One line of a launcher page. A line that does nothing is a note, and the focus passes over it.</summary>
/// <param name="Value">What is chosen now, shown at the right, or null.</param>
/// <param name="Activate">What choosing the line does.</param>
/// <param name="Change">Goes to the next value, or with -1 to the one before.</param>
/// <param name="Help">What is shown at the bottom while the line is in focus.</param>
internal sealed record LauncherRow(string Label, string? Value = null, Action? Activate = null, Action<int>? Change = null, string? Help = null)
{
    internal bool TakesFocus => Activate is not null || Change is not null;
}

internal sealed record LauncherPage(string Title, IReadOnlyList<LauncherRow> Rows);

/// <summary>How the launcher ended.</summary>
internal enum LauncherOutcome { Open, Quit, Play }

/// <summary>
/// The launcher's pages and what can be done on them, without the window. Keyboard, mouse and gamepad all come down to moving the
/// focus, choosing a line, changing its value and going back.
/// </summary>
internal sealed class Launcher
{
    private static readonly ResourceManager Texts = new("OpenSosaria.Client.LauncherText", typeof(Launcher).Assembly);
    private static readonly EnumerationOptions Entries = new() { IgnoreInaccessible = true, AttributesToSkip = 0 };

    private sealed class OpenPage(Func<LauncherPage> build)
    {
        internal Func<LauncherPage> Build { get; } = build;
        internal int Focus { get; set; }
    }

    private readonly GameLibrary library;
    private readonly ClientSettings settings;
    private readonly StartupControls controls;
    private readonly Stack<OpenPage> pages = new();
    private Task<Action>? work;
    private CancellationTokenSource? cancelWork;

    internal Launcher(GameLibrary library, ClientSettings settings, StartupControls controls, string? message = null)
    {
        (this.library, this.settings, this.controls, Message) = (library, settings, controls, message);
        // The page of keys offers that of the map, whichever games have it switched on.
        controls.HasMap = true;
        Open(HomePage);
        var last = GameCatalog.All.TakeWhile(game => game.Id != settings.LastGame).Count();
        if (last < GameCatalog.All.Count)
            pages.Peek().Focus = last;
    }

    internal LauncherPage Page { get; private set; } = new("", []);
    internal int Focus => pages.Peek().Focus;
    /// <summary>What went wrong or was done last, until the next choice.</summary>
    internal string? Message { get; private set; }
    internal LauncherOutcome Outcome { get; private set; }
    /// <summary>The action that waits for its new key or button.</summary>
    internal (StartupAction Action, bool Pad)? Capturing { get; private set; }
    /// <summary>Changes whenever there is something new to draw.</summary>
    internal int Revision { get; private set; }
    /// <summary>Called when the size or state of the window was chosen.</summary>
    internal Action WindowChanged { get; init; } = () => { };

    internal static string Own(string name) => Texts.GetString(name) ?? throw new MissingManifestResourceException(name);
    internal static string Own(string name, params object[] values) => string.Format(CultureInfo.CurrentCulture, Own(name), values);
    private static string GameName(string id) => Own("game-" + id);

    /// <summary>Takes in what background work has finished.</summary>
    internal void Update()
    {
        if (work is not { IsCompleted: true } done)
            return;
        work = null;
        cancelWork?.Dispose();
        cancelWork = null;
        Return();
        if (done.IsCompletedSuccessfully)
            done.Result();
        else if (!done.IsCanceled)
            Message = done.Exception!.GetBaseException().Message;
        Refresh();
    }

    internal void Move(int by)
    {
        if (Page.Rows.Any(row => row.TakesFocus))
        {
            var count = Page.Rows.Count;
            var next = Focus;
            do
                next = (next + by + count) % count;
            while (!Page.Rows[next].TakesFocus);
            pages.Peek().Focus = next;
        }
        Revision++;
    }

    /// <summary>Moves by several lines and stops at the ends.</summary>
    internal void MoveFar(int by)
    {
        for (var step = 0; step < Math.Abs(by); step++)
        {
            var before = Focus;
            Move(Math.Sign(by));
            if (Math.Sign(Focus - before) == Math.Sign(by))
                continue;
            pages.Peek().Focus = before;
            break;
        }
    }

    /// <summary>Puts the focus on a line and chooses it. A line with values goes to the next one, or the one before.</summary>
    internal void Click(int row, int change = 1)
    {
        if (row < 0 || row >= Page.Rows.Count || !Page.Rows[row].TakesFocus)
            return;
        pages.Peek().Focus = row;
        if (Page.Rows[row].Activate is null)
            Change(change);
        else
            Activate();
    }

    internal void Activate()
    {
        if (Focus >= Page.Rows.Count || Page.Rows[Focus] is not { TakesFocus: true } row)
            return;
        Message = null;
        if (row.Activate is { } activate)
            activate();
        else
            row.Change!(1);
        Refresh();
    }

    internal void Change(int by)
    {
        if (Focus >= Page.Rows.Count || Page.Rows[Focus].Change is not { } change)
            return;
        Message = null;
        change(by);
        Refresh();
    }

    /// <summary>Goes to the page before. From the first page it leaves, and from work under way it stops the work if it can.</summary>
    internal void Back()
    {
        Message = null;
        if (work is not null)
            cancelWork?.Cancel();
        else if (pages.Count > 1)
            Return();
        else
            Outcome = LauncherOutcome.Quit;
        Refresh();
    }

    /// <summary>Gives the waiting action a key. One that cannot be used is refused and the wait goes on.</summary>
    internal void Capture(Keys key)
    {
        if (Capturing is not { Pad: false } waiting)
            return;
        if (controls.ChooseKey(waiting.Action, key))
            KeepControls();
        else
            Message = Own("key-refused", StartupControls.Label(key));
        Refresh();
    }

    internal void Capture(Buttons button)
    {
        if (Capturing is { Pad: true } waiting && controls.ChooseButton(waiting.Action, button))
            KeepControls();
        Refresh();
    }

    internal void StopCapturing()
    {
        (Capturing, Message) = (null, null);
        Refresh();
    }

    /// <summary>Builds the page again, after something outside the launcher changed the settings.</summary>
    internal void Refresh()
    {
        Page = pages.Peek().Build();
        var focus = Math.Clamp(Focus, 0, Math.Max(0, Page.Rows.Count - 1));
        // The nearest line that does something, first below and then above.
        pages.Peek().Focus = Enumerable.Range(focus, Page.Rows.Count - focus).Concat(Enumerable.Range(0, focus).Reverse())
            .FirstOrDefault(index => Page.Rows[index].TakesFocus, focus);
        Revision++;
    }

    private void Open(Func<LauncherPage> build)
    {
        pages.Push(new(build));
        Refresh();
    }

    private void Return() => pages.Pop();

    private LauncherRow BackRow() => new(Own("back"), Activate: Back);

    private bool Save()
    {
        try
        {
            settings.Save(library.SettingsPath);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Message = Own("not-saved", exception.Message);
            return false;
        }
    }

    private LauncherPage HomePage() => new(Own("title"),
    [
        .. GameCatalog.All.Select(game => new LauncherRow(GameName(game.Id), Own(library.ModuleOf(game.Id) is null ? "not-imported" : "ready"),
            () => Open(() => GamePage(game)))),
        new(Own("import"), Activate: OpenImport, Help: Own("import-help")),
        new(Own("settings"), Activate: () => Open(SettingsPage)),
        new(Own("quit"), Activate: () => Outcome = LauncherOutcome.Quit)
    ]);

    private LauncherPage GamePage(GameEntry game)
    {
        List<LauncherRow> rows = [];
        var chosen = settings.Game(game.Id);
        if (library.ModuleOf(game.Id) is not { } module)
            rows.Add(new(Own("needs-" + game.Id)));
        else if (PacksOf(module, out var problem) is not { } packs)
            rows.Add(new(Own("module-unusable", problem!)));
        else
        {
            var keeps = GameCatalog.KeepsGames(game, settings);
            var slot = GameLibrary.SlotOf(game.Id, settings);
            var kept = keeps ? SaveSlots.In(game.Id, library.PlayerFolder(game.Id, slot)) : null;
            if (game.Id == GameCatalog.Akalabeth && kept is not null)
            {
                rows.Add(new(Own("resume"), Activate: () => Play(game, resumes: true)));
                rows.Add(new(Own("new-game"), Activate: () => Open(() => NewGamePage(game, kept))));
            }
            else
                rows.Add(new(Own("play"), Activate: () => Play(game)));
            if (keeps)
            {
                if (SaveSlots.In(game.Id, AutosaveFolder.For(library.PlayerFolder(game.Id, slot))) is { } autosave)
                    rows.Add(new(Own("autosave-continue"), Described(autosave), () => Open(() => AutosavePage(game, slot)), Help: Own("autosave-continue-help")));
                rows.Add(new(Own("option-" + GameCatalog.SaveFolder), Slot(slot, kept), () => Open(() => SlotsPage(game)),
                    by => ChooseSlot(game, Wrap(slot - 1 + by, game.SaveFolders) + 1), Own($"option-{GameCatalog.SaveFolder}-help")));
            }
            var art = GameCatalog.ArtFor(game, packs);
            if (art.Count > 0)
                rows.Add(Choice(chosen, GameCatalog.Art, [.. art.Select(choice => choice.Name)], value => Own("art-" + value)));
            foreach (var option in game.Options.Where(option => option.Needs is null || packs.Contains(option.Needs)))
                rows.Add(option.IsFile
                    ? new(Own("option-" + option.Name), chosen.Options.GetValueOrDefault(option.Name) ?? Own("none"),
                        () => OpenFile(chosen, option), Help: Own($"option-{option.Name}-help"))
                    : Choice(chosen, option.Name, option.Values, value => Own(value)));
        }
        rows.Add(new(Own("import"), Activate: OpenImport, Help: Own("import-help")));
        rows.Add(BackRow());
        return new(GameName(game.Id), rows);
    }

    private void Play(GameEntry game, bool resumes = false)
    {
        (settings.LastGame, settings.Resumes) = (game.Id, resumes);
        // The game and its choices are read from the file.
        if (Save())
            Outcome = LauncherOutcome.Play;
    }

    private void ChooseSlot(GameEntry game, int slot)
    {
        settings.Game(game.Id).Options[GameCatalog.SaveFolder] = slot.ToString(CultureInfo.InvariantCulture);
        Save();
    }

    private static string Slot(int number, SavedGame? saved) => Own("slot", number, saved is null ? Own("slot-empty") : Described(saved));

    /// <summary>When a game was saved and by whom.</summary>
    private static string Described(SavedGame saved)
    {
        var date = saved.SavedAt.ToString("g", CultureInfo.CurrentCulture);
        return saved.Names.Count == 0 ? date : Own("slot-saved", date, string.Join(", ", saved.Names));
    }

    /// <summary>All folders for saved games, with what is in each, and the autosaves beside them.</summary>
    private LauncherPage SlotsPage(GameEntry game)
    {
        List<LauncherRow> rows = [];
        for (var number = 1; number <= game.SaveFolders; number++)
        {
            var slot = number;
            var folder = library.PlayerFolder(game.Id, slot);
            rows.Add(new(Slot(slot, SaveSlots.In(game.Id, folder)), Activate: () =>
            {
                ChooseSlot(game, slot);
                Return();
            }, Help: Own($"option-{GameCatalog.SaveFolder}-help")));
            if (SaveSlots.In(game.Id, AutosaveFolder.For(folder)) is { } autosave)
                rows.Add(new("   " + Own("autosave-of", Described(autosave)), Activate: () => Open(() => AutosavePage(game, slot)), Help: Own("autosave-continue-help")));
        }
        rows.Add(BackRow());
        return new(Own("option-" + GameCatalog.SaveFolder), rows);
    }

    /// <summary>Asks where an autosave goes. The player's own saved game is only replaced if that is chosen here.</summary>
    private LauncherPage AutosavePage(GameEntry game, int slot)
    {
        List<LauncherRow> rows = [];
        var folder = library.PlayerFolder(game.Id, slot);
        if (SaveSlots.In(game.Id, AutosaveFolder.For(folder)) is { } autosave)
        {
            rows.Add(new(Own("autosave-of", Described(autosave))));
            if (SaveSlots.In(game.Id, folder) is { } own)
                rows.Add(new(Own("autosave-own", slot, Described(own))));
            var free = Enumerable.Range(1, game.SaveFolders).Where(number => SaveSlots.IsFree(library.PlayerFolder(game.Id, number))).ToArray();
            if (SaveSlots.IsFree(folder))
                rows.Add(new(Own("autosave-play"), Activate: () => Restore(slot)));
            else
            {
                if (free.Length > 0)
                    rows.Add(new(Own("autosave-to-free", free[0]), Activate: () => Restore(free[0])));
                rows.Add(new(Own("autosave-replace", slot), Activate: () => Restore(slot)));
            }
        }
        rows.Add(BackRow());
        return new(Own("autosave-continue"), rows);

        void Restore(int to)
        {
            try
            {
                library.Restore(game.Id, slot, to);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Message = Own("not-saved", exception.Message);
                return;
            }
            ChooseSlot(game, to);
            Play(game, resumes: true);
        }
    }

    /// <summary>A new game of Akalabeth takes the place of the kept one when the player leaves it, so it is asked for.</summary>
    private LauncherPage NewGamePage(GameEntry game, SavedGame kept) => new(Own("new-game"),
    [
        new(Own("new-game-replaces", Described(kept))),
        new(Own("new-game-start"), Activate: () => Play(game)),
        BackRow()
    ]);

    private static HashSet<string>? PacksOf(string module, out string? problem)
    {
        try
        {
            problem = null;
            return GameCatalog.Packs(module);
        }
        catch (Exception exception) when (GameImports.IsRefusal(exception))
        {
            problem = exception.Message;
            return null;
        }
    }

    private LauncherRow Choice(GameSettings chosen, string name, IReadOnlyList<string> values, Func<string, string> label)
    {
        var now = Math.Max(0, values.ToList().IndexOf(chosen.Options.GetValueOrDefault(name) ?? values[0]));
        return new(Own("option-" + name), label(values[now]), Change: by =>
        {
            chosen.Options[name] = values[Wrap(now + by, values.Count)];
            Save();
        }, Help: Own($"option-{name}-help"));
    }

    private static int Wrap(int index, int count) => (index % count + count) % count;

    private LauncherPage SettingsPage()
    {
        return new(Own("settings"),
        [
            new(Own("window-size"), Own("times", settings.WindowScale), Change: by =>
            {
                settings.WindowScale = Wrap(settings.WindowScale - 1 + by, ClientSettings.LargestScale) + 1;
                Window();
            }, Help: Own("window-size-help")),
            new(Own("full-screen"), OnOff(settings.FullScreen), Change: _ =>
            {
                settings.FullScreen = !settings.FullScreen;
                Window();
            }, Help: Own("full-screen-help", StartupControls.Label(ScaledGame.FullScreenKey), StartupControls.Label(ScaledGame.LeaveKey),
                controls.PadLabel(StartupAction.Exit))),
            new(Own("whole-multiples"), OnOff(settings.WholeMultiples), Change: _ =>
            {
                settings.WholeMultiples = !settings.WholeMultiples;
                Save();
            }, Help: Own("whole-multiples-help")),
            new(Own("look"), Own("look-" + settings.Look), Change: by =>
            {
                settings.Look = ClientSettings.After(ColorLook.Names, settings.Look, by);
                Save();
            }, Help: Own("look-help")),
            new(Own("pace"), Own("pace-" + settings.Pace), Change: by =>
            {
                settings.Pace = ClientSettings.After(ClientSettings.Paces, settings.Pace, by);
                Save();
            }, Help: Own("pace-help")),
            new(Own("autosave"), OnOff(settings.Autosave), Change: _ =>
            {
                settings.Autosave = !settings.Autosave;
                Save();
            }, Help: Own("autosave-help")),
            new(Own("volume"), Own("percent", settings.Volume), Change: by =>
            {
                settings.Volume = Wrap(settings.Volume / ClientSettings.VolumeStep + by, ClientSettings.FullVolume / ClientSettings.VolumeStep + 1) *
                    ClientSettings.VolumeStep;
                Save();
            }),
            new(Own("keys"), Activate: () => Open(() => ControlsPage(pad: false)), Help: Own("keys-help")),
            new(Own("buttons"), Activate: () => Open(() => ControlsPage(pad: true)), Help: Own("buttons-help")),
            BackRow()
        ]);

        void Window()
        {
            Save();
            WindowChanged();
        }
    }

    private static string OnOff(bool on) => Own(on ? GameCatalog.On : GameCatalog.Off);

    private LauncherPage ControlsPage(bool pad)
    {
        var actions = pad ? StartupControls.PadActions : StartupControls.KeyActions;
        return new(Own(pad ? "buttons" : "keys"),
        [
            .. actions.Select(action => new LauncherRow(Own((pad ? "pad-" : "key-") + action),
                Capturing == (action, pad) ? Own(pad ? "press-button" : "press-key") :
                    pad ? controls.PadLabel(action) : controls.KeyboardLabel(action),
                () => Capturing = (action, pad))),
            new(Own("usual"), Activate: () =>
            {
                (pad ? settings.Gamepad : settings.Keyboard).Clear();
                controls.Reset(settings);
                Save();
            }),
            BackRow()
        ]);
    }

    private void KeepControls()
    {
        controls.Keep(settings);
        (Capturing, Message) = (null, null);
        Save();
    }

    // Folders and files

    private void OpenImport() => OpenFolder(Own("import"), null, folder =>
    {
        settings.LastFolder = folder;
        Save();
        Work(Own("looking", folder), cancel =>
        {
            var found = GameImports.Find(folder, cancel);
            return () => Open(() => FoundPage(found));
        }, canCancel: true);
    });

    private void OpenFile(GameSettings chosen, GameOption option) => OpenFolder(Own("option-" + option.Name), path =>
    {
        try
        {
            GameCatalog.CheckFile(option.Name, path);
        }
        catch (Exception exception) when (GameImports.IsRefusal(exception))
        {
            Message = exception.Message;
            return;
        }
        chosen.Options[option.Name] = path;
        Leave();
    }, null, () =>
    {
        chosen.Options.Remove(option.Name);
        Leave();
    });

    /// <summary>Keeps a chosen file and goes back to the game's page.</summary>
    private void Leave()
    {
        Return();
        Save();
    }

    /// <summary>Opens the list of folders. It ends in the use of a folder, or of a file in one.</summary>
    private void OpenFolder(string title, Action<string>? useFile, Action<string>? useFolder, Action? useNone = null)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var folder = settings.LastFolder is { } last && Directory.Exists(last) ? last : home;
        Open(() =>
        {
            List<LauncherRow> rows = [new(folder ?? Own("drives"))];
            if (useNone is not null)
                rows.Add(new(Own("none"), Activate: useNone));
            if (folder is null)
            {
                rows.AddRange(DriveInfo.GetDrives().Select(drive => FolderRow(drive.Name, drive.Name)));
                rows.Add(BackRow());
                return new(title, rows);
            }
            if (useFolder is not null)
                rows.Add(new(Own("use-folder"), Activate: () => useFolder(folder), Help: Own("use-folder-help")));
            if (Path.GetDirectoryName(folder) is { } above)
                rows.Add(FolderRow(Own("folder-above"), above));
            else if (OperatingSystem.IsWindows())
                rows.Add(FolderRow(Own("drives"), null));
            if (home.Length > 0 && folder != home)
                rows.Add(FolderRow(Own("home-folder"), home));
            rows.Add(BackRow());
            try
            {
                rows.AddRange(Directory.EnumerateDirectories(folder, "*", Entries).Order(StringComparer.CurrentCultureIgnoreCase)
                    .Select(path => FolderRow(Path.GetFileName(path) + Path.DirectorySeparatorChar, path)));
                if (useFile is not null)
                    rows.AddRange(Directory.EnumerateFiles(folder, "*", Entries).Order(StringComparer.CurrentCultureIgnoreCase)
                        .Select(path => new LauncherRow(Path.GetFileName(path), Activate: () => useFile(path))));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                rows.Add(new(exception.Message));
            }
            return new(title, rows);
        });

        LauncherRow FolderRow(string label, string? path) => new(label, Activate: () =>
        {
            folder = path;
            pages.Peek().Focus = 0;
        });
    }

    private LauncherPage FoundPage(FoundSources found)
    {
        List<LauncherRow> rows = [];
        List<(string Game, Dictionary<string, string> Sources)> ready = [];
        foreach (var id in GameCatalog.All.Select(game => game.Id).Where(id => found.Sources.Any(source => source.Game == id)))
        {
            rows.Add(new(GameName(id)));
            var here = found.Of(id);
            var sources = GameLibrary.Combine(settings.Game(id).Sources, here, out var gone);
            foreach (var source in found.Sources.Where(source => source.Game == id))
                rows.Add(new("  " + (source.Problem is { } problem ? Own("part-unusable", Part(source), source.Path, problem) :
                    here[source.Part] == source.Path ? Own("part", Part(source), source.Path) : Own("part-again", Part(source), source.Path))));
            foreach (var part in gone)
                rows.Add(new("  " + Own("part-gone", Own("part-" + part), settings.Game(id).Sources[part])));
            var missing = GameImports.Needed(id).Where(part => !sources.ContainsKey(part)).ToArray();
            foreach (var part in missing)
                rows.Add(new("  " + Own("part-missing", Own("part-" + part))));
            if (missing.Length > 0 || here.Count == 0)
                continue;
            ready.Add((id, sources));
            rows.Add(new("  " + Own("import-game", GameName(id)), Activate: () => Import([(id, sources)])));
        }
        if (rows.Count == 0)
            rows.Add(new(Own("nothing-found")));
        if (found.IsCut)
            rows.Add(new(Own("search-cut")));
        if (ready.Count > 1)
            rows.Insert(0, new(Own("import-all"), Activate: () => Import(ready)));
        rows.Add(BackRow());
        return new(Own("found"), rows);

        static string Part(FoundSource source) => Own("part-" + source.Part);
    }

    private void Import(IReadOnlyList<(string Game, Dictionary<string, string> Sources)> games) =>
        Work(Own("importing", string.Join(", ", games.Select(game => GameName(game.Game)))), _ =>
        {
            List<string> report = [];
            List<Action> keep = [];
            foreach (var (game, sources) in games)
                try
                {
                    library.Import(game, sources);
                    keep.Add(() =>
                    {
                        var remembered = settings.Game(game).Sources;
                        remembered.Clear();
                        foreach (var (part, path) in sources)
                            remembered.Add(part, path);
                    });
                    report.Add(Own("imported", GameName(game)));
                }
                catch (Exception exception)
                {
                    // Whatever is wrong with one game, those done before it are kept.
                    report.Add(Own("import-failed", GameName(game), exception.Message));
                }
            return () =>
            {
                keep.ForEach(action => action());
                if (keep.Count < games.Count)
                    // On a page of its own, where each line can be reached, because faults can be long.
                    Open(() => new(Own("report"), [.. report.Select(line => new LauncherRow(line, Activate: () => { })), BackRow()]));
                else
                {
                    while (pages.Count > 1)
                        Return();
                    pages.Peek().Focus = GameCatalog.All.TakeWhile(game => game.Id != games[0].Game).Count();
                    Message = string.Join('\n', report);
                }
                Save();
            };
        }, canCancel: false);

    /// <summary>Does something long beside the window, with a page of its own. What it returns is done back here.</summary>
    private void Work(string label, Func<CancellationToken, Action> job, bool canCancel)
    {
        cancelWork = canCancel ? new() : null;
        var cancel = cancelWork?.Token ?? CancellationToken.None;
        Open(() => new(Own("wait"), canCancel ? [new(label), new(Own("stop"), Activate: Back)] : [new(label)]));
        work = Task.Run(() => job(cancel), cancel);
    }
}
