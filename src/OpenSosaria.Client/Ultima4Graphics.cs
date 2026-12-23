using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The graphics Ultima IV is shown with: those of the 1987 DOS edition with an EGA, a CGA or a Tandy, or those of the 1988 Amiga
/// edition, which come with its sound. Without a choice the Amiga's are shown when they were imported, and the EGA's otherwise.
/// </summary>
internal enum Ultima4PresentationChoice { Automatic, Dos, Cga, Tandy, Amiga }

/// <summary>Makes the display of an edition or adapter. The rules and their random numbers are the same with each.</summary>
internal static class Ultima4Graphics
{
    internal static bool TryRead(ReadOnlySpan<string> options, out Ultima4PresentationChoice presentation)
    {
        presentation = options switch
        {
            ["--dos-presentation"] => Ultima4PresentationChoice.Dos,
            ["--cga-presentation"] => Ultima4PresentationChoice.Cga,
            ["--tandy-presentation"] => Ultima4PresentationChoice.Tandy,
            ["--amiga-presentation"] => Ultima4PresentationChoice.Amiga,
            _ => Ultima4PresentationChoice.Automatic
        };
        return options.IsEmpty || presentation != Ultima4PresentationChoice.Automatic;
    }

    /// <summary>The Amiga edition's art and sound if they are to be used, or null for the DOS edition's.</summary>
    internal static (Ultima4AmigaArt Art, Ultima4AmigaAudio Audio)? LoadAmiga(Ultima4PresentationChoice presentation, string moduleDirectory)
    {
        if (presentation is not (Ultima4PresentationChoice.Automatic or Ultima4PresentationChoice.Amiga))
            return null;
        var amiga = Ultima4AmigaPresentation.Load(moduleDirectory);
        return amiga is null && presentation == Ultima4PresentationChoice.Amiga ?
            throw new InvalidDataException("The module has no Amiga presentation. Import it again with --amiga-disk.") : amiga;
    }

    /// <summary>What a game is shown with.</summary>
    /// <param name="amiga">The art from <see cref="LoadAmiga"/>.</param>
    internal static IUltima4Display Display(Ultima4PresentationChoice presentation, Ultima4DosModule module, Ultima4AmigaArt? amiga = null)
    {
        Func<byte> random = () => (byte)Random.Shared.Next(256);
        return amiga is null ? new Ultima4DosDisplay(Screen(presentation, module), module, random) : new Ultima4AmigaDisplay(amiga, random);
    }

    internal static Ultima4Screen Screen(Ultima4PresentationChoice presentation, Ultima4DosModule module) => presentation switch
    {
        Ultima4PresentationChoice.Cga when !module.HasCga =>
            throw new InvalidDataException("The module has no CGA graphics. Import the game again, from a folder with its .PIC and .CGA files."),
        Ultima4PresentationChoice.Cga => new Ultima4CgaScreen(module.CgaFont(), module.CgaTiles()),
        Ultima4PresentationChoice.Tandy => new Ultima4TandyScreen(module.Font(), module.Tiles()),
        _ => new(module.Font(), module.Tiles())
    };
}
