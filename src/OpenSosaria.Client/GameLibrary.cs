using OpenSosaria.Importer;

namespace OpenSosaria.Client;

/// <summary>
/// The player's folder of imported games, saved games and settings. Saved games stand apart from the modules, so that importing
/// a game again keeps them.
/// </summary>
internal sealed class GameLibrary(string root)
{
    private const string Modules = "modules", Saves = "saves", Fresh = ".new", Old = ".old", Name = "module";

    /// <summary>The usual place: the user's folder for programs' data.</summary>
    internal static string UsualRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "OpenSosaria");

    internal string Root { get; } = Path.GetFullPath(root);
    internal string SettingsPath => Path.Combine(Root, ClientSettings.FileName);

    /// <summary>The folder of a game's module, or null when it is not imported.</summary>
    internal string? ModuleOf(string game)
    {
        var path = Path.Combine(Root, Modules, game, Name);
        return File.Exists(Path.Combine(path, "module.json")) ? path : null;
    }

    internal string PlayerFolder(string game, ClientSettings settings)
    {
        return PlayerFolder(game, SlotOf(game, settings));
    }

    internal string PlayerFolder(string game, int slot) =>
        Path.Combine(Root, Saves, game, slot.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>The number of the folder for saved games that is chosen.</summary>
    internal static int SlotOf(string game, ClientSettings settings) =>
        int.TryParse(settings.Games.GetValueOrDefault(game)?.Options.GetValueOrDefault(GameCatalog.SaveFolder), out var value) && value > 0 &&
            value <= GameCatalog.Find(game).SaveFolders ? value : 1;

    /// <summary>Puts a slot's autosave, with everything that is in it, in the place of what another slot or the same one holds.</summary>
    internal void Restore(string game, int from, int to)
    {
        var files = AutosaveFolder.Read(AutosaveFolder.For(PlayerFolder(game, from)));
        if (files.Count == 0)
            throw new IOException("There is no autosave.");
        AutosaveFolder.Exchange(PlayerFolder(game, to), files, keeps: true);
    }

    /// <summary>
    /// Makes a game's module from the player's files and puts it in the place of the one before. If that fails, the one before
    /// stays as it was.
    /// </summary>
    internal void Import(string game, IReadOnlyDictionary<string, string> sources)
    {
        var folder = Path.Combine(Root, Modules, game);
        var (module, fresh, old) = (Path.Combine(folder, Name), Path.Combine(folder, Name + Fresh), Path.Combine(folder, Name + Old));
        Directory.CreateDirectory(folder);
        Discard(fresh);
        try
        {
            GameImports.Import(game, sources, fresh);
        }
        catch
        {
            Discard(fresh);
            throw;
        }
        // Left over when an earlier exchange was cut off: with no module in place, the old one is the only one.
        if (Directory.Exists(old) && !Directory.Exists(module))
            Directory.Move(old, module);
        Discard(old);
        if (Directory.Exists(module))
            Directory.Move(module, old);
        Directory.Move(fresh, module);
        Discard(old);
    }

    /// <summary>
    /// The parts to make a module from: those found now, and for the rest the ones used before, if they are still there. So an
    /// edition's art can be added to a game later.
    /// </summary>
    /// <param name="gone">The parts used before that are no longer there and were not found again.</param>
    internal static Dictionary<string, string> Combine(IReadOnlyDictionary<string, string> before, IReadOnlyDictionary<string, string> found,
        out IReadOnlyList<string> gone)
    {
        var sources = new Dictionary<string, string>(found);
        List<string> lost = [];
        // The Player disk belongs to the game's files. Other files of the game have one of their own, or need none.
        foreach (var (part, path) in before.Where(source => !found.ContainsKey(source.Key) &&
            !(source.Key == SourcePart.PlayerFiles && found.ContainsKey(SourcePart.Rules))))
            if (Path.Exists(path))
                sources.Add(part, path);
            else
                lost.Add(part);
        gone = lost;
        return sources;
    }

    /// <summary>Puts back a module or saved games that an exchange was cut off from.</summary>
    internal void Repair()
    {
        foreach (var game in GameCatalog.All)
        {
            var module = Path.Combine(Root, Modules, game.Id, Name);
            if (!Directory.Exists(module) && File.Exists(Path.Combine(module + Old, "module.json")))
                Directory.Move(module + Old, module);
            for (var slot = 1; slot <= game.SaveFolders; slot++)
            {
                AutosaveFolder.Repair(PlayerFolder(game.Id, slot), keeps: true);
                AutosaveFolder.Repair(AutosaveFolder.For(PlayerFolder(game.Id, slot)));
            }
        }
    }

    /// <summary>Removes a folder that this class made beside a module, and nothing else.</summary>
    private void Discard(string path)
    {
        if (!Directory.Exists(path))
            return;
        if (!path.StartsWith(Path.Combine(Root, Modules) + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            !(path.EndsWith(Name + Fresh, StringComparison.Ordinal) || path.EndsWith(Name + Old, StringComparison.Ordinal)) ||
            new DirectoryInfo(path).LinkTarget is not null)
            throw new IOException($"'{path}' is not a folder of the library.");
        Directory.Delete(path, recursive: true);
    }
}
