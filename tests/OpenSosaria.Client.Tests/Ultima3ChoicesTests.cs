using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>The buttons that let the mouse and the gamepad do what the letters do.</summary>
public sealed class Ultima3ChoicesTests
{
    private const string Escape = "escape";
    private static readonly string[] arrows = ["north", "south", "east", "west"];

    [Fact]
    public void EachPromptOffersTheKeysItTakes()
    {
        // The player's own strings and files are needed to reach the prompts.
        if (Environment.GetEnvironmentVariable("OPENSOSARIA_U3_MODULE") is not { Length: > 0 } directory)
            return;
        var module = Ultima3DosModule.Load(directory);
        var files = new Files(module);
        var session = module.CreateSession(files, new byte[16]);
        session.StartWorld();
        Assert.Equal([.. "abcdefghijklmnopqrstuvwxyz".Select(letter => letter.ToString()), .. arrows, "space"], Labels());
        Assert.True(Ultima3Choices.TakesDirections(session));
        Press("l");
        Assert.Equal([.. arrows, Escape], Labels());
        Press("north");
        Press("r");
        Assert.Equal(["1", "2", Escape], Labels());
        Assert.False(Ultima3Choices.TakesDirections(session));
        Press("1");
        Assert.Equal(["a", "b", "c", "d", "e", "f", "g", "h", "q", Escape], Labels());
        Press("b");
        Assert.Equal(["enter", "erase"], Labels());
        Press("enter");
        Press("c");
        Press("2");
        Assert.Equal(["w", "c", Escape], Labels());
        Press("w");
        Assert.Equal([.. "abcdefghijklmnop".Select(letter => letter.ToString()), Escape], Labels());
        Press(Escape);
        Press("y");
        Press("1");
        Assert.Contains("E", Labels());
        Press("enter");
        Press("p");
        Press("1");
        Assert.Equal(["space"], Labels());

        string[] Labels() => [.. Ultima3Choices.For(session, capitals: true).Select(choice => choice.Label)];
        void Press(string label) => session.Press(Ultima3Choices.For(session, capitals: true).First(choice => choice.Label == label).Key);
    }

    /// <summary>A party of a fighter and a druid.</summary>
    private sealed class Files : IUltima3Files
    {
        private readonly Ultima3DosModule module;
        private readonly byte[] party = new byte[Ultima3Party.Length];

        internal Files(Ultima3DosModule module)
        {
            const byte someItems = 9;
            this.module = module;
            (party[0], party[7], party[8], party[9]) = ((byte)Ultima3Transport.Foot, 2, 44, 20);
            for (var i = 0; i < 2; i++)
            {
                var record = party.AsSpan(Ultima3Party.HeaderLength + i * Ultima3Character.Length, Ultima3Character.Length);
                (record[0], record[0x11], record[0x17]) = ((byte)'A', (byte)'G', (byte)"FD"[i]);
                // Hit points, food, gems and a dagger.
                record[0x1B] = record[0x1D] = record[0x22] = record[0x25] = record[0x31] = someItems;
            }
        }

        public byte[] Read(string name) => name == "PARTY.ULT" ? [.. party] : module.OriginalFile(name)!;
        public void Write(string name, ReadOnlySpan<byte> content) { }
    }
}
