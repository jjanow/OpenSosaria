namespace OpenSosaria.Data;

public enum Ultima2Pc98MusicEventKind { Note, Rest, Voice, ControlE2, ControlFA }

/// <summary>A decoded score event. E2 encodes carrier level and gate; FA encodes tempo.</summary>
public sealed record Ultima2Pc98MusicEvent(Ultima2Pc98MusicEventKind Kind, byte Value, byte Duration);

public sealed record Ultima2Pc98Song(int Id, Ultima2Pc98MusicEvent[][] Tracks);

/// <summary>Player-supplied score events with the repeats expanded, and the sound BIOS instrument data.</summary>
public sealed record Ultima2Pc98Music(byte[][] Instruments, Ultima2Pc98Song[] Songs)
{
    internal void Validate()
    {
        if (Instruments.Length != 16 || Instruments.Any(voice => voice is null || voice.Length != 64) ||
            Songs.Length != 10 || Songs.Any(song => song is null || song.Tracks.Length != 6) ||
            !Songs.Select(song => song.Id).SequenceEqual(Enumerable.Range(1, Songs.Length)))
            throw new InvalidDataException("Invalid PC-9801 music resource.");
        foreach (var song in Songs)
        {
            foreach (var track in song.Tracks)
                if (track is null || track.Any(item => item is null || !Valid(item)))
                    throw new InvalidDataException("Invalid PC-9801 music event.");
            var lengths = song.Tracks.Where(track => track.Length != 0)
                .Select(track => track.Sum(item => (long)item.Duration)).Distinct().ToArray();
            if (lengths.Length != 1)
                throw new InvalidDataException("PC-9801 music tracks have different durations.");
        }
    }

    private static bool Valid(Ultima2Pc98MusicEvent item) => item.Kind switch
    {
        Ultima2Pc98MusicEventKind.Note => item.Value < 128 && item.Duration > 0,
        Ultima2Pc98MusicEventKind.Rest => item.Value == 0 && item.Duration > 0,
        Ultima2Pc98MusicEventKind.Voice => item.Value < 16 && item.Duration == 0,
        Ultima2Pc98MusicEventKind.ControlE2 or Ultima2Pc98MusicEventKind.ControlFA => item.Duration == 0,
        _ => false
    };
}
