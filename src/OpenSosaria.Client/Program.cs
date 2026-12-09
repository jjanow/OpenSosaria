using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            using var game = new SosariaGame();
            game.Run();
            return 0;
        }

        if (args is ["--check-module", var directory] && !string.IsNullOrWhiteSpace(directory))
        {
            try
            {
                using var manifest = File.OpenRead(Path.Combine(directory, "module.json"));
                var profile = ModuleRules.Read(manifest);
                Console.WriteLine($"Rules profile '{profile.Id}' and its required resource keys verified.");
                return 0;
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Module check failed. {exception.Message}");
                return 1;
            }
        }

        if (args is ["--render-iigs-music", var musicModule, var songName, var secondsText, var wavePath])
            return Ultima1IigsMusicRender.Run(musicModule, songName, secondsText, wavePath);

        if (args is ["--preview-title", _, ..] &&
            (args.Length == 2 || args is [_, _, "--character-rom", var romPath] && !string.IsNullOrWhiteSpace(romPath)) &&
            !string.IsNullOrWhiteSpace(args[1]))
        {
            var module = args[1];
            StartupPreview preview;
            try
            {
                var characterRom = args.Length == 4 ? Apple2TextRom.Load(args[3]) : null;
                preview = new(AkalabethStartup.Load(module), Apple2TitlePack.Load(module), characterRom);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Title preview failed. {exception.Message}");
                return 1;
            }

            using var game = new SosariaGame(preview);
            game.Run();
            return 0;
        }

        if (args is ["--preview-ultima1", var modulePath, var rosterPath, ..] &&
            (args.Length == 3 || args is [_, _, _, "--dos-presentation"]) &&
            !string.IsNullOrWhiteSpace(modulePath) && !string.IsNullOrWhiteSpace(rosterPath))
        {
            try
            {
                var startup = Ultima1Startup.Load(modulePath, rosterPath);
                var art = Ultima1DosArt.Load(modulePath);
                var iigs = args.Length == 3 ? Ultima1IigsPresentation.Load(modulePath) : null;
                var audio = iigs is null ? null : new Ultima1IigsPlayback(iigs.ReadSamples());
                if (iigs is not null)
                    art = art with { Iigs = iigs.ReadArt() };
                Directory.CreateDirectory(rosterPath);
                using var game = new Ultima1Game(startup, art, audio is null ? null : audio.GetSample)
                {
                    IigsMusic = iigs is null ? null : iigs.ReadMusic
                };
                game.Run();
                return 0;
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Ultima I preview failed. {exception.Message}");
                return 1;
            }
        }

        Console.Error.WriteLine(
            "Usage: OpenSosaria.Client [--check-module <directory> | --preview-title <directory> [--character-rom <file>] | " +
            "--preview-ultima1 <module-directory> <roster-directory> [--dos-presentation]]");
        return 2;
    }
}
