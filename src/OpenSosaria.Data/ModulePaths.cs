namespace OpenSosaria.Data;

internal static class ModulePaths
{
    internal static FileStream Open(string root, string path)
    {
        Validate(path);
        RejectLink(root);
        var resolved = root;
        foreach (var segment in path.Split('/'))
        {
            resolved = Path.Combine(resolved, segment);
            RejectLink(resolved);
        }
        return File.OpenRead(resolved);
    }

    internal static void Validate(string path)
    {
        foreach (var segment in path.Split('/'))
        {
            var stem = segment.Split('.')[0];
            if (segment.Length == 0 || segment.EndsWith('.') ||
                segment.Any(c => c is not (>= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_' or '.')) ||
                stem is "con" or "prn" or "aux" or "nul" ||
                (stem.Length == 4 && stem[..3] is "com" or "lpt" && char.IsAsciiDigit(stem[3])))
            {
                throw new InvalidDataException($"Invalid module path '{path}'.");
            }
        }
    }

    internal static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException($"Module path '{path}' is a symbolic link or reparse point.");
    }
}
