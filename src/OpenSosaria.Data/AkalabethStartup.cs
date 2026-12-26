using System.Collections.ObjectModel;
using System.Text.Json;
using OpenSosaria.Core;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

/// <summary>The indexed rules and text used to start an Akalabeth session.</summary>
public sealed class AkalabethStartup
{
    private const string StartupTable = "string-table/base/startup";
    private const string CharacterTable = "rule-table/base/character-creation";
    private const string ShopTextTable = "string-table/base/shop";
    private const string ShopRuleTable = "rule-table/base/opening-shop";
    private const string CreatureTable = "string-table/base/creatures";
    private const string CommandTable = "string-table/base/commands";
    private const int SlotCount = 6;

    private AkalabethStartup(RulesProfile profile, ModuleResources resources, ModuleStrings strings)
    {
        Profile = profile;
        StartupText = strings.ReadTable(StartupTable);
        foreach (var entry in new[] { "lucky-number", "difficulty", "accept-roll", "choose-class" })
        {
            if (!StartupText.ContainsKey(entry))
                throw new InvalidDataException($"String table '{StartupTable}' is missing entry '{entry}'.");
        }

        (CreationRules, AttributeLabels) = resources.Read(CharacterTable, table => ReadCreation(table, strings));
        ShopText = strings.ReadTable(ShopTextTable);
        ShopOffers = resources.Read(ShopRuleTable, ReadShop);
        var itemNames = new Dictionary<string, IReadOnlyList<ModuleTextToken>>(StringComparer.Ordinal);
        foreach (var offer in ShopOffers)
        {
            itemNames.Add(offer.ItemKey, resources.Read(offer.ItemKey, item =>
            {
                var name = RequiredProperty(item, "name", JsonValueKind.Object);
                ValidateFields(item, "item", "name");
                return strings.Resolve(name);
            }));
        }
        ItemNames = new ReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>>(itemNames);
        CreatureNames = resources.Contains(CreatureTable)
            ? strings.ReadTable(CreatureTable)
            : ReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>>.Empty;
        CommandText = resources.Contains(CommandTable)
            ? strings.ReadTable(CommandTable)
            : ReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>>.Empty;
        CombatText = ReadOptionalTable("combat");
        CastleText = ReadOptionalTable("castle");
        MemorialText = ReadOptionalTable("memorial");

        IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> ReadOptionalTable(string id)
        {
            var key = $"string-table/base/{id}";
            return resources.Contains(key) ? strings.ReadTable(key) :
                ReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>>.Empty;
        }
    }

    public RulesProfile Profile { get; }
    public AkalabethCreationRules CreationRules { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> StartupText { get; }
    public IReadOnlyList<IReadOnlyList<ModuleTextToken>> AttributeLabels { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> ShopText { get; }
    public IReadOnlyList<AkalabethShopOffer> ShopOffers { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> ItemNames { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> CreatureNames { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> CommandText { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> CombatText { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> CastleText { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<ModuleTextToken>> MemorialText { get; }
    public string FoodItemKey => ShopOffers[0].ItemKey;

    public static AkalabethStartup Load(string directory, string? locale = null)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        using var stream = ModulePaths.Open(root, "module.json");
        return ReadJson(stream, "module", manifest =>
        {
            var profile = ReadProfile(manifest, out var index);
            if (profile.Game != "akalabeth")
                throw new InvalidDataException($"Profile '{profile.Id}' does not support Akalabeth startup.");
            var resources = new ModuleResources(root, index);
            var defaultLocale = ModuleStrings.ValidateLocale(ReadString(manifest, "defaultLocale"));
            var strings = new ModuleStrings(resources, defaultLocale, ModuleStrings.ValidateLocale(locale ?? defaultLocale));
            return new AkalabethStartup(profile, resources, strings);
        });
    }

    public AkalabethStartupSession StartSession(ApplesoftRandom? random = null, AkalabethOptions options = default) =>
        new(this, random ?? new ApplesoftRandom(), options);

    /// <summary>Goes on with a saved game.</summary>
    /// <exception cref="InvalidDataException">The saved game is damaged or belongs to another module.</exception>
    public AkalabethStartupSession Resume(AkalabethSave save)
    {
        AkalabethCharacterCreation creation;
        try
        {
            creation = AkalabethCharacterCreation.Restore(save, CreationRules);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw new InvalidDataException("The saved game is damaged.", exception);
        }
        return new(this, creation, AkalabethSurface.Restore(save, creation, ShopOffers, FoodItemKey));
    }

    private static (AkalabethCreationRules, IReadOnlyList<IReadOnlyList<ModuleTextToken>>) ReadCreation(
        JsonElement table, ModuleStrings strings)
    {
        var difficulty = RequiredProperty(table, "difficulty", JsonValueKind.Object);
        var roll = RequiredProperty(table, "roll", JsonValueKind.Object);
        var rules = new AkalabethCreationRules(ReadInteger(difficulty, "min"), ReadInteger(difficulty, "max"),
            ReadInteger(roll, "scale"), ReadInteger(roll, "offset"));
        ValidateFields(table, "character creation", "attributeLabels", "difficulty", "roll");
        ValidateFields(difficulty, "difficulty", "min", "max");
        ValidateFields(roll, "roll", "scale", "offset");

        var attributes = RequiredProperty(table, "attributeLabels", JsonValueKind.Array);
        if (attributes.GetArrayLength() != SlotCount)
            throw new InvalidDataException($"Akalabeth character creation requires {SlotCount} attribute labels.");
        return (rules, Array.AsReadOnly(attributes.EnumerateArray().Select(strings.Resolve).ToArray()));
    }

    private static IReadOnlyList<AkalabethShopOffer> ReadShop(JsonElement table)
    {
        var offers = ReadOffers(table);
        if (offers.Count != SlotCount)
            throw new InvalidDataException($"The Akalabeth module requires {SlotCount} ordered shop offers.");
        var items = new HashSet<string>(StringComparer.Ordinal);
        foreach (var offer in offers)
        {
            if (!items.Add(offer.ItemKey))
                throw new InvalidDataException($"Duplicate shop offer for '{offer.ItemKey}'.");
        }

        // Early retail imports omitted the two class gates.
        foreach (var weapon in new[] { AkalabethWeapon.Rapier, AkalabethWeapon.Bow })
        {
            var slot = (int)weapon;
            if (offers[slot].RequiredClass is null)
                offers[slot] = offers[slot] with { RequiredClass = AkalabethClass.Fighter };
        }
        return offers.AsReadOnly();
    }

    private static int ReadInteger(JsonElement element, string property) =>
        RequiredProperty(element, property, JsonValueKind.Number).TryGetInt32(out var value)
            ? value : throw new InvalidDataException($"Module property '{property}' must be a 32-bit integer.");
}

/// <summary>Character creation, shopping and surface play for one loaded module session.</summary>
public sealed class AkalabethStartupSession
{
    private AkalabethOpeningShop? shop;
    private AkalabethSurface? surface;

    internal AkalabethStartupSession(AkalabethStartup startup, ApplesoftRandom random, AkalabethOptions options)
    {
        Startup = startup;
        Creation = new AkalabethCharacterCreation(random, startup.CreationRules, options);
    }

    internal AkalabethStartupSession(AkalabethStartup startup, AkalabethCharacterCreation creation, AkalabethSurface surface) =>
        (Startup, Creation, this.surface) = (startup, creation, surface);

    public AkalabethStartup Startup { get; }
    public AkalabethCharacterCreation Creation { get; private set; }

    public AkalabethOpeningShop OpenShop() => shop ??= new AkalabethOpeningShop(Creation, Startup.ShopOffers);

    public AkalabethSurface StartSurface() => surface ??= OpenShop().StartSurface(Startup.FoodItemKey);

    public void Restart()
    {
        if (surface is null)
            throw new InvalidOperationException("The surface session has not started.");

        Creation = surface.Restart();
        surface = null;
        shop = null;
    }
}
