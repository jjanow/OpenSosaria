using System.Globalization;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Automatic uses the PC-9801 pack when the module holds it and Sierra DOS otherwise.</summary>
internal enum Ultima2PresentationChoice { Automatic, Dos, Pc98 }
internal enum Ultima3PresentationChoice { Automatic, Dos, Amiga }

internal static class Program
{
    [STAThread]
    public static int Main(string[] arguments)
    {
        if (ClientOptions.Take(arguments) is not { } common || common.LibraryPath is not null && common.SettingsPath is not null)
            return Usage();
        var args = common.Rest;
        if (args is [] or [LauncherHost.WindowCommand] or [LauncherHost.WindowCommand, LauncherHost.MessageOption, _] && common.SettingsPath is null)
            return Launch(new(common.LibraryPath ?? GameLibrary.UsualRoot), args);
        if (common.LibraryPath is not null)
            return Usage();
        if (common.SettingsPath is { } settingsPath)
            try
            {
                ClientSettings.Current = ClientSettings.Load(settingsPath);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Settings failed. {exception.Message}");
                return 1;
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

        if (args is ["--preview-ultima2", var ultima2Module, var playerDirectory, ..] &&
            TryReadUltima2Options(args.AsSpan(3), out var ultima2Presentation, out var ultima2FontPath,
                out var pc98FontPath) &&
            !string.IsNullOrWhiteSpace(ultima2Module) && !string.IsNullOrWhiteSpace(playerDirectory))
        {
            try
            {
                // The PC-9801 pack is used when the module has it. Asking for it, or for its font, requires it.
                var art = ultima2Presentation == Ultima2PresentationChoice.Dos ? null :
                    Ultima2Pc98Presentation.Load(ultima2Module);
                if (art is null && (ultima2Presentation == Ultima2PresentationChoice.Pc98 || pc98FontPath is not null))
                    throw new InvalidDataException("Import the Pony Canyon PC-9801 Program files first.");
                var music = art is null ? null : Ultima2Pc98Presentation.LoadMusic(ultima2Module);
                using var game = new Ultima2Game(Ultima2DosModule.Load(ultima2Module), playerDirectory, art)
                {
                    AdapterFont = ultima2FontPath is null ? null : DosAdapterFont.Load(ultima2FontPath),
                    Pc98Music = music,
                    Pc98Font = pc98FontPath is null ? null : Pc98FontRom.Load(pc98FontPath)
                };
                game.Run();
                return 0;
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Ultima II preview failed. {exception.Message}");
                return 1;
            }
        }

        if (args is ["--preview-ultima3", var ultima3Module, var ultima3Player, ..] &&
            TryReadUltima3Options(args.AsSpan(3), out var ultima3Presentation) &&
            !string.IsNullOrWhiteSpace(ultima3Module) && !string.IsNullOrWhiteSpace(ultima3Player))
        {
            try
            {
                var amiga = ultima3Presentation == Ultima3PresentationChoice.Dos ? null :
                    Ultima3AmigaPresentation.Load(ultima3Module);
                if (amiga is null && ultima3Presentation == Ultima3PresentationChoice.Amiga)
                    throw new InvalidDataException("The module has no Amiga presentation. Import it again with --amiga-disk.");
                using var game = new Ultima3Game(Ultima3DosModule.Load(ultima3Module), ultima3Player, amiga);
                game.Run();
                return 0;
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Ultima III preview failed. {exception.Message}");
                return 1;
            }
        }

        if (args is ["--preview-ultima4", var ultima4Module, var ultima4Player, ..] &&
            Ultima4Graphics.TryRead(args.AsSpan(3), out var ultima4Graphics) &&
            !string.IsNullOrWhiteSpace(ultima4Module) && !string.IsNullOrWhiteSpace(ultima4Player))
        {
            try
            {
                var module = Ultima4DosModule.Load(ultima4Module);
                var amiga = Ultima4Graphics.LoadAmiga(ultima4Graphics, ultima4Module);
                using var game = new Ultima4Game(module, ultima4Player, Ultima4Graphics.Display(ultima4Graphics, module, amiga?.Art),
                    amiga?.Audio)
                {
                    MapDisplay = () => Ultima4Graphics.Display(ultima4Graphics, module, amiga?.Art)
                };
                game.Run();
                return 0;
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Ultima IV preview failed. {exception.Message}");
                return 1;
            }
        }

        if (args is ["--preview-ultima5", var ultima5Module, var ultima5Player, ..] &&
            !string.IsNullOrWhiteSpace(ultima5Module) && !string.IsNullOrWhiteSpace(ultima5Player) &&
            TryReadUltima5Options(args.AsSpan(3), out var ultima5Presentation, out var ultima4Folder, out var townsFont))
        {
            try
            {
                var module = Ultima5DosModule.Load(ultima5Module);
                using var game = new Ultima5Game(module, ultima5Player, Ultima5Graphics.Display(ultima5Presentation, module, ultima5Module, townsFont), ultima4Folder,
                    Ultima5Graphics.UsesTowns(ultima5Presentation, ultima5Module) ? Ultima5TownsSound.Load(ultima5Module) : null)
                {
                    MapDisplay = () => Ultima5Graphics.Display(ultima5Presentation, module, ultima5Module)
                };
                game.Run();
                return 0;
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Ultima V preview failed. {exception.Message}");
                return 1;
            }
        }

        if (args is ["--preview-title", _, ..] && !string.IsNullOrWhiteSpace(args[1]) &&
            TryReadAkalabethOptions(args.AsSpan(2), out var romPath, out var gameFolder, out var resumes))
        {
            var module = args[1];
            StartupPreview preview;
            try
            {
                var characterRom = romPath is null ? null : Apple2TextRom.Load(romPath);
                preview = new(AkalabethStartup.Load(module), Apple2TitlePack.Load(module), characterRom,
                    GameCatalog.AkalabethOptions(ClientSettings.Current));
                if (resumes)
                    preview.Resume(AkalabethGameFile.Read(gameFolder!));
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Title preview failed. {exception.Message}");
                return 1;
            }

            using var game = new SosariaGame(preview, gameFolder);
            game.Run();
            return 0;
        }

        if (args is ["--preview-ultima1", var modulePath, var rosterPath, ..] &&
            TryReadPreviewOptions(args.AsSpan(3), out var dosPresentation, out var clock, out var adapterFontPath) &&
            !string.IsNullOrWhiteSpace(modulePath) && !string.IsNullOrWhiteSpace(rosterPath))
        {
            try
            {
                var startup = Ultima1Startup.Load(modulePath, rosterPath, clock);
                var adapterFont = adapterFontPath is null ? null : DosAdapterFont.Load(adapterFontPath);
                var art = Ultima1DosArt.Load(modulePath);
                var iigs = dosPresentation ? null : Ultima1IigsPresentation.Load(modulePath);
                var audio = iigs is null ? null : new Ultima1IigsPlayback(iigs.ReadSamples());
                if (iigs is not null)
                    art = art with { Iigs = iigs.ReadArt() };
                Directory.CreateDirectory(rosterPath);
                using var game = new Ultima1Game(startup, art, audio is null ? null : audio.GetSample, rosterPath)
                {
                    IigsMusic = iigs is null ? null : iigs.ReadMusic,
                    AdapterFont = adapterFont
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

        return Usage();
    }

    /// <summary>Runs the launcher's window, or without the command for it the process that starts the window and the games.</summary>
    private static int Launch(GameLibrary library, string[] args)
    {
        try
        {
            if (args is [])
                return LauncherHost.Run(library);
            library.Repair();
            var message = args.ElementAtOrDefault(2);
            try
            {
                ClientSettings.Current = ClientSettings.Load(library.SettingsPath);
            }
            catch (InvalidDataException exception)
            {
                // Kept beside the new file, which the first change writes.
                File.Move(library.SettingsPath, library.SettingsPath + ".damaged", overwrite: true);
                ClientSettings.Current = ClientSettings.Load(library.SettingsPath);
                message = exception.Message;
            }
            using var launcher = new LauncherGame(library, message);
            launcher.Run();
            return launcher.Plays ? LauncherHost.PlayCode : 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Launcher failed. {exception.Message}");
            return 1;
        }
    }

    private static int Usage()
    {
        Console.Error.WriteLine(
            "Usage: OpenSosaria.Client [--library <directory>] | OpenSosaria.Client [--settings <file>] [--check-module <directory> | --preview-title <directory> [--character-rom <file>] [--saves <directory> [--resume]] | " +
            "--preview-ultima1 <module-directory> <roster-directory> [--dos-presentation] [--clock HH:MM:SS.hh] " +
            "[--adapter-font <file>] | --preview-ultima2 <module-directory> <player-directory> [--adapter-font <file>] " +
            "[--dos-presentation | --pc98-presentation] [--pc98-font <file>] | " +
            "--preview-ultima3 <module-directory> <player-directory> [--dos-presentation | --amiga-presentation] | " +
            "--preview-ultima4 <module-directory> <player-directory> " +
            "[--dos-presentation | --cga-presentation | --tandy-presentation | --amiga-presentation] | " +
            "--preview-ultima5 <module-directory> <player-directory> [--ultima4 <player-directory>] " +
            "[--dos-presentation | --cga-presentation | --tandy-presentation | --fmtowns-presentation] [--fmtowns-font <file>]]");
        return 2;
    }

    /// <param name="folder">Where the game is kept and its autosave stands beside, which only OpenSosaria has.</param>
    internal static bool TryReadAkalabethOptions(ReadOnlySpan<string> options, out string? characterRom, out string? folder, out bool resumes)
    {
        (characterRom, folder, resumes) = (null, null, false);
        for (; !options.IsEmpty; options = options[1..])
            if (options is ["--character-rom", var rom, ..] && characterRom is null && !string.IsNullOrWhiteSpace(rom))
            {
                characterRom = rom;
                options = options[1..];
            }
            else if (options is ["--saves", var saves, ..] && folder is null && !string.IsNullOrWhiteSpace(saves))
            {
                folder = saves;
                options = options[1..];
            }
            else if (options[0] == "--resume" && !resumes)
                resumes = true;
            else
                return false;
        return !resumes || folder is not null;
    }

    internal static bool TryReadUltima3Options(ReadOnlySpan<string> options, out Ultima3PresentationChoice presentation)
    {
        presentation = options switch
        {
            ["--dos-presentation"] => Ultima3PresentationChoice.Dos,
            ["--amiga-presentation"] => Ultima3PresentationChoice.Amiga,
            _ => Ultima3PresentationChoice.Automatic
        };
        return options.IsEmpty || options.Length == 1 && presentation != Ultima3PresentationChoice.Automatic;
    }

    /// <param name="ultima4Folder">Where the Avatar of Ultima IV is saved, for the transfer.</param>
    /// <param name="townsFont">A dump of the FM Towns' memory of letters.</param>
    internal static bool TryReadUltima5Options(ReadOnlySpan<string> options, out Ultima5PresentationChoice presentation, out string? ultima4Folder,
        out string? townsFont)
    {
        ultima4Folder = townsFont = null;
        if (options is ["--ultima4", var folder, ..] && !string.IsNullOrWhiteSpace(folder))
        {
            ultima4Folder = folder;
            options = options[2..];
        }
        if (options is [.., "--fmtowns-font", var font] && !string.IsNullOrWhiteSpace(font))
        {
            townsFont = font;
            options = options[..^2];
        }
        return Ultima5Display.TryRead(options, out presentation);
    }

    internal static bool TryReadUltima2Options(ReadOnlySpan<string> options,
        out Ultima2PresentationChoice presentation, out string? fontPath, out string? pc98FontPath)
    {
        presentation = Ultima2PresentationChoice.Automatic;
        fontPath = pc98FontPath = null;
        while (!options.IsEmpty)
        {
            if (options[0] is "--pc98-presentation" or "--dos-presentation" &&
                presentation == Ultima2PresentationChoice.Automatic)
            {
                presentation = options[0] == "--dos-presentation" ? Ultima2PresentationChoice.Dos :
                    Ultima2PresentationChoice.Pc98;
                options = options[1..];
            }
            else if (options is ["--adapter-font", var path, ..] && fontPath is null && !string.IsNullOrWhiteSpace(path))
            {
                fontPath = path;
                options = options[2..];
            }
            else if (options is ["--pc98-font", var romPath, ..] && pc98FontPath is null && !string.IsNullOrWhiteSpace(romPath))
            {
                pc98FontPath = romPath;
                options = options[2..];
            }
            else
                return false;
        }
        return presentation != Ultima2PresentationChoice.Dos || pc98FontPath is null;
    }

    // --clock freezes the local time the session reads, so the clock-seeded dungeon contents can be repeated in
    // screen checks against an original whose clock helper is patched to the same value. --adapter-font names the
    // player's 8 by 8 display-adapter font dump for the DOS text cells.
    internal static bool TryReadPreviewOptions(ReadOnlySpan<string> options, out bool dosPresentation,
        out TimeProvider? clock, out string? adapterFont)
    {
        dosPresentation = false;
        clock = null;
        adapterFont = null;
        for (var i = 0; i < options.Length; i++)
        {
            if (options[i] == "--dos-presentation" && !dosPresentation)
                dosPresentation = true;
            else if (options[i] == "--clock" && clock is null && i + 1 < options.Length &&
                     TimeSpan.TryParseExact(options[i + 1], @"hh\:mm\:ss\.ff", CultureInfo.InvariantCulture, out var time))
            {
                clock = new FixedClock(time);
                i++;
            }
            else if (options[i] == "--adapter-font" && adapterFont is null && i + 1 < options.Length &&
                     !string.IsNullOrWhiteSpace(options[i + 1]))
                adapterFont = options[++i];
            else
                return false;
        }
        return true;
    }

    private sealed class FixedClock(TimeSpan time) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero) + time;
    }
}
