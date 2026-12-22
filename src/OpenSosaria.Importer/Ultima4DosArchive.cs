using System.Globalization;
using System.Text;

namespace OpenSosaria.Importer;

/// <summary>
/// AVATAR.FLS, from which the original's set-up program makes the player's disk: for each file a line with its name and
/// length, then its bytes.
/// </summary>
internal static class Ultima4DosArchive
{
    private const int LongestLine = 24;

    internal static Dictionary<string, byte[]> Read(ReadOnlySpan<byte> archive)
    {
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        while (!archive.IsEmpty)
        {
            var end = archive[..Math.Min(LongestLine, archive.Length)].IndexOf((byte)'\n');
            if (end < 0 || Encoding.ASCII.GetString(archive[..end]).Split(' ') is not [var name, var size] || name.Length == 0 ||
                !int.TryParse(size, NumberStyles.None, CultureInfo.InvariantCulture, out var length) || length > archive.Length - end - 1)
                throw new InvalidDataException($"AVATAR.FLS is damaged after {files.Count} files.");
            if (!files.TryAdd(name, archive.Slice(end + 1, length).ToArray()))
                throw new InvalidDataException($"AVATAR.FLS holds {name} twice.");
            archive = archive[(end + 1 + length)..];
        }
        return files;
    }
}
