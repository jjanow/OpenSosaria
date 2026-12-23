using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima4AmigaSoundTests
{
    private const int Frame = Ultima3AmigaPaula.SampleRate / AmigaAudioStream.FramesPerSecond;

    [Theory]
    [InlineData(0, 0, Ultima4Occasion.AsCue, 10)]
    [InlineData(0, 0, Ultima4Occasion.Ride, 9)]
    [InlineData(1, 0, Ultima4Occasion.AsCue, -1)]
    [InlineData(1, 0, Ultima4Occasion.Blocked, 1)]
    [InlineData(3, 0, Ultima4Occasion.AsCue, 5)]
    [InlineData(3, 0, Ultima4Occasion.Missile, 16)]
    [InlineData(8, 0, Ultima4Occasion.AsCue, 6)]
    [InlineData(8, 0, Ultima4Occasion.Theft, 17)]
    [InlineData(9, 0x61, Ultima4Occasion.AsCue, -1)]
    [InlineData(9, 0x80, Ultima4Occasion.AsCue, 15)]
    [InlineData(9, 0xA0, Ultima4Occasion.AsCue, 13)]
    [InlineData(9, 0xC0, Ultima4Occasion.AsCue, 2)]
    [InlineData(10, 5, Ultima4Occasion.AsCue, 2)]
    public void WhatASoundIsForGoesBeforeItsCue(byte cue, ushort argument, Ultima4Occasion occasion, int effect) =>
        Assert.Equal(effect, Ultima4AmigaSound.EffectFor(new(cue, argument) { Occasion = occasion }));

    [Fact]
    public void AnEffectIsHeardOnTheLeftOnce()
    {
        using var sound = new Ultima4AmigaSound(Audio());
        Assert.Equal(Ultima4AmigaSound.ShortestTime, sound.Play(new Ultima4SoundEvent(2)));
        var (left, right) = Loudness(sound, 2);
        Assert.True(left > 1000);
        Assert.Equal(0, right);
        Loudness(sound, 60);
        Assert.Equal((0, 0), Loudness(sound, 10));
        Assert.Equal(0, sound.Play(new Ultima4SoundEvent(1)));
        Assert.Equal(Ultima4AmigaSound.SpellTime, sound.Play(new Ultima4SoundEvent(9, 0x61)));
        Assert.Equal((0, 0), Loudness(sound, 2));
        Assert.Equal(Ultima4AmigaSound.SleepTime, sound.Play(new Ultima4SoundEvent(9, 0x80)));
    }

    [Theory]
    [InlineData(0, 'O')]
    [InlineData(1, 'C')]
    [InlineData(5, 'T')]
    [InlineData(17, 'D')]
    [InlineData(24, 'D')]
    [InlineData(31, 'O')]
    public void EachPlaceHasItsSongs(ushort location, char set)
    {
        using var sound = new Ultima4AmigaSound(Audio());
        sound.Play(new Ultima4MusicEvent(Ultima4Music.Place, location));
        Loudness(sound, 5);
        Assert.Equal(new(set, 1), sound.Song);
        sound.Play(new Ultima4MusicEvent(Ultima4Music.Fight, location));
        Loudness(sound, 5);
        Assert.Equal(new(set, 2), sound.Song);
        sound.Play(new Ultima4MusicEvent(Ultima4Music.Audience, location));
        Loudness(sound, 5);
        Assert.Equal(new('B', 1), sound.Song);
        // The first song of the set in use, whatever the place.
        sound.Play(new Ultima4MusicEvent(Ultima4Music.Silence, location));
        Assert.Null(sound.Song);
        sound.Play(new Ultima4MusicEvent(Ultima4Music.Resume, location));
        Loudness(sound, 5);
        Assert.Equal(new('B', 1), sound.Song);
    }

    [Fact]
    public void ASongRepeatsUntilAnotherIsAskedForAndTheSwitchSilencesIt()
    {
        using var sound = new Ultima4AmigaSound(Audio());
        sound.Play(new Ultima4MusicEvent(Ultima4Music.Place, 0));
        Assert.True(Loudness(sound, 30).Left > 100);
        Assert.True(Loudness(sound, 300).Left > 100);
        sound.MusicOff = true;
        Loudness(sound, 30);
        Assert.Equal((0, 0), Loudness(sound, 10));
        Assert.Equal(new('O', 1), sound.Song);
        sound.MusicOff = false;
        Assert.True(Loudness(sound, 30).Left > 100);
        sound.StopMusic();
        Loudness(sound, 60);
        Assert.Equal((0, 0), Loudness(sound, 10));
    }

    [Fact]
    public void TheTitleGoesOnInItsListWhereItWasLeft()
    {
        using var sound = new Ultima4AmigaSound(Audio());
        sound.Play(Ultima4TitleMoment.ViewStarts);
        Assert.Equal([new('O', 1), new('T', 2)], SongsHeard(120));
        sound.Play(Ultima4TitleMoment.MenuLeft);
        Assert.Empty(SongsHeard(60));
        sound.Play(Ultima4TitleMoment.FairNears);
        Assert.Equal([new('T', 1)], SongsHeard(200));
        sound.Play(Ultima4TitleMoment.QuestionsAnswered);
        Assert.Empty(SongsHeard(60));

        Ultima4AmigaSong[] SongsHeard(int frames)
        {
            var heard = new List<Ultima4AmigaSong>();
            for (var frame = 0; frame < frames; frame++)
            {
                Loudness(sound, 1);
                if (sound.Song is { } song && heard.LastOrDefault() != song)
                    heard.Add(song);
            }
            return [.. heard.Distinct()];
        }
    }

    private static (int Left, int Right) Loudness(Ultima4AmigaSound sound, int frames)
    {
        var (left, right) = (0, 0);
        var samples = new short[Frame * 2];
        for (var frame = 0; frame < frames; frame++)
        {
            sound.RenderFrame(samples);
            for (var at = 0; at < samples.Length; at += 2)
                (left, right) = (Math.Max(left, Math.Abs((int)samples[at])), Math.Max(right, Math.Abs((int)samples[at + 1])));
        }
        return (left, right);
    }

    /// <summary>
    /// Made-up sounds: every effect is the same short square. Every set has silence and four songs, each a voice that plays
    /// a note of twenty steps.
    /// </summary>
    internal static Ultima4AmigaAudio Audio()
    {
        // One track at the fourth byte of its song, and no patterns: attack 0x400, sustain and peak 0x0a00, release
        // 0x200, a length, a note and the end of the song.
        byte[] song = [1, 4, 0, 0, 0, 0x18, 0, 4, 0x28, 0, 10, 0x38, 0, 10, 0x30, 0, 2, 0x84, 0x94, 0x30, 0, 0];
        const int count = 5, first = 1 + count * 2;
        byte[] score = [count, .. Enumerable.Range(0, count).SelectMany(number => new byte[] { (byte)(first + number * song.Length), 0 }),
            .. Enumerable.Repeat(song, count).SelectMany(bytes => bytes)];
        byte[] square = [.. Enumerable.Range(0, 2000).Select(index => (byte)(index / 8 % 2 == 0 ? 100 : 156))];
        return new(Ultima4AmigaAudio.SetLetters.ToDictionary(letter => letter, _ => new Ultima4AmigaSongSet(score, [0, 0, 0, 0, 0])),
            [.. Enumerable.Range(0, 12).Select(note => 428 - note * 18)],
            [.. Enumerable.Range(0, Ultima4AmigaAudio.WaveCount).Select(octave => square[..(256 >> octave)])],
            [square], [.. Enumerable.Repeat(new Ultima4AmigaEffect(0, 358), Ultima4AmigaAudio.EffectCount)],
            [new('O', 1), new('T', 2)]);
    }
}
