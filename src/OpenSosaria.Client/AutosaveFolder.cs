namespace OpenSosaria.Client;

/// <summary>A file of a folder with saved games, as it stands in it.</summary>
internal sealed record SavedFile(string Name, byte[] Content, DateTime WrittenAt);

/// <summary>
/// The folder beside a folder of saved games that holds its autosave: everything of the player's own folder, known or not, with the present game
/// in place of the saved one. It is exchanged whole, so that a stop at any moment leaves the old one or the new one.
/// </summary>
internal static class AutosaveFolder
{
    private const string Suffix = ".auto", Fresh = ".new", Old = ".old", Replaced = ".replaced", Temporary = ".tmp";

    internal static string For(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Suffix;

    /// <summary>All files of a folder and those below it. What a game was still writing is left out.</summary>
    internal static List<SavedFile> Read(string folder) => !Directory.Exists(folder) ? [] :
    [
        .. Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint })
            .Where(path => !(Path.GetFileName(path).StartsWith('.') && path.EndsWith(Temporary, StringComparison.Ordinal)))
            .Select(path => new SavedFile(Path.GetRelativePath(folder, path), File.ReadAllBytes(path), File.GetLastWriteTimeUtc(path)))
    ];

    /// <summary>Where a player's own saved games stay when an autosave takes their place.</summary>
    internal static string ReplacedOf(string folder) => folder + Replaced;

    /// <summary>Puts files in a folder of their own in place of what it held. If that fails, the folder is as it was.</summary>
    /// <param name="keeps">Whether what it held stays beside it, as a player's own saved games do.</param>
    internal static void Exchange(string folder, IReadOnlyList<SavedFile> files, bool keeps = false)
    {
        Repair(folder, keeps);
        var (fresh, old) = (folder + Fresh, folder + Old);
        Remove(fresh);
        Directory.CreateDirectory(fresh);
        foreach (var file in files)
        {
            var path = Path.Combine(fresh, file.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(file.Content);
                output.Flush(flushToDisk: true);
            }
            File.SetLastWriteTimeUtc(path, file.WrittenAt);
        }
        var hadOne = Directory.Exists(folder);
        if (hadOne)
            Directory.Move(folder, old);
        try
        {
            Directory.Move(fresh, folder);
        }
        catch when (hadOne)
        {
            Directory.Move(old, folder);
            throw;
        }
        PutAway(folder, keeps);
    }

    /// <summary>Ends an exchange that was cut off: with nothing in place, or only an empty folder, the old folder is the only whole one.</summary>
    internal static void Repair(string folder, bool keeps = false)
    {
        if (!Directory.Exists(folder + Old))
            return;
        if (Directory.Exists(folder) && HasFiles(folder))
        {
            PutAway(folder, keeps);
            return;
        }
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
        Directory.Move(folder + Old, folder);
    }

    /// <summary>Removes the old folder, or gives it the name under which it stays. Only one that stayed before makes room for it.</summary>
    private static void PutAway(string folder, bool keeps)
    {
        if (keeps && Directory.Exists(folder + Old) && HasFiles(folder + Old))
        {
            Remove(folder + Replaced);
            Directory.Move(folder + Old, folder + Replaced);
        }
        else
            Remove(folder + Old);
    }

    private static bool HasFiles(string folder) => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Any();

    /// <summary>Removes a folder that an exchange made, and nothing else.</summary>
    private static void Remove(string folder)
    {
        if (!Directory.Exists(folder))
            return;
        if (!(folder.EndsWith(Fresh, StringComparison.Ordinal) || folder.EndsWith(Old, StringComparison.Ordinal) || folder.EndsWith(Replaced, StringComparison.Ordinal)) || new DirectoryInfo(folder).LinkTarget is not null)
            throw new IOException($"'{folder}' is not a folder of an exchange.");
        Directory.Delete(folder, recursive: true);
    }
}

/// <summary>
/// Writes an autosave every few minutes of play, at the next moment when the original could have saved. The game only gives the bytes; the files are
/// written beside it, and a failure is tried again later without a word.
/// </summary>
/// <param name="folder">The player's own folder of saved games, which is only read.</param>
/// <param name="canSave">Whether the game could be saved now.</param>
/// <param name="capture">The files of the saved game, by name.</param>
internal sealed class Autosaver(string folder, Func<bool> canSave, Func<IReadOnlyDictionary<string, byte[]>> capture)
{
    internal const double Interval = 180;
    private double played;
    private Task? writing;

    /// <summary>Counts the time of a frame in which the game went on.</summary>
    internal void Pass(double seconds)
    {
        if (!ClientSettings.Current.Autosave)
            return;
        played += seconds;
        if (played < Interval || writing is { IsCompleted: false } || !canSave())
            return;
        played = 0;
        try
        {
            var files = Merge(AutosaveFolder.Read(folder), capture(), DateTime.UtcNow);
            var target = AutosaveFolder.For(folder);
            writing = Task.Run(() =>
            {
                try
                {
                    AutosaveFolder.Exchange(target, files);
                }
                catch (Exception exception)     // Nothing that goes wrong with an autosave may stop the game.
                {
                    Console.Error.WriteLine($"Autosave failed. {exception.Message}");
                }
            });
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Autosave failed. {exception.Message}");
        }
    }

    /// <summary>Waits until the files are written.</summary>
    internal void Finish() => writing?.Wait();

    /// <summary>The player's files with the present game's in place of those of the same name, whatever their case.</summary>
    internal static List<SavedFile> Merge(IEnumerable<SavedFile> own, IReadOnlyDictionary<string, byte[]> game, DateTime now)
    {
        // Two names that differ in case only are two files on Linux, and both stay.
        var files = own.ToList();
        foreach (var (name, content) in game)
        {
            var place = files.FindIndex(file => file.Name == name);
            if (place < 0)
                place = files.FindIndex(file => file.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (place < 0)
                files.Add(new(name, content, now));
            else
                files[place] = files[place] with { Content = content, WrittenAt = now };
        }
        return files;
    }
}

/// <summary>Takes what a game writes when it saves, and keeps it.</summary>
internal sealed class CapturedFiles : Core.IUltima3Files, Core.IUltima4Files, Core.IUltima5Files
{
    internal Dictionary<string, byte[]> Written { get; } = new(StringComparer.OrdinalIgnoreCase);
    public byte[] Read(string name) => throw new NotSupportedException("A copy is only written.");
    public void Write(string name, ReadOnlySpan<byte> content) => Written[name] = content.ToArray();
}
