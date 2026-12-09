using System.Globalization;
using System.Text;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>Renders a Vitesse song to a WAV file without opening a window, for comparison with emulator captures.</summary>
internal static class Ultima1IigsMusicRender
{
    private const double MaximumSeconds = 1200;

    internal static int Run(string module, string songName, string secondsText, string wavePath)
    {
        if (!Enum.TryParse<Ultima1IigsSong>(songName, ignoreCase: true, out var song) ||
            !double.TryParse(secondsText, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) ||
            seconds is <= 0 or > MaximumSeconds)
        {
            Console.Error.WriteLine("Usage: --render-iigs-music <module> <song> <seconds> <output.wav>; songs: " +
                string.Join(", ", Enum.GetNames<Ultima1IigsSong>()));
            return 2;
        }
        try
        {
            var music = Ultima1IigsPresentation.Load(module)?.ReadMusic(song);
            if (music is null)
            {
                Console.Error.WriteLine($"The module has no Vitesse song '{song}'.");
                return 1;
            }
            var pcm = Ultima1IigsMusicSynth.RenderSeconds(music, seconds);
            using var output = File.Create(wavePath);
            using var writer = new BinaryWriter(output, Encoding.ASCII);
            writer.Write("RIFF"u8);
            writer.Write(36 + pcm.Length);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(Ultima1IigsMusicSynth.SampleRate);
            writer.Write(Ultima1IigsMusicSynth.SampleRate * sizeof(short));
            writer.Write((short)sizeof(short));
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(pcm.Length);
            writer.Write(pcm);
            return 0;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Vitesse music render failed. {exception.Message}");
            return 1;
        }
    }
}
