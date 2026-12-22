using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>
/// The files a session sees. A file the programs have written is in the player's folder, in the original's own format;
/// every other file comes from the module. The player's DOS files can be put in this folder and taken back.
/// </summary>
public sealed class Ultima3PlayerFiles : IUltima3Files
{
    private readonly Ultima3DosModule module;
    private readonly string directory;

    public Ultima3PlayerFiles(Ultima3DosModule module, string directory)
    {
        this.module = module;
        this.directory = Path.GetFullPath(directory);
    }

    public byte[] Read(string name)
    {
        var file = Require(name);
        if (Existing(file.Name) is { } path)
        {
            var bytes = File.ReadAllBytes(path);
            return bytes.Length == file.Length ? bytes :
                throw new InvalidDataException($"{path} must contain {file.Length} bytes; found {bytes.Length}.");
        }
        return module.OriginalFile(file.Name)!;
    }

    /// <summary>Replaces the file whole, so a failure leaves the earlier one.</summary>
    public void Write(string name, ReadOnlySpan<byte> content)
    {
        var file = Require(name);
        if (content.Length != file.Length)
            throw new ArgumentException($"{file.Name} has {file.Length} bytes.", nameof(content));
        Directory.CreateDirectory(directory);
        var destination = Existing(file.Name) ?? Path.Combine(directory, file.Name);
        var temporary = Path.Combine(directory, $".{file.Name}.{Guid.NewGuid():N}.tmp");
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

    private static Ultima3DosFile Require(string name) => Ultima3DosFiles.Find(name) ??
        throw new FileNotFoundException($"Ultima III has no data file '{name}'.", name);
}
