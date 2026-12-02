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

        if (args is ["--preview-title", var module] && !string.IsNullOrWhiteSpace(module))
        {
            StartupPreview preview;
            try
            {
                preview = new(AkalabethStartup.Load(module), Apple2TitlePack.Load(module));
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

        Console.Error.WriteLine("Usage: OpenSosaria.Client [--check-module <directory> | --preview-title <directory>]");
        return 2;
    }
}
