namespace OpenSosaria.Importer.Cli;

internal static class Program
{
    public static int Main(string[] args)
    {
        if (args is ["--help"] or ["-h"])
        {
            Console.WriteLine("OpenSosaria importer");
            Console.WriteLine("Usage: OpenSosaria.Importer.Cli --help");
            Console.WriteLine("Game import is not implemented yet.");
            return 0;
        }

        Console.Error.WriteLine("Game import is not implemented yet. Run with --help for usage.");
        return 2;
    }
}
