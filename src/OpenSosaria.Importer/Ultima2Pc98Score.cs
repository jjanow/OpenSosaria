using System.Buffers.Binary;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima2Pc98MusicEventKind;

namespace OpenSosaria.Importer;

internal static class Ultima2Pc98Score
{
    private const int SongSlots = 20;
    private const int SongCount = 10;
    private const int TrackCount = 6;
    private const int InstrumentCount = 16;
    private const int InstrumentBytes = 64;
    private const int MaximumExpandedTrackEvents = 65_536;
    private const byte RestCode = 0x80;
    private const byte VoiceCode = 0xE0;
    private const byte ControlE2Code = 0xE2;
    private const byte ControlFACode = 0xFA;
    private const byte RepeatEnd = 0xFB;
    private const byte RepeatStart = 0xFC;
    private const byte TrackEnd = 0xFE;

    internal static Ultima2Pc98Music Decode(ReadOnlySpan<byte> score, ReadOnlySpan<byte> voice)
    {
        if (voice.Length != InstrumentCount * InstrumentBytes || score.Length < SongSlots * 2)
            throw new InvalidDataException("Invalid PC-9801 score or instrument file length.");
        var instruments = new byte[InstrumentCount][];
        for (var index = 0; index < instruments.Length; index++)
            instruments[index] = voice.Slice(index * InstrumentBytes, InstrumentBytes).ToArray();
        var offsets = new int[SongCount + 1];
        for (var index = 0; index < SongSlots; index++)
        {
            var offset = BinaryPrimitives.ReadUInt16LittleEndian(score[(index * 2)..]);
            if (index < SongCount)
                offsets[index] = offset;
            else if (offset != 0)
                throw new InvalidDataException("Unexpected additional PC-9801 song.");
        }
        offsets[^1] = score.Length;
        if (offsets[0] != SongSlots * 2)
            throw new InvalidDataException("Invalid PC-9801 song directory.");
        var songs = new Ultima2Pc98Song[SongCount];
        for (var index = 0; index < songs.Length; index++)
        {
            var length = offsets[index + 1] - offsets[index];
            if (length < TrackCount * 2 || offsets[index + 1] > score.Length)
                throw new InvalidDataException("Invalid PC-9801 song offset.");
            songs[index] = new(index + 1, DecodeSong(score.Slice(offsets[index], length), index == songs.Length - 1));
        }
        var music = new Ultima2Pc98Music(instruments, songs);
        music.Validate();
        return music;
    }

    private static Ultima2Pc98MusicEvent[][] DecodeSong(ReadOnlySpan<byte> song, bool finalSong)
    {
        var offsets = new int[TrackCount + 1];
        for (var index = 0; index < TrackCount; index++)
            offsets[index] = BinaryPrimitives.ReadUInt16LittleEndian(song[(index * 2)..]);
        offsets[^1] = song.Length;
        if (offsets[0] != TrackCount * 2)
            throw new InvalidDataException("Invalid PC-9801 track directory.");
        var tracks = new Ultima2Pc98MusicEvent[TrackCount][];
        for (var index = 0; index < tracks.Length; index++)
        {
            var length = offsets[index + 1] - offsets[index];
            if (length < 1 || offsets[index + 1] > song.Length)
                throw new InvalidDataException("Invalid PC-9801 track offset.");
            tracks[index] = DecodeTrack(song.Slice(offsets[index], length), finalSong && index == tracks.Length - 1);
        }
        return tracks;
    }

    internal static Ultima2Pc98MusicEvent[] DecodeTrack(ReadOnlySpan<byte> track, bool trailingZero = false)
    {
        var events = new List<Ultima2Pc98MusicEvent>();
        var repeats = new Stack<int>();
        var position = 0;
        while (position < track.Length)
        {
            var code = ReadByte(track, ref position);
            if (code <= RestCode)
            {
                var duration = ReadByte(track, ref position);
                if (duration == 0)
                    throw new InvalidDataException("Invalid PC-9801 note duration.");
                events.Add(code == RestCode ? new(Rest, 0, duration) : new(Note, code, duration));
            }
            else if (code is VoiceCode or ControlE2Code or ControlFACode)
            {
                var value = ReadByte(track, ref position);
                if (code == VoiceCode && value >= InstrumentCount)
                    throw new InvalidDataException("Invalid PC-9801 instrument number.");
                events.Add(new(code switch { VoiceCode => Voice, ControlE2Code => ControlE2, _ => ControlFA }, value, 0));
            }
            else if (code == RepeatStart)
                repeats.Push(events.Count);
            else if (code == RepeatEnd)
            {
                var count = ReadByte(track, ref position);
                var counter = ReadByte(track, ref position);
                if (count == 0 || counter != 0 || !repeats.TryPop(out var start))
                    throw new InvalidDataException("Invalid PC-9801 score repeat.");
                var length = events.Count - start;
                if (events.Count + (long)length * (count - 1) > MaximumExpandedTrackEvents)
                    throw new InvalidDataException("PC-9801 score repeat is too large.");
                var repeated = events.GetRange(start, length);
                for (var repeat = 1; repeat < count; repeat++)
                    events.AddRange(repeated);
            }
            else if (code == TrackEnd)
            {
                if (repeats.Count != 0 || position != track.Length &&
                    !(trailingZero && position == track.Length - 1 && track[position] == 0))
                    throw new InvalidDataException("Unexpected data at the end of a PC-9801 track.");
                return events.ToArray();
            }
            else
                throw new InvalidDataException($"Unknown PC-9801 score event {code:X2}.");
            if (events.Count > MaximumExpandedTrackEvents)
                throw new InvalidDataException("PC-9801 score track is too large.");
        }
        throw new InvalidDataException("Missing PC-9801 track terminator.");
    }

    private static byte ReadByte(ReadOnlySpan<byte> track, ref int position)
    {
        if (position >= track.Length)
            throw new InvalidDataException("Truncated PC-9801 score event.");
        return track[position++];
    }
}
