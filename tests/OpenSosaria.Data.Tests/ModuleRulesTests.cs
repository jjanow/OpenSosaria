using System.Text.Json;

namespace OpenSosaria.Data.Tests;

public sealed class ModuleRulesTests
{
    private const string RetailProfile = "akalabeth-apple2-retail";
    private const string StartupText = "string-table/base/startup";
    private const string CharacterCreation = "rule-table/base/character-creation";

    [Fact]
    public void SelectsRetailProfileFromTheManifestEvenWithAnotherPresentationPack()
    {
        using var manifest = Manifest(RetailProfile, "akalabeth", StartupText, CharacterCreation);

        var profile = ModuleRules.Read(manifest);

        Assert.Equal(RetailProfile, profile.Id);
        Assert.Equal("akalabeth", profile.Game);
        Assert.Equal([StartupText, CharacterCreation], profile.RequiredResources);
    }

    [Fact]
    public void SelectsUltima1DosProfileFromAnExistingImportManifest()
    {
        const string profileId = "ultima1-dos-retail";
        string[] maps = ["rule-table/base/overworld-map", "rule-table/base/settlement-layouts"];
        using var manifest = Manifest(profileId, "ultima1", maps);

        var profile = ModuleRules.Read(manifest);

        Assert.Equal(profileId, profile.Id);
        Assert.Equal("ultima1", profile.Game);
        Assert.Equal(maps, profile.RequiredResources);
    }

    [Theory]
    [InlineData("akalabeth-dos", "akalabeth", "Unknown rules profile 'akalabeth-dos'")]
    [InlineData("Akalabeth-apple2-retail", "akalabeth", "Unknown rules profile 'Akalabeth-apple2-retail'")]
    [InlineData(RetailProfile, "ultima1", "module declares 'ultima1'")]
    public void RejectsUnknownOrMismatchedProfile(string profile, string game, string diagnostic)
    {
        using var manifest = Manifest(profile, game, StartupText, CharacterCreation);

        Assert.Contains(diagnostic, Assert.Throws<InvalidDataException>(() => ModuleRules.Read(manifest)).Message);
    }

    [Theory]
    [InlineData(StartupText, CharacterCreation)]
    [InlineData(CharacterCreation, StartupText)]
    public void ReportsTheMissingResourceKey(string present, string missing)
    {
        using var manifest = Manifest(RetailProfile, "akalabeth", present);

        var error = Assert.Throws<InvalidDataException>(() => ModuleRules.Read(manifest));

        Assert.Contains(RetailProfile, error.Message);
        Assert.Contains(missing, error.Message);
    }

    [Fact]
    public void RejectsDuplicateResourceKeys()
    {
        using var manifest = Manifest(RetailProfile, "akalabeth", StartupText, CharacterCreation, StartupText);

        var error = Assert.Throws<InvalidDataException>(() => ModuleRules.Read(manifest));

        Assert.Contains($"Duplicate resource key '{StartupText}'", error.Message);
    }

    [Theory]
    [InlineData("{\"formatVersion\":2}", "Unsupported module formatVersion '2'")]
    [InlineData("{\"formatVersion\":1.0}", "Unsupported module formatVersion '1.0'")]
    [InlineData("{\"formatVersion\":1,\"formatVersion\":1}", "Invalid module JSON")]
    [InlineData("""{"\uD800":0,"formatVersion":1}""", "Invalid module JSON")]
    [InlineData("""{"formatVersion":1,"rulesProfile":"\uD800","game":"akalabeth","resources":[]}""", "Invalid module JSON")]
    public void RejectsInvalidManifestInput(string json, string diagnostic)
    {
        using var manifest = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));

        Assert.Contains(diagnostic, Assert.Throws<InvalidDataException>(() => ModuleRules.Read(manifest)).Message);
    }

    [Fact]
    public void RejectsInvalidUtf8InTheProfileId()
    {
        using var manifest = new MemoryStream(
        [
            .. "{\"formatVersion\":1,\"rulesProfile\":\""u8,
            0xff,
            .. "\",\"game\":\"akalabeth\",\"resources\":[]}"u8
        ]);

        Assert.Contains("Invalid module JSON", Assert.Throws<InvalidDataException>(() => ModuleRules.Read(manifest)).Message);
    }

    private static MemoryStream Manifest(string profile, string game, params string[] keys) =>
        new(JsonSerializer.SerializeToUtf8Bytes(new
        {
            formatVersion = 1,
            id = "test-module",
            game,
            rulesProfile = profile,
            defaultLocale = "en",
            resources = keys.Select((key, index) => new { key, path = $"data/{index}.json" }),
            defaultPresentationPack = "alternate",
            presentationPacks = new[] { new { id = "alternate", path = "packs/alternate/pack.json" } },
            sourceSets = Array.Empty<object>()
        }));
}
