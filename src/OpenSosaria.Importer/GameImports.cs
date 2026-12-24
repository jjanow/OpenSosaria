using System.Text.Json;

namespace OpenSosaria.Importer;

/// <summary>The files and folders of the player's that a game's module is made from.</summary>
public static class SourcePart
{
    /// <summary>The rules: a disk image for Akalabeth, a folder of DOS files for the others, for Ultima II the Program Master.</summary>
    public const string Rules = "rules";
    public const string PlayerMaster = "player-master", Galactic = "galactic", PlayerFiles = "player-files";
    /// <summary>The art and sound of other editions.</summary>
    public const string Pc98 = "pc98", FmTowns = "fmtowns", Amiga = "amiga", IigsResources = "iigs-resources", IigsProgram = "iigs-program";
}

/// <summary>A part found for a game, or what is wrong with something that looked like one.</summary>
public sealed record FoundSource(string Game, string Part, string Path, string? Problem = null);

/// <summary>What a folder holds.</summary>
/// <param name="IsCut">The folder has more in it than was looked at.</param>
public sealed record FoundSources(IReadOnlyList<FoundSource> Sources, bool IsCut)
{
    /// <summary>The usable parts of a game by name, the first of each.</summary>
    public Dictionary<string, string> Of(string game) => Sources.Where(source => source.Game == game && source.Problem is null)
        .DistinctBy(source => source.Part).ToDictionary(source => source.Part, source => source.Path);
}

/// <summary>Finds the player's copies of the games in a folder and makes modules of them.</summary>
public static class GameImports
{
    public const string Akalabeth = "akalabeth", Ultima1 = "ultima1", Ultima2 = "ultima2", Ultima3 = "ultima3", Ultima4 = "ultima4",
        Ultima5 = "ultima5";
    private const int DeepestFolder = 8, MostFolders = 20_000;
    private static readonly string[] discImages = [".ccd", ".cue", ".img", ".bin", ".iso"];
    private const string ResourceForkEnd = "#b3db02r";

    /// <summary>Whether an importer throws this for files that it cannot use, or that cannot be read.</summary>
    public static bool IsRefusal(Exception exception) => exception is IOException or InvalidDataException or UnauthorizedAccessException
        or JsonException or ArgumentException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException;

    /// <summary>
    /// The parts a game cannot do without. The player files of Ultima IV and V are needed only for a copy that keeps them apart, and the
    /// importer says so.
    /// </summary>
    public static IReadOnlyList<string> Needed(string game) =>
        game == Ultima2 ? [SourcePart.Rules, SourcePart.PlayerMaster, SourcePart.Galactic] : [SourcePart.Rules];

    /// <summary>Makes a module in an empty folder and checks it against the player's files.</summary>
    public static void Import(string game, IReadOnlyDictionary<string, string> sources, string moduleDirectory)
    {
        var rules = sources[SourcePart.Rules];
        var amiga = sources.GetValueOrDefault(SourcePart.Amiga);
        switch (game)
        {
            case Akalabeth:
                AkalabethRetailImporter.Import(rules, moduleDirectory);
                AkalabethRetailImporter.Verify(rules, moduleDirectory);
                break;
            case Ultima1:
                var (resources, program) = (sources.GetValueOrDefault(SourcePart.IigsResources), sources.GetValueOrDefault(SourcePart.IigsProgram));
                Ultima1DosImporter.Import(rules, moduleDirectory, resources, program);
                Ultima1DosImporter.Verify(rules, moduleDirectory, resources, program);
                break;
            case Ultima2:
                var (player, galactic, pc98) = (sources[SourcePart.PlayerMaster], sources[SourcePart.Galactic],
                    sources.GetValueOrDefault(SourcePart.Pc98));
                Ultima2DosImporter.Import(rules, player, galactic, moduleDirectory, pc98);
                Ultima2DosImporter.Verify(rules, player, galactic, moduleDirectory, pc98);
                break;
            case Ultima3:
                Ultima3DosImporter.Import(rules, moduleDirectory, amiga);
                Ultima3DosImporter.Verify(rules, moduleDirectory, amiga);
                break;
            case Ultima4:
                var files = sources.GetValueOrDefault(SourcePart.PlayerFiles);
                Ultima4DosImporter.Import(rules, moduleDirectory, files, amiga);
                Ultima4DosImporter.Verify(rules, moduleDirectory, files, amiga);
                break;
            case Ultima5:
                var playerDisk = sources.GetValueOrDefault(SourcePart.PlayerFiles);
                var disc = sources.GetValueOrDefault(SourcePart.FmTowns);
                Ultima5DosImporter.Import(rules, moduleDirectory, playerDisk, disc);
                Ultima5DosImporter.Verify(rules, moduleDirectory, playerDisk, disc);
                break;
            default:
                throw new ArgumentException($"No importer for '{game}'.", nameof(game));
        }
    }

    /// <summary>
    /// Looks through a folder and those in it, nearest first, for anything the importers can use. Files are only read, and links
    /// are not followed.
    /// </summary>
    public static FoundSources Find(string folder, CancellationToken cancel = default)
    {
        var found = new List<FoundSource>();
        var playerDisks = new List<(string Game, string Path)>();
        var plain = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var waiting = new Queue<(string Path, int Depth)>([(Path.GetFullPath(folder), 0)]);
        var (seen, isCut) = (0, false);
        while (waiting.TryDequeue(out var next))
        {
            cancel.ThrowIfCancellationRequested();
            if (++seen > MostFolders)
            {
                isCut = true;
                break;
            }
            string[] files, inner;
            try
            {
                files = [.. Directory.EnumerateFiles(next.Path, "*", plain).Order(StringComparer.Ordinal)];
                inner = [.. Directory.EnumerateDirectories(next.Path, "*", plain).Order(StringComparer.Ordinal)];
            }
            catch (Exception exception) when (next.Depth > 0 && exception is IOException or UnauthorizedAccessException)
            {
                // Gone since it was listed.
                continue;
            }
            Look(next.Path, files);
            if (next.Depth < DeepestFolder)
                foreach (var path in inner)
                    waiting.Enqueue((path, next.Depth + 1));
            else
                isCut |= inner.Length > 0;
        }
        Pair(Ultima4, Ultima4DosImporter.Check);
        Pair(Ultima5, Ultima5DosImporter.Check);
        return new(found, isCut);

        // The two disks of a game may be in folders of their own. A copy that has everything in one folder goes first.
        void Pair(string game, Action<string, string?> check)
        {
            var programs = found.Where(source => source.Game == game && source.Part == SourcePart.Rules).ToArray();
            if (programs.Any(source => source.Problem is null))
                return;
            foreach (var program in programs)
            {
                string? refusal = null;
                foreach (var (_, player) in playerDisks.Where(disk => disk.Game == game)
                    .OrderByDescending(disk => Path.GetDirectoryName(disk.Path) == Path.GetDirectoryName(program.Path)))
                {
                    cancel.ThrowIfCancellationRequested();
                    var place = found.IndexOf(program);
                    if (Problem(() => check(program.Path, player)) is { } problem)
                    {
                        // The nearest Player disk is the likeliest to belong to the program.
                        refusal ??= problem;
                        continue;
                    }
                    found[place] = program with { Problem = null };
                    found.Insert(place + 1, new(game, SourcePart.PlayerFiles, player));
                    return;
                }
                if (refusal is not null)
                    found[found.IndexOf(program)] = program with { Problem = refusal };
            }
        }

        void Look(string directory, string[] paths)
        {
            var names = paths.Select(path => Path.GetFileName(path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (names.Contains("OUT.EXE") && names.Contains("TCD.BIN"))
                Add(Ultima1, SourcePart.Rules, directory, () => Ultima1DosImporter.Check(directory));
            if (names.Contains("ULTIMAII.COM"))
                Add(Ultima2, SourcePart.Rules, directory, () => Ultima2DosImporter.CheckProgram(directory));
            if (Ultima2DosImporter.HoldsPlayerMaster(names))
                Add(Ultima2, SourcePart.PlayerMaster, directory, () => Ultima2DosImporter.CheckPlayerMaster(directory));
            if (Ultima2DosImporter.HoldsGalactic(names))
                Add(Ultima2, SourcePart.Galactic, directory, () => Ultima2DosImporter.CheckGalactic(directory));
            if (names.Contains("U2TILE.BIN") && names.Contains("SCORE.DAT"))
                Add(Ultima2, SourcePart.Pc98, directory, () => Ultima2Pc98Pack.Export(directory, []));
            if (names.Contains("EXODUS.COM") && names.Contains("BOOTUP.COM"))
                Add(Ultima3, SourcePart.Rules, directory, () => Ultima3DosImporter.Check(directory));
            if (names.Contains("AVATAR.EXE") && names.Contains("TITLE.EXE"))
                Add(Ultima4, SourcePart.Rules, directory, () => Ultima4DosImporter.Check(directory));
            if (names.Contains("ULTIMA.EXE") && names.Contains("DATA.OVL"))
                Add(Ultima5, SourcePart.Rules, directory, () => Ultima5DosImporter.Check(directory));
            if (names.Contains("BRITAIN.ULT") && !names.Contains("AVATAR.EXE"))
                playerDisks.Add((Ultima4, directory));
            if (names.Contains("BRIT.DAT") && !names.Contains("ULTIMA.EXE"))
                playerDisks.Add((Ultima5, directory));
            foreach (var path in paths)
                LookAt(path);
        }

        void LookAt(string path)
        {
            if (path.EndsWith(".ipf", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".adf", StringComparison.OrdinalIgnoreCase))
            {
                // Other disks are nothing to tell the player about.
                foreach (var (game, export) in new (string, Action)[]
                    { (Ultima3, () => Ultima3AmigaPack.Export(path, [])), (Ultima4, () => Ultima4AmigaPack.Export(path, [])) })
                    if (Problem(export) is null)
                        found.Add(new(game, SourcePart.Amiga, path));
            }
            else if (path.EndsWith(ResourceForkEnd, StringComparison.OrdinalIgnoreCase))
            {
                var program = path[..^1];
                if (File.Exists(program) && Problem(() => Ultima1IigsPack.Export(path, program, [])) is null)
                {
                    found.Add(new(Ultima1, SourcePart.IigsResources, path));
                    found.Add(new(Ultima1, SourcePart.IigsProgram, program));
                }
            }
            else if (discImages.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            {
                // An image with a sheet beside it is found by the sheet. Other discs are nothing to tell the player about.
                if ((CompactDisc.SheetOf(path) ?? path) == path && Problem(() => Ultima5TownsPack.Check(path)) is null)
                    found.Add(new(Ultima5, SourcePart.FmTowns, path));
            }
            // Other Apple II disks have the same length. Only one that calls itself a D13 is worth a word.
            else if (LengthOf(path) == AkalabethRetailDisk.ImageLength && Problem(() => AkalabethRetailDisk.Read(path)) is var problem &&
                (problem is null || path.EndsWith(".d13", StringComparison.OrdinalIgnoreCase)))
                found.Add(new(Akalabeth, SourcePart.Rules, path, problem));
        }

        static long LengthOf(string path)
        {
            try
            {
                return new FileInfo(path).Length;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return 0;
            }
        }

        void Add(string game, string part, string path, Action check) => found.Add(new(game, part, path, Problem(check)));

        static string? Problem(Action check)
        {
            try
            {
                check();
                return null;
            }
            catch (Exception exception)
            {
                // The files here can be anything at all, and whatever a check stumbles over must not end the search.
                return exception.Message;
            }
        }
    }
}
