using System.Text.Json;
using OpenSosaria.Data;
using OpenSosaria.Importer;

namespace OpenSosaria.Client;

/// <summary>A choice on a game's page of the launcher.</summary>
/// <param name="Name">The name in the settings, and in the texts after "option-".</param>
/// <param name="Values">What can be chosen, the usual one first. Empty for a file.</param>
/// <param name="Needs">The presentation pack without which the choice means nothing, or null.</param>
internal sealed record GameOption(string Name, IReadOnlyList<string> Values, string? Needs = null)
{
    internal bool IsFile => Values.Count == 0;
}

/// <summary>A choice of an edition's or adapter's art.</summary>
/// <param name="Pack">The pack it needs, or null for one that is always there.</param>
/// <param name="Argument">What the command line calls it, or null for the usual choice.</param>
internal sealed record GameArt(string Name, string? Pack, string? Argument);

/// <summary>One game as the launcher knows it.</summary>
/// <param name="Command">The command that starts it.</param>
/// <param name="SaveFolders">How many folders for saved games can be chosen.</param>
internal sealed record GameEntry(string Id, string Command, int SaveFolders, IReadOnlyList<GameArt> Art, IReadOnlyList<GameOption> Options);

/// <summary>The games, what can be chosen for each, and the command line that starts one with the player's choices.</summary>
internal static class GameCatalog
{
    internal const string Akalabeth = GameImports.Akalabeth, Ultima1 = GameImports.Ultima1, Ultima2 = GameImports.Ultima2,
        Ultima3 = GameImports.Ultima3, Ultima4 = GameImports.Ultima4, Ultima5 = GameImports.Ultima5;
    internal const string On = "on", Off = "off", Automatic = "automatic";
    internal const string Art = "art", SaveFolder = "save-folder";
    internal const string MusicOff = "music-off", ManualStrength = "manual-strength", DifficultyScaling = "difficulty-scaling",
        KillOnlyHitPoints = "kill-only-hit-points", RepeatableZero = "repeatable-zero", KeepGame = "keep-game", Automap = "automap";
    internal const string CharacterRom = "character-rom", AdapterFont = "adapter-font", Pc98Font = "pc98-font", FmTownsFont = "fmtowns-font";
    private const int Folders = 9;
    private static readonly string[] Switch = [Off, On];
    private static readonly GameArt Usual = new(Automatic, null, null), Dos = new("dos", null, "--dos-presentation");

    internal static IReadOnlyList<GameEntry> All { get; } =
    [
        new(Akalabeth, "--preview-title", Folders, [],
            [new(KeepGame, Switch), new(DifficultyScaling, Switch), new(KillOnlyHitPoints, Switch), new(RepeatableZero, Switch), new(Automap, Switch), new(CharacterRom, [])]),
        new(Ultima1, "--preview-ultima1", Folders, [Usual, Dos], [new(Automap, Switch), new(AdapterFont, [])]),
        new(Ultima2, "--preview-ultima2", Folders, [Usual, Dos, new("pc98", Ultima2Pc98Presentation.PackId, "--pc98-presentation")],
            [new(ManualStrength, Switch), new(Automap, Switch), new(AdapterFont, []), new(Pc98Font, [], Ultima2Pc98Presentation.PackId)]),
        new(Ultima3, "--preview-ultima3", Folders, [Usual, Dos, new("amiga", Ultima3AmigaPresentation.PackId, "--amiga-presentation")],
            [new(MusicOff, Switch, Ultima3AmigaPresentation.PackId), new(Automap, Switch)]),
        new(Ultima4, "--preview-ultima4", Folders,
            [Usual, Dos, new("cga", "dos-cga", "--cga-presentation"), new("tandy", null, "--tandy-presentation"),
                new("amiga", Ultima4AmigaPresentation.PackId, "--amiga-presentation")],
            [new(MusicOff, Switch, Ultima4AmigaPresentation.PackId), new(Automap, Switch)]),
        new(Ultima5, "--preview-ultima5", Folders, [Usual, Dos, new("cga", "dos-cga", "--cga-presentation"), new("tandy", null, "--tandy-presentation"),
                new("fmtowns", Ultima5TownsPresentation.PackId, "--fmtowns-presentation")],
            [new(MusicOff, Switch, Ultima5TownsPresentation.PackId), new(Automap, Switch), new(FmTownsFont, [], Ultima5TownsPresentation.PackId)])
    ];

    internal static GameEntry Find(string id) => All.First(game => game.Id == id);

    /// <summary>Whether folders for saved games can be chosen. Akalabeth's original saves nothing, so there only if the player wants it.</summary>
    internal static bool KeepsGames(GameEntry game, ClientSettings settings) =>
        game.SaveFolders > 0 && (game.Id != Akalabeth || settings.Autosave || settings.IsOn(Akalabeth, KeepGame));

    /// <summary>The art that a module with these packs can show. One kind alone is no choice.</summary>
    internal static IReadOnlyList<GameArt> ArtFor(GameEntry game, IReadOnlySet<string> packs)
    {
        var art = game.Art.Where(choice => choice.Pack is null || packs.Contains(choice.Pack)).ToArray();
        return packs.Count > 1 || art.Any(choice => choice.Argument is not null and not "--dos-presentation") ? art : [];
    }

    /// <summary>The names of the presentation packs in a module.</summary>
    /// <exception cref="InvalidDataException">The folder holds no module that this version can play.</exception>
    internal static HashSet<string> Packs(string moduleDirectory)
    {
        var bytes = File.ReadAllBytes(Path.Combine(moduleDirectory, "module.json"));
        ModuleRules.Read(new MemoryStream(bytes));
        using var manifest = JsonDocument.Parse(bytes);
        return [.. manifest.RootElement.GetProperty("presentationPacks").EnumerateArray().Select(pack => pack.GetProperty("id").GetString()!)];
    }

    /// <summary>The arguments that start a game as the settings say.</summary>
    internal static List<string> Arguments(GameEntry game, GameLibrary library, ClientSettings settings)
    {
        var chosen = settings.Game(game.Id);
        var module = library.ModuleOf(game.Id) ?? throw new InvalidDataException($"No module for '{game.Id}'.");
        List<string> arguments = [game.Command, module];
        if (KeepsGames(game, settings) && game.Id != Akalabeth)
        {
            var player = library.PlayerFolder(game.Id, settings);
            Directory.CreateDirectory(player);
            arguments.Add(player);
        }
        if (game.Id == Akalabeth && KeepsGames(game, settings))
        {
            var folder = library.PlayerFolder(game.Id, settings);
            arguments.AddRange(["--saves", folder]);
            if (settings.Resumes && SaveSlots.In(game.Id, folder) is not null)
                arguments.Add("--resume");
        }
        if (game.Id == Ultima5)
            arguments.AddRange(["--ultima4", library.PlayerFolder(Ultima4, settings)]);
        var packs = Packs(module);
        var art = ArtFor(game, packs).FirstOrDefault(choice => choice.Name == chosen.Options.GetValueOrDefault(Art));
        if (art?.Argument is { } argument)
            arguments.Add(argument);
        foreach (var option in game.Options.Where(option => option.IsFile))
            // The DOS look has no use for the Japanese font, and the command line refuses the two together.
            if (chosen.Options.GetValueOrDefault(option.Name) is { } path && (option.Needs is null || packs.Contains(option.Needs) && art?.Name != "dos"))
                arguments.AddRange(["--" + option.Name, path]);
        return arguments;
    }

    /// <summary>Checks that a file can be used for an option.</summary>
    internal static void CheckFile(string option, string path)
    {
        switch (option)
        {
            case CharacterRom: Apple2TextRom.Load(path); break;
            case AdapterFont: DosAdapterFont.Load(path); break;
            case Pc98Font: Pc98FontRom.Load(path); break;
            case FmTownsFont: Ultima5Graphics.ReadMachineLetters(path); break;
            default: throw new ArgumentException($"'{option}' takes no file.", nameof(option));
        }
    }

    /// <summary>Akalabeth's rules options as the settings say.</summary>
    internal static Core.AkalabethOptions AkalabethOptions(ClientSettings settings) => new()
    {
        PlaybookDifficultyScaling = settings.IsOn(Akalabeth, DifficultyScaling),
        KillOnlyExitHitPoints = settings.IsOn(Akalabeth, KillOnlyHitPoints),
        RepeatableLuckyNumberZero = settings.IsOn(Akalabeth, RepeatableZero)
    };
}
