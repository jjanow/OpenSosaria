using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>
/// Keeps the maps of a folder of saved games in one file of ours beside them. Its name is none that the original games look for. A fault is passed
/// over: without the file there is an empty map, and the saved game itself is already safe.
/// </summary>
public sealed class AutomapFolder(string directory) : IAutomapStore
{
    public const string FileName = "OpenSosaria.automap";
    /// <summary>Far more than the maps of all worlds take.</summary>
    private const long LargestFile = 1 << 24;
    private readonly PlayerFolder folder = new(directory);

    public byte[]? Read()
    {
        try
        {
            var file = new FileInfo(Path.Combine(directory, FileName));
            return file.Exists && file.Length <= LargestFile ? File.ReadAllBytes(file.FullName) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Write(byte[] content)
    {
        try
        {
            folder.Write(FileName, content.Length, content);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The map stays in memory, and the next save tries again.
        }
    }
}
