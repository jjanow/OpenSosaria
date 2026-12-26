using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSosaria.Client;

/// <summary>What the player chose for one game. A value that is not there means the default.</summary>
internal sealed class GameSettings
{
    /// <summary>The choices of the game's options page, by the names in <see cref="GameCatalog"/>.</summary>
    public Dictionary<string, string> Options { get; init; } = new(StringComparer.Ordinal);
    /// <summary>The player's files and folders that the module was made from, to add an edition's art later.</summary>
    public Dictionary<string, string> Sources { get; init; } = new(StringComparer.Ordinal);
}

/// <summary>
/// The choices that hold for every game, kept as one JSON file in the player's library. Without a file, as when a game is
/// started from the command line, everything is as it always was.
/// </summary>
internal sealed class ClientSettings
{
    internal const string FileName = "settings.json";
    internal const int LargestScale = 4, VolumeStep = 10, FullVolume = 100;
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        PreferredObjectCreationHandling = JsonObjectCreationHandling.Populate
    };

    /// <summary>Whether the games write an autosave beside the player's saved games every few minutes.</summary>
    public bool Autosave { get; set; }
    /// <summary>Whether Akalabeth goes on with the game kept in its folder when it is started next.</summary>
    public bool Resumes { get; set; }

    internal static IReadOnlyList<int> Paces { get; } = [1, 2, 4];

    /// <summary>The settings of this process.</summary>
    internal static ClientSettings Current { get; set; } = new();

    /// <summary>The file these settings came from, or null for none.</summary>
    internal string? File { get; set; }

    public int WindowScale { get; set; } = 1;
    public bool FullScreen { get; set; }
    /// <summary>Whether the full screen shows whole multiples of the picture only, sharp but with more black around it.</summary>
    public bool WholeMultiples { get; set; }
    /// <summary>How many times as fast a game goes on while the player waits for it, one of <see cref="Paces"/>.</summary>
    public int Pace { get; set; } = 1;
    /// <summary>The colours of every picture, one of <see cref="ColorLook.Names"/>.</summary>
    public string Look { get; set; } = ColorLook.Plain;
    public int Volume { get; set; } = FullVolume;
    /// <summary>The key that stands for each action, where it is not the usual one.</summary>
    public Dictionary<string, string> Keyboard { get; init; } = new(StringComparer.Ordinal);
    /// <summary>The gamepad's button for each action, where it is not the usual one.</summary>
    public Dictionary<string, string> Gamepad { get; init; } = new(StringComparer.Ordinal);
    public Dictionary<string, GameSettings> Games { get; init; } = new(StringComparer.Ordinal);
    /// <summary>The game the launcher shows first, and the folder its list starts in.</summary>
    public string? LastGame { get; set; }
    public string? LastFolder { get; set; }

    internal GameSettings Game(string id)
    {
        if (!Games.TryGetValue(id, out var game))
            Games.Add(id, game = new());
        return game;
    }

    internal bool IsOn(string game, string option) =>
        Games.TryGetValue(game, out var settings) && settings.Options.GetValueOrDefault(option) == GameCatalog.On;

    /// <summary>Reads the file, or gives the defaults when there is none.</summary>
    /// <exception cref="InvalidDataException">The file is there and cannot be read as settings.</exception>
    internal static ClientSettings Load(string path)
    {
        if (!System.IO.File.Exists(path))
            return new() { File = path };
        try
        {
            var settings = JsonSerializer.Deserialize<ClientSettings>(System.IO.File.ReadAllBytes(path), Json) ??
                throw new InvalidDataException($"'{path}' is empty.");
            settings.WindowScale = Math.Clamp(settings.WindowScale, 1, LargestScale);
            settings.Volume = Math.Clamp(settings.Volume, 0, FullVolume);
            if (!ColorLook.Names.Contains(settings.Look))
                settings.Look = ColorLook.Plain;
            if (!Paces.Contains(settings.Pace))
                settings.Pace = 1;
            settings.File = path;
            return settings;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"'{path}' is damaged. {exception.Message}", exception);
        }
    }

    /// <summary>The value after another in a list of choices, or with -1 the one before.</summary>
    internal static T After<T>(IReadOnlyList<T> values, T now, int by = 1) =>
        values[((values.ToList().IndexOf(now) + by) % values.Count + values.Count) % values.Count];

    /// <summary>Keeps a change made while a game runs, if the settings came from a file.</summary>
    internal void Keep()
    {
        if (File is null)
            return;
        try
        {
            Save(File);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The change still holds for this run.
        }
    }

    /// <summary>Writes the file whole or not at all.</summary>
    internal void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var fresh = path + ".new";
        System.IO.File.WriteAllBytes(fresh, JsonSerializer.SerializeToUtf8Bytes(this, Json));
        System.IO.File.Move(fresh, path, overwrite: true);
    }
}
