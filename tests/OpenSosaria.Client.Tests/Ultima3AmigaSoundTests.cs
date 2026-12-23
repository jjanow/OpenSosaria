using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

public sealed class Ultima3AmigaSoundTests
{
    private const int Frame = Ultima3AmigaPaula.SampleRate / 60;

    [Theory]
    [InlineData(0xF6, Ultima3Occasion.AsCue, 0x0A)]
    [InlineData(0xF6, Ultima3Occasion.Horse, 9)]
    [InlineData(0xF6, Ultima3Occasion.Continued, -1)]
    [InlineData(0xFB, Ultima3Occasion.DragonFire, 0x10)]
    [InlineData(0xF4, Ultima3Occasion.AsCue, -1)]
    [InlineData(0xFC, Ultima3Occasion.Treated, 0x0F)]
    [InlineData(0xFC, Ultima3Occasion.Raised, 7)]
    [InlineData(0xFE, Ultima3Occasion.OfferRefused, 0x11)]
    [InlineData(0xFE, Ultima3Occasion.TradeRefused, -1)]
    public void WhatASoundIsForGoesBeforeItsCue(byte cue, Ultima3Occasion occasion, int effect) =>
        Assert.Equal(effect, Ultima3AmigaSound.EffectFor(new(cue, 0, occasion)));

    [Fact]
    public void AnEffectIsHeardOnTheLeftOnceAndHoldsNothingUp()
    {
        using var sound = new Ultima3AmigaSound(Audio());
        Assert.Equal(0, sound.Play(new Ultima3SoundEvent(0xFF)));
        var (left, right) = Loudness(sound, 2);
        Assert.True(left > 1000);
        Assert.Equal(0, right);
        Loudness(sound, 60);
        Assert.Equal((0, 0), Loudness(sound, 10));
    }

    [Fact]
    public void ASinkingShipIsSilentButHoldsTheGameUp()
    {
        using var sound = new Ultima3AmigaSound(Audio());
        Assert.InRange(sound.Play(new Ultima3SoundEvent(0xF4)), 1.7, 1.75);
        Assert.Equal((0, 0), Loudness(sound, 10));
    }

    [Fact]
    public void AFanfareHoldsTheGameUpAndEnds()
    {
        using var sound = new Ultima3AmigaSound(Audio());
        var seconds = sound.Play(new Ultima3SoundEvent(0xFD, 0, Ultima3Occasion.Conflict));
        Assert.InRange(seconds, 0.49, 0.5);
        Assert.True(Loudness(sound, 10).Left > 100);
        Loudness(sound, 40);
        Assert.Equal((0, 0), Loudness(sound, 10));
    }

    [Fact]
    public void ASongRepeatsUntilAnotherIsAskedForAndTheSwitchSilencesIt()
    {
        using var sound = new Ultima3AmigaSound(Audio());
        sound.PlaySong(1, 1);
        Assert.True(Loudness(sound, 30).Left > 100);
        Assert.True(Loudness(sound, 300).Left > 100);
        sound.MusicOff = true;
        Loudness(sound, 30);
        Assert.Equal((0, 0), Loudness(sound, 10));
        sound.MusicOff = false;
        Assert.True(Loudness(sound, 30).Left > 100);
        sound.StopMusic();
        Loudness(sound, 60);
        Assert.Equal((0, 0), Loudness(sound, 10));
    }

    private static (int Left, int Right) Loudness(Ultima3AmigaSound sound, int frames)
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
    /// Made-up sounds: every effect is the same short square, and the score has silence and a song of one voice that
    /// plays a note of twenty frames for ever.
    /// </summary>
    private static Ultima3AmigaAudio Audio()
    {
        // One track, at the fourth byte of its song, and no patterns.
        byte[] silence = [1, 4, 0, 0, 0x94, 0x80, 0, 0], song = [1, 4, 0, 0, 0x94, 0x30, 0, 0];
        const int first = 5;
        byte[] score = [2, first, 0, (byte)(first + silence.Length), 0, .. silence, .. song];
        var voices = new byte[Ultima3AmigaAudio.VoiceBytes];
        for (var voice = 0; voice < 4; voice++)
        {
            voices[voice * 2] = 4;
            voices[9 + voice * 2] = 15;
            voices[0x10 + voice * 2] = 1;
            voices[0x19 + voice * 2] = 8;
            voices[0x20 + voice * 2] = 0x80;
            voices[0x29 + voice * 2] = 10;
        }
        byte[] square = [.. Enumerable.Range(0, 2000).Select(index => (byte)(index / 8 % 2 == 0 ? 100 : 156))];
        return new(score, voices, [.. Enumerable.Range(0, 12).Select(note => 428 - note * 18)],
            [.. Enumerable.Range(0, Ultima3AmigaAudio.WaveCount).Select(octave => square[..(256 >> octave)])],
            new() { ["TEST"] = square }, [.. Enumerable.Repeat(new Ultima3AmigaEffect("TEST", 358), Ultima3AmigaAudio.EffectCount)],
            [new(428, 20, 10)], [new(428, 20, 10)], [1, 1]);
    }
}
