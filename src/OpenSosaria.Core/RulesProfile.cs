namespace OpenSosaria.Core;

public sealed class RulesProfile
{
    private const string AkalabethApple2RetailId = "akalabeth-apple2-retail";

    private static readonly RulesProfile AkalabethApple2Retail = new(
        AkalabethApple2RetailId,
        "akalabeth",
        "string-table/base/startup",
        "rule-table/base/character-creation");

    private RulesProfile(string id, string game, params string[] requiredResources)
    {
        Id = id;
        Game = game;
        RequiredResources = Array.AsReadOnly(requiredResources);
    }

    public string Id { get; }
    public string Game { get; }
    public IReadOnlyList<string> RequiredResources { get; }

    /// <summary>Starts retail character creation with the session's current RNG.</summary>
    public AkalabethCharacterCreation CreateCharacterCreation(ApplesoftRandom random) =>
        CreateCharacterCreation(random, AkalabethCreationRules.Retail);

    public AkalabethCharacterCreation CreateCharacterCreation(ApplesoftRandom random, AkalabethCreationRules rules) =>
        new(random, rules);

    public AkalabethOpeningShop CreateOpeningShop(AkalabethCharacterCreation creation, IEnumerable<AkalabethShopOffer> offers) =>
        new(creation, offers);

    public static RulesProfile Resolve(string id, string game)
    {
        var profile = id switch
        {
            AkalabethApple2RetailId => AkalabethApple2Retail,
            _ => throw new InvalidDataException($"Unknown rules profile '{id}'.")
        };

        if (profile.Game != game)
        {
            throw new InvalidDataException(
                $"Rules profile '{id}' belongs to game '{profile.Game}', but the module declares '{game}'.");
        }

        return profile;
    }
}
