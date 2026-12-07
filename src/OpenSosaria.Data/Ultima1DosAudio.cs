using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

/// <summary>Named DOS speaker cues, with each half-period expressed in reference PC clocks.</summary>
public sealed record Ultima1DosAudio(int[] Allocation, int[] Rejection, int[] Trap, int[] Donation, int[] Kill)
{
    public const int ClockRate = 4_772_727;
    internal const string PackDirectory = "packs/dos-retail/";
    internal const string ResourceKey = "sound/dos/speaker-cues";
    internal const string ResourcePath = PackDirectory + "speaker-cues.json";
    private const int MaximumIntervals = 512;
    private const int MinimumCueClocks = 100;

    internal static Ultima1DosAudio? Load(string root)
    {
        using var pack = ModulePaths.Open(root, PackDirectory + "pack.json");
        return ReadJson(pack, "DOS presentation pack", manifest =>
        {
            var resources = new ModuleResources(root, ReadResourceIndex(manifest), PackDirectory);
            return resources.Contains(ResourceKey) ? resources.Read(ResourceKey, ReadCues) : null;
        });
    }

    internal Ultima1DosAudio Validate()
    {
        foreach (var pattern in new[] { Allocation, Rejection, Trap, Donation, Kill })
        {
            if (pattern.Length is < 2 or > MaximumIntervals || pattern.Any(period => period <= 0) ||
                pattern.Sum(period => (long)period) is < MinimumCueClocks or > ClockRate)
                throw new InvalidDataException("Invalid DOS speaker timing.");
        }
        return this;
    }

    private static Ultima1DosAudio ReadCues(JsonElement cues)
    {
        ValidateFields(cues, "speaker cues", "allocation", "rejection", "trap", "donation", "kill");
        return new Ultima1DosAudio(ReadPattern("allocation"), ReadPattern("rejection"), ReadPattern("trap"),
            ReadPattern("donation"), ReadPattern("kill")).Validate();

        int[] ReadPattern(string name)
        {
            var pattern = RequiredProperty(cues, name, JsonValueKind.Array);
            if (pattern.GetArrayLength() > MaximumIntervals)
                throw new InvalidDataException("Too many intervals for a DOS speaker cue.");
            return pattern.EnumerateArray().Select(ReadPeriod).ToArray();
        }

        static int ReadPeriod(JsonElement period) => period.ValueKind == JsonValueKind.Number &&
            period.TryGetInt32(out var clocks) ? clocks : throw new InvalidDataException("Invalid DOS speaker timing.");
    }
}
