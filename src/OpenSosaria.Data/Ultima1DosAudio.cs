using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

/// <summary>The ten routines of the DOS sound library, numbered by the argument the programs pass.</summary>
public enum Ultima1DosSpeakerCue
{
    /// <summary>A low buzz: blocked moves and space collisions.</summary>
    Bump,
    /// <summary>A short tone: refused commands and blocked steps in settlements.</summary>
    Refusal,
    /// <summary>A long rising-delay sweep: damage dealt or taken, and death.</summary>
    Hit,
    /// <summary>The longest rising-delay sweep: a creature attacks.</summary>
    Attacked,
    /// <summary>A short rising-delay sweep: a step.</summary>
    Step,
    /// <summary>A long pulse-pair buzz: successful magic, rewards and resurrection.</summary>
    Magic,
    /// <summary>A falling-delay sweep: failed magic and no effect.</summary>
    Fizzle,
    /// <summary>A short pulse-pair buzz: weapon attacks and the surface Magic Missile.</summary>
    Swing,
    /// <summary>A falling-pitch sweep: cannons, lasers and alien fire.</summary>
    Gunfire,
    /// <summary>A click drawn with each space view frame.</summary>
    Frame
}

/// <summary>DOS speaker cues, with each half-period expressed in reference PC clocks.</summary>
public sealed record Ultima1DosAudio(int[][] Cues)
{
    public const int ClockRate = 4_772_727;
    public const int CueCount = 10;
    internal const string PackDirectory = "packs/dos-retail/";
    internal const string ResourceKey = "sound/dos/speaker-cues";
    internal const string ResourcePath = PackDirectory + "speaker-cues.json";
    private const int MaximumIntervals = 4096;
    private const int MinimumCueClocks = 100;
    private const int MaximumCueClocks = 4 * ClockRate;

    public int[] this[Ultima1DosSpeakerCue cue] => Cues[(int)cue];

    internal static Ultima1DosAudio? Load(string root)
    {
        using var pack = ModulePaths.Open(root, PackDirectory + "pack.json");
        return ReadJson(pack, "DOS presentation pack", manifest =>
        {
            var resources = new ModuleResources(root, ReadResourceIndex(manifest), PackDirectory);
            return resources.Contains(ResourceKey) ? resources.Read(ResourceKey, ReadCues) : null;
        });
    }

    public Ultima1DosAudio Validate()
    {
        if (Cues.Length != CueCount)
            throw new InvalidDataException("Expected ten DOS speaker cues.");
        foreach (var pattern in Cues)
        {
            if (pattern.Length is < 2 or > MaximumIntervals || pattern.Any(period => period <= 0) ||
                pattern.Sum(period => (long)period) is < MinimumCueClocks or > MaximumCueClocks)
                throw new InvalidDataException("Invalid DOS speaker timing.");
        }
        return this;
    }

    public bool SameTiming(Ultima1DosAudio other) =>
        Cues.Length == other.Cues.Length && Cues.Zip(other.Cues).All(pair => pair.First.SequenceEqual(pair.Second));

    private static Ultima1DosAudio? ReadCues(JsonElement document)
    {
        // Importer 1.3.0 stored five named cues bound to the wrong routines; those modules play no
        // DOS speaker cues until they are imported again.
        if (document.ValueKind == JsonValueKind.Object && !document.TryGetProperty("cues", out _))
            return null;
        ValidateFields(document, "speaker cues", "cues");
        var cues = RequiredProperty(document, "cues", JsonValueKind.Array);
        if (cues.GetArrayLength() != CueCount)
            throw new InvalidDataException("Expected ten DOS speaker cues.");
        return new Ultima1DosAudio(cues.EnumerateArray().Select(ReadPattern).ToArray()).Validate();

        static int[] ReadPattern(JsonElement pattern)
        {
            if (pattern.ValueKind != JsonValueKind.Array || pattern.GetArrayLength() > MaximumIntervals)
                throw new InvalidDataException("Invalid DOS speaker cue.");
            return pattern.EnumerateArray().Select(ReadPeriod).ToArray();
        }

        static int ReadPeriod(JsonElement period) => period.ValueKind == JsonValueKind.Number &&
            period.TryGetInt32(out var clocks) ? clocks : throw new InvalidDataException("Invalid DOS speaker timing.");
    }
}
