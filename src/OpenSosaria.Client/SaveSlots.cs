using System.Text.Json;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>What a folder of saved games holds.</summary>
/// <param name="SavedAt">When the game in it was saved, in local time.</param>
/// <param name="Names">Whose it is, as far as the file says.</param>
internal sealed record SavedGame(DateTime SavedAt, IReadOnlyList<string> Names);

/// <summary>Looks into folders of saved games. Only a game's own saved game counts, not the other files it writes while it is played.</summary>
internal static class SaveSlots
{
    internal const string AkalabethFile = "AKALABETH.json", Ultima2File = "PLAYER.U2.json";
    private const string Ultima3Party = "PARTY.ULT", Ultima4Party = "PARTY.SAV", Ultima5Game = "SAVED.GAM";

    /// <summary>The saved game in a folder, or null when there is none.</summary>
    internal static SavedGame? In(string game, string folder)
    {
        if (!Directory.Exists(folder))
            return null;
        try
        {
            var found = Directory.EnumerateFiles(folder).Where(path => IsSavedGame(game, Path.GetFileName(path))).Order(StringComparer.OrdinalIgnoreCase).ToArray();
            return found.Length == 0 ? null : new(found.Max(File.GetLastWriteTime), [.. found.SelectMany(path => Names(game, path)).Where(name => name.Length > 0)]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Whether nothing at all is in a folder, not even files that no game knows.</summary>
    internal static bool IsFree(string folder) => !Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any();

    private static bool IsSavedGame(string game, string name) => game switch
    {
        GameCatalog.Akalabeth => Is(name, AkalabethFile),
        GameCatalog.Ultima1 => name.Length == "PLAYER1.U1".Length && name.StartsWith("PLAYER", StringComparison.OrdinalIgnoreCase) && name[6] is >= '1' and <= '4' &&
            name.EndsWith(".U1", StringComparison.OrdinalIgnoreCase),
        GameCatalog.Ultima2 => Is(name, Ultima2File),
        GameCatalog.Ultima3 => Is(name, Ultima3Party),
        GameCatalog.Ultima4 => Is(name, Ultima4Party),
        GameCatalog.Ultima5 => Is(name, Ultima5Game),
        _ => false
    };

    private static bool Is(string name, string file) => name.Equals(file, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> Names(string game, string path)
    {
        try
        {
            var bytes = File.ReadAllBytes(path);
            switch (game)
            {
                case GameCatalog.Akalabeth: return [JsonSerializer.Deserialize<AkalabethSave>(bytes)?.Name ?? ""];
                case GameCatalog.Ultima1: return [Ultima1DosSave.ReadRosterName(new MemoryStream(bytes)) ?? ""];
                case GameCatalog.Ultima2: return [Ultima2DosCampaignSave.Read(new MemoryStream(bytes)).Player.Name];
                case GameCatalog.Ultima3:
                    return [.. new Ultima3Party(bytes).Members.Select(member => member.Name)];
                case GameCatalog.Ultima4: return [new Ultima4Party(bytes).Members[0].Name];
                default:
                    var state = new Ultima5State();
                    bytes.AsSpan(0, Ultima5State.SaveLength).CopyTo(state.Save);
                    return [state.Character(0).Name];
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or JsonException or
            InvalidOperationException)
        {
            // A file that cannot be read is there all the same, without a name.
            return [];
        }
    }
}
