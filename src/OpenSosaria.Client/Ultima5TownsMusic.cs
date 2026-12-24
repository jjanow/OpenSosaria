using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// Plays the FM Towns songs as the Euphony driver does: a quarter note has 96 steps, which the FM chip's timer counts. All times are in
/// samples of that chip. See docs/re/ultima5/fmtowns-audio.md, songs.
/// </summary>
/// <param name="write">Takes the FM chip's bank, register and value.</param>
internal sealed class Ultima5TownsMusic
{
    // Kinds of events. The upper four bits tell those below F0, and what is below 90 is passed over.
    private const byte NoteOn = 0x90, Instrument = 0xC0, System = 0xF0, NextMeasure = 0xF2, Tempo = 0xF8, End = 0xFE;
    // Places in an event of six bytes.
    private const int TrackAt = 1, StepAt = 2, NoteAt = 4, VelocityAt = 5;
    private const int LongestQueue = 64, StepsInWhole = 384;
    /// <summary>The tempo that the program sets before the first song.</summary>
    private const int FirstTempo = 120, FirstVolume = 100;
    /// <summary>A volume goes down by one so often, with waits that the program counts: before another song and where a song only ends.</summary>
    private const int FadeSteps = 128;
    internal const double ShortFadeStep = 0.0046, LongFadeStep = 0.0073;

    private const double SamplesPerSecond = (double)Ym2612.ClockRate / Ym2612.ClocksPerSample;

    /// <summary>A place in the driver's queue of notes, free when it has no steps left.</summary>
    private record struct Sounding(int Voice, int Note, int Steps);

    private readonly Ultima5TownsAudio audio;
    private readonly Ultima5TownsVoices voices;
    private readonly Sounding[] sounding = new Sounding[LongestQueue];
    private readonly int[] notes = new int[Ultima5TownsAudio.Voices], volumes = new int[Ultima5TownsAudio.Voices];
    private Ultima5TownsSong? song;
    private int at, measure, eventMeasure, step, measureLength;
    private int period, parts, partsDone, untilStep;
    private int fadesLeft, fadeStep, untilFade, untilKeyUp, next = NoSong;

    internal const int NoSong = -1;

    internal Ultima5TownsMusic(Ultima5TownsAudio audio, Action<int, int, byte> write)
    {
        this.audio = audio;
        voices = new(audio, write);
        SetTempo(FirstTempo);
        untilStep = period;
        for (var voice = 0; voice < Ultima5TownsAudio.Voices; voice++)
        {
            voices.SetInstrument(voice, voice);
            SetVolume(voice, FirstVolume);
        }
    }

    /// <summary>The song that plays or fades, or <see cref="NoSong"/>.</summary>
    internal int Playing { get; private set; } = NoSong;

    /// <summary>Fades what plays and starts a song from its beginning, also the one that plays.</summary>
    internal void Play(int number)
    {
        if (song is null)
        {
            Begin(number);
            return;
        }
        next = number;
        StartFade(ShortFadeStep);
    }

    /// <summary>Fades what plays into silence.</summary>
    internal void FadeOut()
    {
        next = NoSong;
        if (song is not null)
            StartFade(LongFadeStep);
    }

    /// <summary>Ends the song at once.</summary>
    internal void Stop()
    {
        next = NoSong;
        fadesLeft = 0;
        Finish();
    }

    /// <summary>Plays a single note on the first voice, whose key is held for a time.</summary>
    internal void PlayNote(int instrument, int note, int velocity, double seconds)
    {
        // The program waits until the song has faded. Here it ends for the note.
        if (song is not null)
            Stop();
        voices.SetInstrument(0, instrument);
        SetVolume(0, FirstVolume);
        voices.KeyOff(0);
        voices.KeyOn(0, note, velocity);
        untilKeyUp = (int)(seconds * SamplesPerSecond);
    }

    /// <summary>One sample of the chip passes.</summary>
    internal void Clock()
    {
        if (fadesLeft > 0 && --untilFade == 0)
            Fade();
        if (untilKeyUp > 0 && --untilKeyUp == 0)
            voices.KeyOff(0);
        if (--untilStep > 0)
            return;
        untilStep = period;
        partsDone += parts;
        const int partsInStep = 16;
        for (; partsDone >= partsInStep; partsDone -= partsInStep)
            if (song is not null)
                PlayStep(song);
    }

    private void StartFade(double seconds)
    {
        if (fadesLeft > 0)
            return;
        fadesLeft = FadeSteps;
        untilFade = fadeStep = (int)(seconds * SamplesPerSecond);
    }

    private void Fade()
    {
        untilFade = fadeStep;
        for (var voice = 0; voice < volumes.Length; voice++)
            if (volumes[voice] > 0)
                SetVolume(voice, volumes[voice] - 1);
        if (--fadesLeft > 0)
            return;
        Finish();
        if (next != NoSong)
            Begin(next);
        next = NoSong;
    }

    private void Finish()
    {
        song = null;
        Playing = NoSong;
        Array.Clear(sounding);
        Array.Clear(notes);
        for (var voice = 0; voice < Ultima5TownsAudio.Voices; voice++)
            voices.Cut(voice);
    }

    private void Begin(int number)
    {
        if (untilKeyUp > 0)
            voices.KeyOff(0);
        untilKeyUp = 0;
        song = audio.Songs[Playing = number];
        for (var voice = 0; voice < Ultima5TownsAudio.Voices; voice++)
            SetVolume(voice, song.Volumes[voice]);
        SetTempo(song.Tempo);
        ReturnToStart(song);
    }

    private void ReturnToStart(Ultima5TownsSong song)
    {
        (at, measure, eventMeasure, step) = (0, 0, 0, 0);
        measureLength = LengthOf(song.Measure);
    }

    private void SetVolume(int voice, int volume) => voices.SetVolume(voice, volumes[voice] = volume);

    /// <summary>The timer counts at most a certain time, so a slow tempo has several interrupts to a step and a fast one several steps.</summary>
    private void SetTempo(int tempo)
    {
        const int shortest = 0x7D, longest = 0x3FF, early = 2;
        (period, parts) = (audio.TempoPeriods[tempo], 16);
        while (period <= shortest)
            (period, parts) = (period * 2, parts * 2);
        while (period >= longest && parts > 1)
            (period, parts) = (period / 2, parts / 2);
        period -= early;
    }

    /// <summary>Steps in a measure, by its note in the high four bits and the count less one in the low.</summary>
    private static int LengthOf(int measure)
    {
        ReadOnlySpan<int> notes = [StepsInWhole, 192, 128, 96, 64, 48, 32, 24];
        return ((measure & 15) + 1) * notes[Math.Min(measure >> 4, notes.Length - 1)];
    }

    private void PlayStep(Ultima5TownsSong song)
    {
        if (++step >= measureLength)
            (measure, step) = (measure + 1, 0);
        foreach (ref var item in sounding.AsSpan())
            if (item.Steps > 0 && --item.Steps == 0)
                EndNote(item.Voice, item.Note);
        // A song without any event that takes time would never come to an end here.
        for (int passes = 0, left = 2 * (song.Events.Length / Ultima5TownsAudio.EventSize + 1); passes < 2 && left > 0; left--)
        {
            var item = song.Events.AsSpan(at, Ultima5TownsAudio.EventSize);
            if (item[0] is >= NoteOn and not (0xF7 or 0xFF) && (eventMeasure > measure || eventMeasure == measure && SevenBits(item[StepAt..]) > step))
                return;
            if (item[0] == End)
            {
                ReturnToStart(song);
                passes++;
                continue;
            }
            Obey(song, item);
            Advance(song);
        }
    }

    private void Advance(Ultima5TownsSong song)
    {
        at += Ultima5TownsAudio.EventSize;
        if (at >= song.Events.Length)
            at = 0;
    }

    private void Obey(Ultima5TownsSong song, ReadOnlySpan<byte> item)
    {
        switch (item[0])
        {
            case NextMeasure:
                eventMeasure++;
                measureLength = LengthOf(item[TrackAt]);
                return;
            case Tempo:
                SetTempo(SevenBits(item[NoteAt..]) & 0xFF);
                return;
            case >= System:
                return;
        }
        var voice = item[TrackAt];
        switch (item[0] & 0xF0)
        {
            case Instrument when voice < Ultima5TownsAudio.Voices:
                voices.SetInstrument(voice, item[NoteAt] & 0x7F);
                break;
            case NoteOn:
                // The event behind a note has its length.
                Advance(song);
                var length = song.Events.AsSpan(at, Ultima5TownsAudio.EventSize);
                if (length[0] == End)
                    at -= Ultima5TownsAudio.EventSize;
                else if (voice < Ultima5TownsAudio.Voices)
                    StartNote(voice, item[NoteAt] & 0x7F, Math.Max(item[VelocityAt] & 0x7F, 1),
                        length[1] & 15 | (length[2] & 15) << 4 | (length[3] & 15) << 8 | (length[4] & 15) << 12);
                break;
        }
    }

    private void StartNote(int voice, int note, int velocity, int length)
    {
        if (note != 0)
        {
            if (notes[voice] != 0)
                voices.KeyOff(voice);
            notes[voice] = note;
            voices.KeyOn(voice, note, velocity);
        }
        var free = Array.FindIndex(sounding, item => item.Steps == 0);
        if (free >= 0)
            sounding[free] = new(voice, note, Math.Max(length, 1));
        else
            EndNote(voice, note);
    }

    /// <summary>Ends a note, if the voice has not begun another since.</summary>
    private void EndNote(int voice, int note)
    {
        if (notes[voice] != note || note == 0)
            return;
        notes[voice] = 0;
        voices.KeyOff(voice);
    }

    /// <summary>A number of fourteen bits, seven in a byte.</summary>
    private static int SevenBits(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt16LittleEndian(bytes) is var word ? word & 0x7F | (word >> 8) << 7 : 0;
}
