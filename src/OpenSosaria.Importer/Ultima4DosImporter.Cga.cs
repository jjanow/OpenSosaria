using OpenSosaria.Data;
using static OpenSosaria.Importer.RetailModuleFiles;

namespace OpenSosaria.Importer;

/// <summary>The CGA's art, which has a pack and a source set of its own. Modules made before it was read are without them.</summary>
public static partial class Ultima4DosImporter
{
    private const string CgaSourcePath = "sources/" + Ultima4DosFile.CgaPackId + "/source.json";

    private static bool HasCga(Dictionary<string, byte[]> inputs) => inputs.ContainsKey(Ultima4DosFiles.Cga[0].Name);

    private static IEnumerable<Ultima4DosFile> Files(Dictionary<string, byte[]> inputs) =>
        HasCga(inputs) ? Ultima4DosFiles.All.Concat(Ultima4DosFiles.Cga) : Ultima4DosFiles.All;

    private static PackManifest CgaPack() => new(Ultima4DosFile.CgaPackId,
        [.. Ultima4DosFiles.Cga.Select(file => new ResourceIndex(file.Key, file.ResourcePath))], []);

    private static SourceManifest CgaSources(Dictionary<string, byte[]> inputs) => Sources(inputs, Ultima4DosFiles.Cga);
}
