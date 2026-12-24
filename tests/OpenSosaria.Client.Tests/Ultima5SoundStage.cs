using System.Buffers.Binary;
using OpenSosaria.Client;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>A game at rest outdoors whose host's sounds are kept in the order and with the lengths that the speaker gets.</summary>
internal sealed class Ultima5SoundStage
{
    private const double Frame = 1.0 / 60;
    private const int SaveStart = 0x55A6;
    private readonly List<Ultima5Sound> heard = [];

    internal Ultima5SoundStage(Ultima5DosModule module, byte place = 0, byte column = 0x56, byte row = 0x6C, bool startsAtTitle = false)
    {
        var files = new Ultima5HostTests.Files(module);
        Host = new(module, files, new Ultima5Display(module, Ultima5PresentationChoice.Dos), sounds => { heard.AddRange(sounds); Played?.Invoke(sounds); });
        if (startsAtTitle)
            return;
        var save = module.OriginalFile("INIT.GAM")!;
        "Ann\0"u8.CopyTo(save.AsSpan(2));
        (save[0x5893 - SaveStart], save[0x5895 - SaveStart], save[0x5896 - SaveStart], save[0x5897 - SaveStart]) = (place, 0, column, row);
        save[0x587C - SaveStart] = 0x1C;            // On foot.
        files.Written["SAVED.GAM"] = save;
        files.Written["SAVED.OOL"] = new byte[0x200];
        Host.LoadGame();
        Ultima5HostTests.Settle(Host);
    }

    internal Ultima5Host Host { get; }
    internal Action<IReadOnlyList<Ultima5Sound>>? Played { get; set; }

    /// <summary>What the speaker does from the first moment that it is on until it is off for good.</summary>
    internal Ultima5Sound[] Hear(Action<Ultima5Session> action)
    {
        heard.Clear();
        Host.Perform(action);
        // A tick of the waiting loop may be before and after it.
        do
            Host.Advance(Frame);
        while (Host.IsBusy && heard.Sum(sound => sound.Seconds) < 120 && !HasBeenQuiet());
        return Trimmed();

        bool HasBeenQuiet() => heard.Any(IsOn) && heard.AsEnumerable().Reverse().TakeWhile(sound => !IsOn(sound)).Sum(sound => sound.Seconds) > 0.5;
    }

    /// <summary>What the speaker does for a time while the game goes on by itself.</summary>
    internal Ultima5Sound[] Listen(double seconds)
    {
        heard.Clear();
        Ultima5HostTests.Pass(Host, seconds);
        return Trimmed();
    }

    private Ultima5Sound[] Trimmed()
    {
        var sounds = heard.SkipWhile(sound => !IsOn(sound)).ToArray();
        return sounds[..(Array.FindLastIndex(sounds, IsOn) + 1)];
    }

    private static bool IsOn(Ultima5Sound sound) => sound.Clocks != Ultima5Sound.Off;

    internal static short[] Samples(IEnumerable<Ultima5Sound> sounds)
    {
        var bytes = Ultima5Speaker.Synthesize([.. sounds, new(Ultima5Sound.Off, 0.05)], new());
        return [.. Enumerable.Range(0, bytes.Length / 2).Select(i => BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(2 * i)))];
    }

    /// <summary>A WAV file with one channel of 16 bits.</summary>
    internal static void Write(string path, IEnumerable<Ultima5Sound> sounds)
    {
        const int header = 44;
        var samples = Ultima5Speaker.Synthesize([new(Ultima5Sound.Off, 0.05), .. sounds, new(Ultima5Sound.Off, 0.05)], new());
        using var file = new BinaryWriter(File.Create(path));
        file.Write("RIFF"u8);
        file.Write(header - 8 + samples.Length);
        file.Write("WAVEfmt "u8);
        file.Write(16);
        file.Write((short)1);
        file.Write((short)1);
        file.Write(PcSpeaker.SampleRate);
        file.Write(PcSpeaker.SampleRate * 2);
        file.Write((short)2);
        file.Write((short)16);
        file.Write("data"u8);
        file.Write(samples.Length);
        file.Write(samples);
    }
}
