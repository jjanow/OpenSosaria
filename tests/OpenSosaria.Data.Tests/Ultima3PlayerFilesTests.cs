using System.Text.Json;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Data.Tests;

public sealed class Ultima3PlayerFilesTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("u3-player-").FullName;

    [Fact]
    public void WrittenFilesReplaceTheModulesAndKeepTheirSize()
    {
        var files = new Ultima3PlayerFiles(CreateModule(root), Path.Combine(root, "player"));
        Assert.Equal(new byte[Ultima3Party.Length], files.Read("PARTY.ULT"));
        var party = new byte[Ultima3Party.Length];
        party[7] = 4;
        files.Write("PARTY.ULT", party);
        Assert.Equal(party, files.Read("party.ult"));
        Assert.Equal(["PARTY.ULT"], Directory.EnumerateFiles(Path.Combine(root, "player")).Select(Path.GetFileName));
        Assert.Throws<ArgumentException>(() => files.Write("PARTY.ULT", new byte[3]));
        Assert.Throws<FileNotFoundException>(() => files.Read("../module.json"));
    }

    [Fact]
    public void LowerCaseDosFilesAreFoundAndWrittenInPlace()
    {
        var player = Path.Combine(root, "player");
        Directory.CreateDirectory(player);
        File.WriteAllBytes(Path.Combine(player, "roster.ult"), [.. Enumerable.Repeat((byte)7, 1280)]);
        var files = new Ultima3PlayerFiles(CreateModule(root), player);
        Assert.Equal(7, files.Read("ROSTER.ULT")[0]);
        files.Write("ROSTER.ULT", new byte[1280]);
        Assert.Equal(0, Assert.Single(Directory.EnumerateFiles(player).Select(File.ReadAllBytes))[0]);
    }

    /// <summary>A module with empty party, roster and surface files.</summary>
    internal static Ultima3DosModule CreateModule(string root)
    {
        var module = Path.Combine(root, "module");
        Ultima3DosFile[] files = [.. new[] { "PARTY.ULT", "ROSTER.ULT", "SOSARIA.ULT" }.Select(name => Ultima3DosFiles.Find(name)!)];
        foreach (var file in files)
            Write(file.ResourcePath, file.Decode(new byte[file.Length]));
        Write("packs/dos-retail/pack.json", new { resources = Array.Empty<object>() });
        Write("module.json", new
        {
            formatVersion = 1, game = "ultima3", rulesProfile = "ultima3-dos-retail",
            resources = files.Select(file => new { key = file.Key, path = file.ResourcePath })
        });
        return Ultima3DosModule.Load(module);

        void Write(string path, object value)
        {
            var target = Path.Combine(module, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, JsonSerializer.SerializeToUtf8Bytes(value));
        }
    }

    public void Dispose() => Directory.Delete(root, recursive: true);
}
