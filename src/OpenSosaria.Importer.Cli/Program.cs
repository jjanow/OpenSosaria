using System.Text.Json;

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
            return 0;
        }

        if (args is not ["import" or "verify", var input, var module])
        {
            Console.Error.WriteLine("Expected an import or verify command. Run with --help for usage.");
            return 2;
        }

        try
        {
            if (args[0] == "import")
            {
                AkalabethRetailImporter.Import(input, module);
                Console.WriteLine($"Imported retail Akalabeth into '{module}'.");
            }
            else
            {
                foreach (var block in AkalabethRetailImporter.Verify(input, module))
                {
                    var opaque = block.ContainsOpaqueRanges ? " (contains opaque ranges)" : "";
                    Console.WriteLine($"rules/{block.Id}: verified {block.Length} bytes{opaque}");
                }
            }
            return 0;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException
            or JsonException or ArgumentException or InvalidOperationException or KeyNotFoundException or FormatException
            or OverflowException)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }
}
