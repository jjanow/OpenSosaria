namespace OpenSosaria.Core;

/// <summary>Identifies a game's rule set and the module resources it requires.</summary>
public sealed class RulesProfile
{
    private const string AkalabethApple2RetailId = "akalabeth-apple2-retail";
    internal const string Ultima1DosRetailId = "ultima1-dos-retail";
    internal const string Ultima2DosRetailId = "ultima2-dos-retail";
    internal const string Ultima3DosRetailId = "ultima3-dos-retail";
    internal const string Ultima4DosRetailId = "ultima4-dos-retail";
    internal const string Ultima5DosRetailId = "ultima5-dos-retail";

    private static readonly RulesProfile[] Known =
    [
        new(AkalabethApple2RetailId, "akalabeth", "string-table/base/startup", "rule-table/base/character-creation"),
        new(Ultima1DosRetailId, "ultima1", "rule-table/base/overworld-map", "rule-table/base/settlement-layouts"),
        new(Ultima2DosRetailId, "ultima2", "map/player-master/20", "actor-table/player-master/20", "save/base/player"),
        new(Ultima3DosRetailId, "ultima3", "map/base/sosaria", "save/base/party", "save/base/roster"),
        new(Ultima4DosRetailId, "ultima4", "map/base/world", "save/base/party", "save/base/new-party"),
        new(Ultima5DosRetailId, "ultima5", "file/base/brit-dat", "file/base/init-gam", "string-table/base/ultima")
    ];

    private RulesProfile(string id, string game, params string[] requiredResources)
    {
        Id = id;
        Game = game;
        RequiredResources = Array.AsReadOnly(requiredResources);
    }

    public string Id { get; }
    public string Game { get; }
    public IReadOnlyList<string> RequiredResources { get; }

    /// <summary>Finds the profile a module names and checks that it belongs to the module's game.</summary>
    public static RulesProfile Resolve(string id, string game)
    {
        var profile = Array.Find(Known, known => known.Id == id) ??
            throw new InvalidDataException($"Unknown rules profile '{id}'.");

        if (profile.Game != game)
        {
            throw new InvalidDataException(
                $"Rules profile '{id}' belongs to game '{profile.Game}', but the module declares '{game}'.");
        }

        return profile;
    }
}
