using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>
/// The files a session sees. A file the programs have written is in the player's folder, in the original's own format;
/// every other file comes from the module. The player's DOS files can be put in this folder and taken back.
/// </summary>
public sealed class Ultima3PlayerFiles(Ultima3DosModule module, string directory) : IUltima3Files
{
    private readonly PlayerFolder folder = new(directory);

    public byte[] Read(string name)
    {
        var file = Require(name);
        return folder.Read(file.Name, file.Length) ?? module.OriginalFile(file.Name)!;
    }

    public void Write(string name, ReadOnlySpan<byte> content)
    {
        var file = Require(name);
        folder.Write(file.Name, file.Length, content);
    }

    private static Ultima3DosFile Require(string name) => Ultima3DosFiles.Find(name) ??
        throw new FileNotFoundException($"Ultima III has no data file '{name}'.", name);
}
