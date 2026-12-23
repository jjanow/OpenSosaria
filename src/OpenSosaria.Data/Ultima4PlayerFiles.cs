using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>
/// The files a session sees. A file the programs have written is in the player's folder, in the original's own format;
/// every other file comes from the module. The player's DOS files can be put in this folder and taken back.
/// </summary>
public sealed class Ultima4PlayerFiles(Ultima4DosModule module, string directory) : IUltima4Files
{
    private readonly PlayerFolder folder = new(directory);

    public byte[] Read(string name)
    {
        var file = Require(name);
        return folder.Read(file.Name, file.Length!.Value) ?? module.OriginalFile(file.Name)!;
    }

    public void Write(string name, ReadOnlySpan<byte> content)
    {
        var file = Require(name);
        folder.Write(file.Name, file.Length!.Value, content);
    }

    private static Ultima4DosFile Require(string name) => Ultima4DosFiles.Find(name) is { IsArt: false } file ? file :
        throw new FileNotFoundException($"Ultima IV has no data file '{name}'.", name);
}
