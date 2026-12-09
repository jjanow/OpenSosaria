using System.Text.Json;
using System.Text.Json.Serialization;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

/// <summary>Reads the Vitesse songs: sequence, decoded MIDI Synth instruments and sound RAM (iigs-audio.md, music).</summary>
public sealed partial class Ultima1IigsPresentation
{
    internal const string MusicEncoding = "vitesse-midisynth-v2";
    internal const string TitleMusicSlot = "title-music";
    private const int MaximumSequenceLength = 64 * 1024;
    private const int WaveRamLength = 64 * 1024;
    private const int MaximumInstrumentNumber = 15;
    private const int MaximumSizeCode = 7;
    private const int MaximumLevel = 127;
    private const int MaximumRate = 31;

    private static readonly JsonSerializerOptions InstrumentOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    /// <summary>The binding slot of each song; the title keeps the slot it had before the other songs were imported.</summary>
    internal static string MusicSlot(Ultima1IigsSong song) => song switch
    {
        Ultima1IigsSong.Title => TitleMusicSlot,
        Ultima1IigsSong.Ending => "ending-music",
        Ultima1IigsSong.Outdoors => "outdoor-music",
        Ultima1IigsSong.Castles => "castle-music",
        Ultima1IigsSong.Towns => "town-music",
        Ultima1IigsSong.Dungeons => "dungeon-music",
        Ultima1IigsSong.Space => "space-music",
        Ultima1IigsSong.SpaceBattle => "space-battle-music",
        Ultima1IigsSong.Chamber => "chamber-music",
        _ => throw new ArgumentOutOfRangeException(nameof(song))
    };

    /// <summary>
    /// Reads one song, or returns null when the pack has no such song or was imported before the instruments were
    /// decoded (re-import the module to hear it).
    /// </summary>
    public Ultima1IigsMusic? ReadMusic(Ultima1IigsSong song)
    {
        var slot = MusicSlot(song);
        if (!bindings.ContainsKey(slot))
            return null;
        return resources.Read(GetBinding(slot), music =>
        {
            if (!music.TryGetProperty("encoding", out var encoding) || encoding.ValueKind != JsonValueKind.String ||
                encoding.GetString() != MusicEncoding)
                return null;
            ValidateFields(music, "Apple IIGS music", "encoding", "sequence", "waves", "instruments");
            var sequence = ReadPayload(music, "sequence", MaximumSequenceLength);
            var waves = ReadPayload(music, "waves", WaveRamLength);
            if (waves.Length != WaveRamLength)
                throw new InvalidDataException("Invalid Apple IIGS wave memory.");
            Ultima1IigsInstrument[] instruments;
            try
            {
                instruments = RequiredProperty(music, "instruments", JsonValueKind.Array)
                    .Deserialize<Ultima1IigsInstrument[]>(InstrumentOptions)!;
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException("Invalid Apple IIGS instrument.", exception);
            }
            foreach (var instrument in instruments)
                Validate(instrument);
            return new Ultima1IigsMusic(Ultima1IigsMusic.ParseSequence(sequence), waves, instruments);
        });
    }

    private static void Validate(Ultima1IigsInstrument instrument)
    {
        Check(instrument.Number is >= 0 and <= MaximumInstrumentNumber);
        foreach (var generator in new[] { instrument.First, instrument.Second })
        {
            if (generator?.Envelope is not { } e || generator.Keys is not { Count: Ultima1IigsInstrument.WavelistCount })
                throw new InvalidDataException("Invalid Apple IIGS instrument.");
            Check(new[] { e.AttackLevel, e.Decay1Level, e.Decay2Level, e.SustainLevel, e.Release1Level, e.Release2Level }
                .All(level => level is >= 0 and <= MaximumLevel));
            Check(new[] { e.AttackRate, e.Decay1Rate, e.Decay2Rate, e.Decay3Rate, e.Release1Rate, e.Release2Rate,
                e.Release3Rate }.All(rate => rate is >= 0 and <= MaximumRate));
            Check(e.DecayGain is >= 0 and <= 9 && e.VelocityGain is >= 0 and <= 10 && e.PitchBendRange is >= 0 and <= 12);
            foreach (var key in generator.Keys)
            {
                if (key?.A is not { } a || key.B is not { } b)
                    throw new InvalidDataException("Invalid Apple IIGS instrument.");
                Check(key.TopKey is >= 0 and <= 127 && key.Config is >= 0 and <= 5 && key.Channel is >= 0 and <= 7 &&
                    key.Detune is >= 0 and <= 63);
                foreach (var wave in new[] { a, b })
                {
                    Check(wave.Address is >= 0 and < WaveRamLength && wave.SizeCode is >= 0 and <= MaximumSizeCode &&
                        wave.Volume is >= 0 and <= MaximumLevel && wave.Octave is >= 0 and <= 6 &&
                        wave.Semitone is >= 0 and <= 11 && wave.Fine is >= 0 and <= 63);
                }
            }
        }

        static void Check(bool valid)
        {
            if (!valid)
                throw new InvalidDataException("Invalid Apple IIGS instrument.");
        }
    }
}
