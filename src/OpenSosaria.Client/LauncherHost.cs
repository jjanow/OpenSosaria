using System.Diagnostics;
using OpenSosaria.Importer;

namespace OpenSosaria.Client;

/// <summary>
/// Shows the launcher, starts the game chosen in it, and shows it again after the game. Each is a process of its own, because one
/// process can open only one game window.
/// </summary>
internal static class LauncherHost
{
    internal const string WindowCommand = "--launcher", MessageOption = "--message";
    /// <summary>The launcher's exit code when a game was chosen.</summary>
    internal const int PlayCode = 10;

    internal static int Run(GameLibrary library, Func<IReadOnlyList<string>, (int Code, string Errors)>? start = null)
    {
        start ??= Start;
        string? message = null;
        while (true)
        {
            List<string> arguments = [WindowCommand, ClientOptions.Library, library.Root];
            if (message is not null)
                arguments.AddRange([MessageOption, message]);
            var (code, _) = start(arguments);
            if (code != PlayCode)
                return code;
            message = Play(library, start);
        }
    }

    /// <summary>Runs the chosen game.</summary>
    /// <returns>What went wrong, or null.</returns>
    private static string? Play(GameLibrary library, Func<IReadOnlyList<string>, (int Code, string Errors)> start)
    {
        try
        {
            var settings = ClientSettings.Load(library.SettingsPath);
            var game = GameCatalog.All.FirstOrDefault(game => game.Id == settings.LastGame) ??
                throw new InvalidDataException($"No game '{settings.LastGame}'.");
            var (code, errors) = start([.. GameCatalog.Arguments(game, library, settings), ClientOptions.Settings, library.SettingsPath]);
            return code == 0 ? null : ErrorLine(errors) ?? Launcher.Own("game-stopped", code);
        }
        catch (Exception exception) when (GameImports.IsRefusal(exception) || exception is System.ComponentModel.Win32Exception)
        {
            return exception.Message;
        }
    }

    /// <summary>The line that tells the player what happened, among whatever sound and graphics drivers also wrote.</summary>
    internal static string? ErrorLine(string errors)
    {
        var lines = errors.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return lines.LastOrDefault(line => line.Contains("preview failed.", StringComparison.Ordinal) ||
            line.StartsWith("Unhandled exception.", StringComparison.Ordinal)) ?? lines.LastOrDefault();
    }

    private static (int Code, string Errors) Start(IReadOnlyList<string> arguments)
    {
        var program = Environment.ProcessPath ?? throw new InvalidOperationException("The program's own path is not known.");
        var start = new ProcessStartInfo(program) { RedirectStandardError = true, UseShellExecute = false };
        // Run as "dotnet OpenSosaria.Client.dll", the process is dotnet and needs the library's name first.
        if (Path.GetFileNameWithoutExtension(program).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(LauncherHost).Assembly.Location);
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Console.Error.Write(errors);
        return (process.ExitCode, errors);
    }
}

/// <summary>The options that are taken off the command line before a game reads its own.</summary>
internal sealed record ClientOptions(string? LibraryPath, string? SettingsPath, string[] Rest)
{
    internal const string Library = "--library", Settings = "--settings";

    /// <returns>Null when an option is there twice or without its value.</returns>
    internal static ClientOptions? Take(IReadOnlyList<string> arguments)
    {
        string? library = null, settings = null;
        List<string> rest = [];
        for (var index = 0; index < arguments.Count; index++)
        {
            if (arguments[index] is not (Library or Settings))
            {
                rest.Add(arguments[index]);
                continue;
            }
            var isLibrary = arguments[index] == Library;
            if ((isLibrary ? library : settings) is not null || ++index == arguments.Count || string.IsNullOrWhiteSpace(arguments[index]))
                return null;
            if (isLibrary)
                library = arguments[index];
            else
                settings = arguments[index];
        }
        return new(library, settings, [.. rest]);
    }
}
