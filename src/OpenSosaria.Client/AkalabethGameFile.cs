using System.Text.Json;
using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>OpenSosaria's own file for a game of Akalabeth, which the original has no way to save.</summary>
internal static class AkalabethGameFile
{
    internal static byte[] ToBytes(AkalabethSave save) => JsonSerializer.SerializeToUtf8Bytes(save);

    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    internal static AkalabethSave Read(string folder)
    {
        try
        {
            return JsonSerializer.Deserialize<AkalabethSave>(File.ReadAllBytes(Path.Combine(folder, SaveSlots.AkalabethFile))) ??
                throw new InvalidDataException("The kept game is empty.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The kept game is damaged. {exception.Message}", exception);
        }
    }

    /// <summary>Writes the file whole or not at all.</summary>
    internal static void Write(string folder, AkalabethSave save)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, SaveSlots.AkalabethFile);
        File.WriteAllBytes(path + ".new", ToBytes(save));
        File.Move(path + ".new", path, overwrite: true);
    }
}
