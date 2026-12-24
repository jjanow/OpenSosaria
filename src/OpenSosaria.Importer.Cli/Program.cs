namespace OpenSosaria.Importer.Cli;

internal static class Program
{
    public static int Main(string[] args)
    {
        if (args is ["--help"] or ["-h"])
        {
            Console.WriteLine("OpenSosaria importer");
            Console.WriteLine("  import <retail-akalabeth.d13> <empty-module-directory>");
            Console.WriteLine("  verify <retail-akalabeth.d13> <module-directory>");
            Console.WriteLine("  import <ultima1-dos-program-directory> <empty-module-directory> [--iigs-resource-fork <file> --iigs-program <file>]");
            Console.WriteLine("  verify <ultima1-dos-program-directory> <module-directory> [--iigs-resource-fork <file> --iigs-program <file>]");
            Console.WriteLine("  import-ultima2 <program-master-directory> <player-master-directory> <galactic-directory> <empty-module-directory> [--pc98-program-directory <directory>]");
            Console.WriteLine("  verify-ultima2 <program-master-directory> <player-master-directory> <galactic-directory> <module-directory> [--pc98-program-directory <directory>]");
            Console.WriteLine("  import-ultima3 <program-directory> <empty-module-directory> [--amiga-disk <image.ipf|image.adf>]");
            Console.WriteLine("  verify-ultima3 <program-directory> <module-directory> [--amiga-disk <image.ipf|image.adf>]");
            Console.WriteLine("  import-ultima4 <program-directory> <empty-module-directory> [--player-files <directory>] [--amiga-disk <image.ipf|image.adf>]");
            Console.WriteLine("  verify-ultima4 <program-directory> <module-directory> [--player-files <directory>] [--amiga-disk <image.ipf|image.adf>]");
            Console.WriteLine("  import-ultima5 <program-directory> <empty-module-directory> [--player-files <directory>] [--fmtowns-disc <image.cue|image.ccd|image.iso>]");
            Console.WriteLine("  verify-ultima5 <program-directory> <module-directory> [--player-files <directory>] [--fmtowns-disc <image.cue|image.ccd|image.iso>]");
            return 0;
        }

        try
        {
            if (args is ["import-ultima5" or "verify-ultima5", var ultima5Files, var ultima5Module, ..] &&
                TryReadOptions(args.AsSpan(3), "--fmtowns-disc", out var playerFiles, out var townsDisc))
            {
                if (args[0] == "import-ultima5")
                {
                    Ultima5DosImporter.Import(ultima5Files, ultima5Module, playerFiles, townsDisc);
                    Console.WriteLine($"Imported Ultima V DOS files into '{ultima5Module}'.");
                }
                else
                {
                    foreach (var (name, length) in Ultima5DosImporter.Verify(ultima5Files, ultima5Module, playerFiles, townsDisc))
                        PrintBlock("rules", name.ToLowerInvariant(), length, false);
                }
                return 0;
            }

            if (args is ["import-ultima4" or "verify-ultima4", var ultima4Files, var ultima4Module, ..] &&
                TryReadOptions(args.AsSpan(3), "--amiga-disk", out var player, out var ultima4Amiga))
            {
                if (args[0] == "import-ultima4")
                {
                    Ultima4DosImporter.Import(ultima4Files, ultima4Module, player, ultima4Amiga);
                    Console.WriteLine($"Imported Ultima IV DOS files into '{ultima4Module}'.");
                }
                else
                {
                    foreach (var (name, length) in Ultima4DosImporter.Verify(ultima4Files, ultima4Module, player, ultima4Amiga))
                        PrintBlock("rules", name.ToLowerInvariant(), length, false);
                }
                return 0;
            }

            if (args is ["import-ultima3" or "verify-ultima3", var ultima3Files, var ultima3Module, ..] &&
                (args.Length == 3 || args is [_, _, _, "--amiga-disk", _]))
            {
                var amiga = args.Length == 5 ? args[4] : null;
                if (args[0] == "import-ultima3")
                {
                    Ultima3DosImporter.Import(ultima3Files, ultima3Module, amiga);
                    Console.WriteLine($"Imported retail Ultima III DOS files into '{ultima3Module}'.");
                }
                else
                {
                    foreach (var file in Ultima3DosImporter.Verify(ultima3Files, ultima3Module, amiga))
                        PrintBlock("rules", file.Name.ToLowerInvariant(), file.Length, file.ContainsOpaqueRanges);
                }
                return 0;
            }

            if (args is ["import-ultima2" or "verify-ultima2", var programMaster, var playerMaster, var galactic, var ultima2Module, ..] &&
                (args.Length == 5 || args is [_, _, _, _, _, "--pc98-program-directory", _]))
            {
                var pc98 = args.Length == 7 ? args[6] : null;
                if (args[0] == "import-ultima2")
                {
                    Ultima2DosImporter.Import(programMaster, playerMaster, galactic, ultima2Module, pc98);
                    Console.WriteLine($"Imported retail Ultima II DOS files into '{ultima2Module}'.");
                }
                else
                {
                    foreach (var block in Ultima2DosImporter.Verify(programMaster, playerMaster, galactic, ultima2Module, pc98))
                        PrintBlock(block.SourceSet, block.Id, block.Length, block.ContainsOpaqueRanges);
                }
                return 0;
            }

            if (args is not ["import" or "verify", var input, var module, ..] ||
                (args.Length != 3 && args is not [_, _, _, "--iigs-resource-fork", _, "--iigs-program", _]))
            {
                Console.Error.WriteLine("Expected an import or verify command. Run with --help for usage.");
                return 2;
            }

            var isDosFolder = Directory.Exists(input);
            var resourceFork = args.Length == 7 ? args[4] : null;
            var program = args.Length == 7 ? args[6] : null;
            if (resourceFork is not null && !isDosFolder)
                throw new InvalidDataException("The Apple IIGS presentation pack requires the Ultima I DOS rules files.");

            if (args[0] == "import")
            {
                if (isDosFolder)
                {
                    Ultima1DosImporter.Import(input, module, resourceFork, program);
                    Console.WriteLine($"Imported retail Ultima I DOS files into '{module}'.");
                }
                else
                {
                    AkalabethRetailImporter.Import(input, module);
                    Console.WriteLine($"Imported retail Akalabeth into '{module}'.");
                }
            }
            else
            {
                var blocks = isDosFolder
                    ? Ultima1DosImporter.Verify(input, module, resourceFork, program)
                        .Select(block => (block.SourceSet, block.Id, block.Length, block.ContainsOpaqueRanges))
                    : AkalabethRetailImporter.Verify(input, module)
                        .Select(block => (SourceSet: "rules", block.Id, block.Length, block.ContainsOpaqueRanges));
                foreach (var block in blocks)
                    PrintBlock(block.SourceSet, block.Id, block.Length, block.ContainsOpaqueRanges);
            }
            return 0;
        }
        catch (Exception exception) when (GameImports.IsRefusal(exception))
        {
            Console.Error.WriteLine(exception.Message);
            if (args is ["import-ultima4" or "import-ultima5" or "verify-ultima4" or "verify-ultima5", ..] && !args.Contains("--player-files") &&
                exception.Message.Contains("Player disk", StringComparison.Ordinal))
                Console.Error.WriteLine("Give the folder with the player's files with --player-files.");
            return 1;
        }
    }

    /// <summary>The player's files and the image of another edition, each at most once and in any order.</summary>
    private static bool TryReadOptions(ReadOnlySpan<string> options, string imageOption, out string? playerFiles, out string? image)
    {
        playerFiles = image = null;
        for (; !options.IsEmpty; options = options[2..])
            switch (options)
            {
                case ["--player-files", var path, ..] when playerFiles is null: playerFiles = path; break;
                case [var name, var path, ..] when name == imageOption && image is null: image = path; break;
                default: return false;
            }
        return true;
    }

    private static void PrintBlock(string source, string id, int length, bool containsOpaqueRanges)
    {
        var opaque = containsOpaqueRanges ? " (contains opaque ranges)" : "";
        Console.WriteLine($"{source}/{id}: verified {length} bytes{opaque}");
    }
}
