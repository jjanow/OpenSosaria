namespace OpenSosaria.Data;

/// <summary>The player's own files of one game, in the original's formats and by their DOS names, whatever their case.</summary>
internal sealed class PlayerFolder(string directory)
{
    private readonly string directory = Path.GetFullPath(directory);

    /// <summary>The bytes of a file, or null when the player has none.</summary>
    internal byte[]? Read(string name, int length)
    {
        if (Existing(name) is not { } path)
            return null;
        var bytes = File.ReadAllBytes(path);
        return bytes.Length == length ? bytes : throw new InvalidDataException($"{path} must contain {length} bytes; found {bytes.Length}.");
    }

    /// <summary>Replaces the file whole, so a failure leaves the earlier one.</summary>
    internal void Write(string name, int length, ReadOnlySpan<byte> content)
    {
        if (content.Length != length)
            throw new ArgumentException($"{name} has {length} bytes.", nameof(content));
        Directory.CreateDirectory(directory);
        var destination = Existing(name) ?? Path.Combine(directory, name);
        var temporary = Path.Combine(directory, $".{name}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(content);
                output.Flush(flushToDisk: true);
            }
            File.Move(temporary, destination, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    private string? Existing(string name) => !Directory.Exists(directory) ? null :
        Directory.EnumerateFiles(directory).Order(StringComparer.Ordinal)
            .FirstOrDefault(path => Path.GetFileName(path).Equals(name, StringComparison.OrdinalIgnoreCase));
}
