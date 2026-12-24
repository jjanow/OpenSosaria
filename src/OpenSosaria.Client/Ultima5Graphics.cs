using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Chooses the graphics of Ultima V from what the module holds.</summary>
internal static class Ultima5Graphics
{
    /// <summary>Whether the FM Towns pack is used. It is the usual choice where there is one.</summary>
    internal static bool UsesTowns(Ultima5PresentationChoice choice, string moduleDirectory)
    {
        if (choice is not (Ultima5PresentationChoice.Automatic or Ultima5PresentationChoice.Towns))
            return false;
        return Ultima5TownsPresentation.HasPack(moduleDirectory) || (choice == Ultima5PresentationChoice.Automatic ? false :
            throw new InvalidDataException("The module has no FM Towns graphics. Import the game again, with an image of its disc."));
    }

    /// <param name="lettersPath">A dump of the machine's memory of letters, for the introduction's text.</param>
    internal static IUltima5Display Display(Ultima5PresentationChoice choice, Ultima5DosModule module, string moduleDirectory, string? lettersPath = null)
    {
        // A pack with nothing but sound goes with the usual graphics.
        if (!UsesTowns(choice, moduleDirectory) || Ultima5TownsPresentation.LoadGraphics(moduleDirectory) is not var (art, picture))
            return new Ultima5Display(module, choice);
        return new Ultima5TownsDisplay(module, art, picture, lettersPath is null ? null : ReadMachineLetters(lettersPath));
    }

    /// <summary>The characters of 8 by 16 in the machine's memory of letters.</summary>
    internal static byte[] ReadMachineLetters(string path)
    {
        const int length = 256 * 1024, first = 0x3D800, characters = 256, rows = 16;
        if (new FileInfo(path).Length != length)
            throw new InvalidDataException($"The FM Towns font must have {length} bytes.");
        var content = File.ReadAllBytes(path);
        // A space is empty, and a capital A is not.
        var letters = content.AsSpan(first, characters * rows);
        if (letters.Slice(' ' * rows, rows).ContainsAnyExcept((byte)0) || !letters.Slice('A' * rows, rows).ContainsAnyExcept((byte)0))
            throw new InvalidDataException("The file is not the font memory of an FM Towns.");
        return letters.ToArray();
    }
}
