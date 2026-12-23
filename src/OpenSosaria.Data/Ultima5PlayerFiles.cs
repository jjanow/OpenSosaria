using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>
/// The files a session sees. A file the program has written is in the player's folder, in the original's own format;
/// every other file comes from the module. The player's DOS files can be put in this folder and taken back.
/// </summary>
/// <param name="ultima4Directory">The folder with the player's Ultima IV game, for the transfer of the Avatar.</param>
public sealed class Ultima5PlayerFiles(Ultima5DosModule module, string directory, string? ultima4Directory = null) : IUltima5Files
{
    private readonly PlayerFolder folder = new(directory);

    public byte[] Read(string name)
    {
        if (name.Equals(Ultima5DosFiles.Ultima4Game, StringComparison.OrdinalIgnoreCase))
            return folder.Read(name, Ultima4Party.Length) ??
                (ultima4Directory is null ? null : new PlayerFolder(ultima4Directory).Read(name, Ultima4Party.Length)) ??
                throw new FileNotFoundException("There is no saved game of Ultima IV.", name);
        if (Ultima5DosFiles.Written.TryGetValue(name, out var length) && folder.Read(name, length) is { } own)
            return own;
        // Before the first game the disk has a saved game without a name in it, as the new one is.
        return name.Equals(Ultima5DosFiles.SavedGame, StringComparison.OrdinalIgnoreCase) ? module.OriginalFile(Ultima5DosFiles.NewGame)! :
            name.Equals(Ultima5DosFiles.SavedObjects, StringComparison.OrdinalIgnoreCase) ? new byte[Ultima5DosFiles.SavedObjectsLength] :
            module.OriginalFile(name) ?? throw new FileNotFoundException($"Ultima V has no data file '{name}'.", name);
    }

    public void Write(string name, ReadOnlySpan<byte> content)
    {
        if (!Ultima5DosFiles.Written.TryGetValue(name, out var length))
            throw new FileNotFoundException($"Ultima V does not write '{name}'.", name);
        folder.Write(name.ToUpperInvariant(), length, content);
    }
}
