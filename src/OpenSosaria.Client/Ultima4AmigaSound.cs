using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>
/// The Amiga edition's music on three channels and its effects on the fourth, for what the game and the title report.
/// See docs/re/ultima4/amiga-audio.md.
/// </summary>
internal sealed class Ultima4AmigaSound : IDisposable
{
    internal const int NoEffect = -1;
    /// <summary>Songs that every set has at the same number.</summary>
    internal const int PlaceSong = 1, FightSong = 2, VisionSong = 3, ShopSong = 4;
    private const int SpellEffect = 2, HitEffect = 4, StruckPartyEffect = 24, DoorEffect = 23, EffectChannel = 3, EffectVolume = 63;
    // The words that the rules leave for the cue of magic.
    private const byte MagicCue = 9, FirstSpell = 0x60, FoeSleep = 0x80, Gate = 0xA0, Healing = 0xC0;
    /// <summary>
    /// Seconds for which the program stands still, as measured: colours turned over for a spell, and for a creature's sleep,
    /// where only turning them back takes time, and a screen turned over forty times in a gate. Other sounds start and the
    /// program goes on; a line that is turned over stays so for a frame.
    /// </summary>
    internal const double SpellTime = 74.8 / Ultima4AmigaDisplay.FrameRate, SleepTime = 7 / Ultima4AmigaDisplay.FrameRate,
        GateTime = 40 / Ultima4AmigaDisplay.FrameRate, ShortestTime = 1.0 / AmigaAudioStream.FramesPerSecond;

    private readonly Ultima4AmigaAudio audio;
    private readonly Ultima3AmigaPaula paula = new();
    private readonly sbyte[][] waves, samples;
    private readonly Ultima4AmigaMusic music;
    private readonly AmigaAudioStream stream;
    private int titleSong;
    private bool titlePlays;

    internal Ultima4AmigaSound(Ultima4AmigaAudio audio)
    {
        this.audio = audio;
        (waves, samples) = ([.. audio.Waves.Select(Signed)], [.. audio.Samples.Select(Signed)]);
        music = new(audio, Write);
        stream = new(RenderFrame);
        for (var channel = 0; channel < Ultima4AmigaMusic.Voices; channel++)
            paula.SetWave(channel, waves[0]);

        static sbyte[] Signed(byte[] bytes) => [.. bytes.Select(value => (sbyte)value)];
    }

    /// <summary>The host's switch for everything. Sounds keep their length, so the pace does not change.</summary>
    internal bool Muted { get => stream.Muted; set => stream.Muted = value; }
    /// <summary>The host's switch for the songs.</summary>
    internal bool MusicOff { get => music.Silent; set => music.Silent = value; }
    /// <summary>The song that plays, or null for none.</summary>
    internal Ultima4AmigaSong? Song => music.Playing == 0 ? null : new(music.Set, music.Playing);

    /// <summary>
    /// The effect for a sound of the game, or <see cref="NoEffect"/>. The DOS edition's cues are fewer than the Amiga's
    /// effects, so what the sound is for goes first.
    /// </summary>
    internal static int EffectFor(Ultima4SoundEvent sound) => sound.Occasion switch
    {
        Ultima4Occasion.Ride => 9,
        Ultima4Occasion.Blocked => 1,
        Ultima4Occasion.OtherExit or Ultima4Occasion.SpellFailed => 0,
        Ultima4Occasion.Missile => 16,
        Ultima4Occasion.Theft => 17,
        Ultima4Occasion.CreatureFlees => 22,
        Ultima4Occasion.MemberLeaves => 10,
        _ => sound.Cue switch
        {
            0 => 10,
            2 => 0,
            3 => 5,
            4 or 5 => 8,
            6 or 7 => HitEffect,
            8 => 6,
            // A spell of the party was heard when it was paid for.
            MagicCue => (byte)sound.Argument switch
            {
                FoeSleep => 15,
                Gate => 13,
                Healing => SpellEffect,
                _ => NoEffect
            },
            10 => SpellEffect,
            11 or 12 => 21,
            _ => NoEffect
        }
    };

    /// <summary>Sounds what the game reports and returns the seconds it keeps the program from going on.</summary>
    internal double Play(Ultima4SoundEvent sound)
    {
        var effect = EffectFor(sound);
        if (effect != NoEffect)
            PlayEffect(effect);
        return sound.Cue == MagicCue ? (byte)sound.Argument switch
        {
            >= FirstSpell and < FoeSleep or Healing => SpellTime,
            FoeSleep => SleepTime,
            Gate => GateTime,
            _ => ShortestTime
        } : effect == NoEffect ? 0 : ShortestTime;
    }

    /// <summary>The sound of the shaking view.</summary>
    internal void PlayShake() => PlayEffect(StruckPartyEffect);

    /// <summary>The sound of a door that is opened.</summary>
    internal void PlayDoor() => PlayEffect(DoorEffect);

    private void PlayEffect(int number)
    {
        var effect = audio.Effects[number];
        paula.PlayOnce(EffectChannel, samples[effect.Sample], effect.Period, EffectVolume);
    }

    internal void Play(Ultima4MusicEvent change)
    {
        titlePlays = false;
        switch (change.Music)
        {
            case Ultima4Music.Silence: music.Silence(); break;
            case Ultima4Music.Place: PlaySong(SetFor(change.Location), PlaceSong); break;
            case Ultima4Music.Resume: music.Request(PlaceSong); break;
            case Ultima4Music.Fight: music.Request(FightSong); break;
            case Ultima4Music.Vision: music.Request(VisionSong); break;
            case Ultima4Music.Shop: music.Request(ShopSong); break;
            case Ultima4Music.Audience: PlaySong(Ultima4AmigaAudio.Audience, PlaceSong); break;
        }
    }

    /// <summary>The set of songs of a place by the number the party's record has for it.</summary>
    internal static char SetFor(int location) => location switch
    {
        >= 1 and <= 4 => Ultima4AmigaAudio.Castle,
        >= 5 and <= 16 => Ultima4AmigaAudio.Towne,
        >= 17 and <= 24 => Ultima4AmigaAudio.Dungeon,
        _ => Ultima4AmigaAudio.Britannia
    };

    internal void Play(Ultima4TitleMoment moment)
    {
        switch (moment)
        {
            case Ultima4TitleMoment.ViewStarts: titlePlays = true; break;
            case Ultima4TitleMoment.MenuLeft or Ultima4TitleMoment.QuestionsAnswered: StopMusic(); break;
            case Ultima4TitleMoment.PortalRises: PlayEffect(SpellEffect); break;
            case Ultima4TitleMoment.PortalSank: PlayEffect(HitEffect); break;
            case Ultima4TitleMoment.FairNears: PlaySong(Ultima4AmigaAudio.Towne, PlaceSong); break;
        }
    }

    private void PlaySong(char set, int number)
    {
        if (music.Set != set)
            music.Load(set);
        music.Request(number);
    }

    internal void StopMusic()
    {
        titlePlays = false;
        music.Silence();
    }

    internal void Stop()
    {
        StopMusic();
        paula.TurnOff(EffectChannel);
        stream.Stop();
    }

    private void Write(Ultima4AmigaWrite write)
    {
        switch (write.Register)
        {
            case Ultima4AmigaRegister.Wave: paula.SetWave(write.Channel, waves[write.Value]); break;
            case Ultima4AmigaRegister.Period: paula.SetPeriod(write.Channel, write.Value); break;
            case Ultima4AmigaRegister.Volume: paula.SetVolume(write.Channel, write.Value); break;
            case Ultima4AmigaRegister.TurnOn or Ultima4AmigaRegister.TurnOff:
                for (var channel = 0; channel < Ultima4AmigaMusic.Voices; channel++)
                    if ((write.Value >> channel & 1) == 0)
                        continue;
                    else if (write.Register == Ultima4AmigaRegister.TurnOn)
                        paula.TurnOn(channel);
                    else
                        paula.TurnOff(channel);
                break;
        }
    }

    /// <summary>Keeps the audio device supplied. Call it once a frame.</summary>
    internal void Update() => stream.Update();

    /// <summary>A sixtieth of a second: the player's work of one frame, and what is heard until the next.</summary>
    internal void RenderFrame(Span<short> output)
    {
        if (titlePlays && music.Playing == 0)
        {
            // The title starts its next song whenever it finds that none plays, and remembers where it is in the list.
            var song = audio.TitleSongs[titleSong];
            titleSong = (titleSong + 1) % audio.TitleSongs.Length;
            if (music.Set != song.Set)
                music.Load(song.Set);
            music.Request(song.Number, 0);
        }
        music.Tick();
        paula.Render(output);
    }

    public void Dispose() => stream.Dispose();
}
