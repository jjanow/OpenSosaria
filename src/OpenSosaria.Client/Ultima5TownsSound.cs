using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// Music and effects of Ultima V's English edition for the FM Towns, for what the game reports: songs on the FM chip, recorded effects
/// on the PCM chip, and the disc's track in the title. See docs/re/ultima5/fmtowns-audio.md.
/// </summary>
internal sealed class Ultima5TownsSound : IDisposable
{
    /// <summary>The program's effects by their numbers in its list.</summary>
    internal const int Steps = 0, Block = 3, MemberHit = 7, FoeHit = 8, Magic = 9, Apparition = 10, Harm = 13, Cannon = 14, Clock = 15, Mirror = 16,
        Fountain = 17, Drop = 18, Waterfall = 19, Falls = 20, Strike = 22;
    internal const int NoEffect = -1;
    private const int UsualNote = 60, TockNote = 57, ThunderNote = 38;
    private const int HarpsichordInstrument = 20, HarpsichordVelocity = 120;
    /// <summary>How long the program holds a key, by counting: its own harpsichord's and that of a tune near by.</summary>
    private const double KeyTime = 0.067, TuneKeyTime = 0.053;
    private const int SampleRate = Ultima3AmigaPaula.SampleRate;

    // 8,000,000 / 144 to 44,100 is 5000 for 3969, and 8,000,000 / 384 to 44,100 is 625 for 1323.
    private const int FmUp = 3969, FmDown = 5000, PcmUp = 1323, PcmDown = 625, Taps = 32;
    private const double FmPassBand = 0.36, PcmPassBand = 0.45;
    /// <summary>
    /// The mix. The balance is that of Tsugaru: the songs' and effects' by a recording, the disc's beside the songs by two captures,
    /// of the title and the first room. All are four times as loud as there, which leaves the title below its full range.
    /// </summary>
    private const float MasterGain = 4;
    internal const float TrackGain = 0.18f * MasterGain, FmGain = 0.5f * MasterGain, PcmGain = 0.5f * MasterGain;
    /// <summary>The driver leaves both sides of every PCM channel at this place.</summary>
    private const int Pan = 7;

    private readonly Ultima5TownsAudio audio;
    private readonly Stream? track;
    private readonly Ym2612 fm = new();
    private readonly Rf5c68 pcm = new();
    private readonly Ultima5TownsMusic music;
    private readonly PolyphaseResampler left = new(FmUp, FmDown, Taps, FmPassBand), right = new(FmUp, FmDown, Taps, FmPassBand),
        effects = new(PcmUp, PcmDown, Taps, PcmPassBand);
    private readonly AmigaAudioStream stream;
    private readonly byte[] trackBuffer = new byte[SampleRate / AmigaAudioStream.FramesPerSecond * TrackFrame];
    private const int TrackFrame = 2 * sizeof(short);
    private bool playsFountain;

    /// <param name="track">The title's track, 44,100 pairs of samples a second, which is closed with this, or null for none.</param>
    internal Ultima5TownsSound(Ultima5TownsAudio audio, Stream? track)
    {
        (this.audio, this.track) = (audio, track);
        music = new(audio, fm.Write);
        stream = new(RenderFrame);
    }

    /// <summary>Loads the sound of a module's FM Towns pack, or null when it has none.</summary>
    internal static Ultima5TownsSound? Load(string moduleDirectory) => Ultima5TownsAudio.Load(moduleDirectory) is { } audio
        ? new(audio, Ultima5TownsAudio.OpenTrack(moduleDirectory)) { MusicOff = ClientSettings.Current.IsOn(GameCatalog.Ultima5, GameCatalog.MusicOff) } : null;

    /// <summary>The host's switch for everything. The sounds go on unheard.</summary>
    internal bool Muted { get => stream.Muted; set => stream.Muted = value; }
    /// <summary>The host's switch for the songs and the title's track. They go on unheard. A played harpsichord is no song.</summary>
    internal bool MusicOff { get; set; }
    /// <summary>The number of the song that plays, or <see cref="Ultima5TownsMusic.NoSong"/>.</summary>
    internal int Song => music.Playing;
    internal bool PlaysTrack { get; private set; }

    /// <summary>The song for an occasion by its number in the program's list, or <see cref="Ultima5TownsMusic.NoSong"/>.</summary>
    internal static int SongFor(Ultima5Music occasion) => occasion switch
    {
        Ultima5Music.Victory => 0,
        Ultima5Music.Britannia => 1,
        Ultima5Music.Water => 2,
        Ultima5Music.Fight => 3,
        Ultima5Music.Rest => 4,
        Ultima5Music.Towne => 5,
        Ultima5Music.Castle => 6,
        Ultima5Music.BritishsCastle => 7,
        Ultima5Music.Dwelling => 8,
        Ultima5Music.Dungeon or Ultima5Music.Rescue => 9,
        Ultima5Music.Underworld or Ultima5Music.Introduction => 10,
        Ultima5Music.BlackthornsCastle => 11,
        Ultima5Music.Lighthouse => 12,
        Ultima5Music.Box => 13,
        Ultima5Music.Epilogue => 14,
        _ => Ultima5TownsMusic.NoSong
    };

    /// <summary>The effect and its note for something heard, or <see cref="NoEffect"/> where this edition is silent.</summary>
    internal static (int Effect, int Note) EffectFor(Ultima5Event value) => value switch
    {
        // The speaker's routines know their sounds by the numbers they are called with.
        Ultima5NoiseEvent { IsHeard: true } noise => (noise.Highest, noise.Length, noise.Step) switch
        {
            (1500, 25, 1) => (Steps, UsualNote),
            (500, 3000, 40) => (MemberHit, UsualNote),
            (2000, 3000, 10) => (FoeHit, UsualNote),
            (2000, 1600, 10) => (Harm, UsualNote),
            (10000, 60, 20) => (Waterfall, UsualNote),
            (25000, 30, 10) => (Fountain, UsualNote),
            (700, >= 8000 and <= 20800, 800) => (Magic, UsualNote - (noise.Length - 8000) / 1600),
            _ => (NoEffect, 0)
        },
        Ultima5SweepEvent { IsHeard: true, Step: 2, Start: 2000, Count: 30000, Added: 0x170C } => (Magic, UsualNote),
        Ultima5CueEvent cue => cue.Cue switch
        {
            Ultima5Cue.Blocked => (Block, UsualNote),
            Ultima5Cue.Clock => (Clock, cue.Number == 0 ? UsualNote : TockNote),
            Ultima5Cue.ClockStrikes => (Strike, UsualNote),
            Ultima5Cue.MirrorBreaks => (Mirror, UsualNote),
            Ultima5Cue.Cannon => (Cannon, UsualNote),
            Ultima5Cue.Drop => (Drop, UsualNote),
            Ultima5Cue.WaterFalls => (Falls, UsualNote),
            Ultima5Cue.Thunder => (MemberHit, ThunderNote),
            Ultima5Cue.Apparition => (Apparition, UsualNote),
            Ultima5Cue.Blessing => (Magic, UsualNote),
            _ => (NoEffect, 0)
        },
        _ => (NoEffect, 0)
    };

    /// <summary>Begins or ends what an event of the game is heard as.</summary>
    internal void Hear(Ultima5Event value)
    {
        switch (value)
        {
            case Ultima5MusicEvent change:
                Play(change.Music);
                break;
            case Ultima5CueEvent { Cue: Ultima5Cue.TuneNote } note:
                if (note.Number > 0 && note.Number <= audio.TuneNotes.Length)
                    PlayKey(audio.TuneNotes[note.Number - 1], TuneKeyTime);
                break;
            case Ultima5CueEvent { Cue: Ultima5Cue.HarpsichordKey } key:
                PlayKey(audio.HarpsichordNotes[key.Number], KeyTime);
                break;
            case Ultima5CueEvent { Cue: Ultima5Cue.Quiet or Ultima5Cue.FightEnds }:
                playsFountain = false;
                pcm.StopAll();
                break;
            default:
                if (EffectFor(value) is (not NoEffect and var effect, var pitch))
                    PlayEffect(effect, pitch);
                break;
        }
    }

    private void PlayKey(int note, double seconds) => music.PlayNote(HarpsichordInstrument, note, HarpsichordVelocity, seconds);

    private void Play(Ultima5Music occasion)
    {
        if (occasion is Ultima5Music.Title or Ultima5Music.Show)
        {
            if (occasion == Ultima5Music.Show || !PlaysTrack)
                track?.Seek(0, SeekOrigin.Begin);
            PlaysTrack = track is not null;
            music.FadeOut();
            return;
        }
        PlaysTrack = false;
        if (SongFor(occasion) is not Ultima5TownsMusic.NoSong and var song)
            music.Play(song);
        else
            music.FadeOut();
    }

    private void PlayEffect(int number, int note)
    {
        var channel = number % Rf5c68.ChannelCount;
        // Water is heard for as long as it is near, though the game reports it again and again.
        if (number == Waterfall && pcm.IsPlaying(channel) || number == Fountain && playsFountain)
            return;
        playsFountain |= number == Fountain;
        var effect = audio.Effects[number];
        pcm.Play(channel, effect.Samples, StepFor(effect, note), 2 * effect.Volume, Pan, effect.LoopStart, effect.LoopLength);
    }

    /// <summary>The chip's step for a note. The driver goes no faster than the chip's own rate.</summary>
    internal static int StepFor(Ultima5TownsEffect effect, int note) =>
        Math.Min((int)(effect.Rate * Math.Pow(2, (note - effect.Note) / (double)Ultima5TownsAudio.NotesPerOctave) + 1e-6), Rf5c68.WholeStep);

    /// <summary>Ends everything at once.</summary>
    internal void Stop()
    {
        PlaysTrack = false;
        playsFountain = false;
        music.Stop();
        pcm.StopAll();
        stream.Stop();
    }

    /// <summary>Keeps the audio device supplied. Call it once a frame.</summary>
    internal void Update() => stream.Update();

    /// <summary>Fills pairs of left and right samples.</summary>
    internal void RenderFrame(Span<short> output)
    {
        var read = ReadTrack(output.Length / 2);
        for (var i = 0; i < output.Length; i += 2)
        {
            while (left.Needed > 0)
            {
                music.Clock();
                var (leftSample, rightSample) = fm.Clock();
                left.Push(leftSample);
                right.Push(rightSample);
            }
            while (effects.Needed > 0)
                effects.Push(pcm.Clock());
            // The harpsichord's keys are heard without music too.
            var fmGain = MusicOff && music.Playing != Ultima5TownsMusic.NoSong ? 0 : FmGain;
            var effect = effects.Read() * PcmGain;
            output[i] = Mix(left.Read() * fmGain + effect, i);
            output[i + 1] = Mix(right.Read() * fmGain + effect, i + 1);
        }

        short Mix(float sample, int at)
        {
            if (at * sizeof(short) < read && !MusicOff)
                sample += BitConverter.ToInt16(trackBuffer, at * sizeof(short)) * TrackGain;
            return (short)Math.Clamp(sample, short.MinValue, short.MaxValue);
        }
    }

    /// <summary>Reads on in the title's track, which begins again at its end.</summary>
    /// <returns>How many bytes of the buffer are to be heard.</returns>
    private int ReadTrack(int frames)
    {
        if (!PlaysTrack || track is null)
            return 0;
        var wanted = trackBuffer.AsSpan(0, frames * TrackFrame);
        var read = track.ReadAtLeast(wanted, wanted.Length, throwOnEndOfStream: false);
        if (read < wanted.Length)
        {
            track.Seek(0, SeekOrigin.Begin);
            read += track.ReadAtLeast(wanted[read..], wanted.Length - read, throwOnEndOfStream: false);
        }
        return read;
    }

    public void Dispose()
    {
        stream.Dispose();
        track?.Dispose();
    }
}
