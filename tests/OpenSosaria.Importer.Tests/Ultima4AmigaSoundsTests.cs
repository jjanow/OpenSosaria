using OpenSosaria.Data;

namespace OpenSosaria.Importer.Tests;

public sealed class Ultima4AmigaSoundsTests
{
    private static readonly (int Offset, int Intact)[] waves = [(0xAAE4, 208), (0xABE4, 80), (0xAC64, 16), (0xACD4, 8)];
    private static readonly int[] octaves = [0, 1, 2, 5];

    [Fact]
    public void LostEndsOfTheWavesComeBackFromTheShortestOne()
    {
        // A slope, so that straight lines give the lost bytes exactly.
        var wave = Enumerable.Range(0, 256).Select(index => (byte)(sbyte)(index / 2 - 64)).ToArray();
        var restored = Ultima4AmigaSounds.RestoreWaves(Sounds(wave));
        Assert.Equal([256, 128, 64, 32, 16, 8], restored.Select(item => item.Length));
        for (var index = 0; index < wave.Length; index++)
            Assert.InRange((sbyte)restored[0][index] - (sbyte)wave[index], -1, 1);
        Assert.Equal(wave[..208], restored[0][..208]);
        Assert.Equal((wave[223], wave[255]), (restored[0][223], restored[0][255]));
        Assert.Equal(Enumerable.Range(1, 8).Select(index => wave[index * 32 - 1]), restored[5]);
    }

    [Fact]
    public void WavesThatDoNotBelongTogetherAreRefused()
    {
        var sounds = Sounds([.. Enumerable.Range(0, 256).Select(index => (byte)(index / 2))]);
        sounds[waves[1].Offset + 3]++;
        Assert.Throws<InvalidDataException>(() => Ultima4AmigaSounds.RestoreWaves(sounds));
        Assert.Throws<InvalidDataException>(() => Ultima4AmigaSounds.RestoreWaves(new byte[100]));
    }

    /// <summary>A sound file that holds of the waves only what the original's holds. The rest is noise.</summary>
    private static byte[] Sounds(byte[] wave)
    {
        var sounds = new byte[0xACDC];
        Array.Fill(sounds, (byte)0x55);
        for (var i = 0; i < waves.Length; i++)
            for (var index = 0; index < waves[i].Intact; index++)
                sounds[waves[i].Offset + index] = wave[(index + 1 << octaves[i]) - 1];
        return sounds;
    }
}
