using System.Security.Cryptography;
using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima2DosModule;
using static OpenSosaria.Importer.RetailModuleFiles;
using static OpenSosaria.Importer.Ultima2DosEncoding;
using Index = OpenSosaria.Importer.RetailModuleFiles.Index;

namespace OpenSosaria.Importer;

/// <summary>Imports data from the three extracted 1983 Sierra IBM DOS retail disks.</summary>
public static partial class Ultima2DosImporter
{
    private const string Release = "sierra-1983-retail";
    private const string Adapter = "ultima2-dos-retail-files-v1";
    private const string Version = "1.0.0";
    private const string ProgramBank = "program-master";
    private const string PlayerMasterBank = "player-master", GalacticBank = "galactic";
    private const string ProgramName = "ULTIMAII.COM";
    private const int ProgramLength = 35211;
    private const string ProgramHash = "c355820a9c1f6b01c82548d105105f258c7f9b0c91aa9d129036e7c45aaab9d8";
    private const int EarthTimeDoorsProgramOffset = 0x25E6;
    private const int TrailerBytes = Ultima2DosSave.TrailerLength;

    private static readonly Ultima1DosGraphics.Layout Cga =
        new(Ultima1DosGraphics.Storage.CgaTitle, PictureWidth, PictureHeight);

    private static readonly FileLayout[] Catalog =
    [
        .. new[] { "PICDNG", "PICDRA", "PICMIN", "PICOUT", "PICSPA", "PICTWN" }
            .Select(name => new FileLayout(ProgramBank, name, PictureKey(name), Kind.Picture, PictureBankBytes * 2,
                name == "PICDRA" ? TrailerBytes : 0)),
        .. MapFiles(Ultima2DosDisk.PlayerMaster,
            "00 03 10 11 15 20 21 22 23 24 25 30 31 32 33 34 35 40 41 45",
            "03 11 21 22 23 31 32 33 41"),
        .. MapFiles(Ultima2DosDisk.Galactic,
            "10 15 20 30 32 40 41 44 45 50 60 61 70 71 80 81 82 85 90 92 93",
            "32 41 61 71 81 82 92 93"),
        new(PlayerMasterBank, "MONSTERS", MonsterKey, Kind.Monsters, Ultima2DosMonsterArt.Length, TrailerBytes),
        new(PlayerMasterBank, "PLAYER", PlayerKey, Kind.Player, Ultima2DosSave.PayloadLength, TrailerBytes)
    ];

    private static readonly Dictionary<string, FileLayout> Layouts = Catalog.ToDictionary(file => file.Id);
    private static readonly ModuleManifest Manifest = new(1, Profile, "ultima2", Profile, "en",
        IndexFor(Catalog.Where(file => file.Scope == "module")), [new Index(PackId, PackPath)],
        [new Index("rules", SourcePath)], PackId);
    private static readonly ModuleManifest ManifestWithTimeDoors = Manifest with
    {
        Resources = [.. Manifest.Resources, new ResourceIndex(TimeDoorsKey, TimeDoorsPath)]
    };
    private static readonly ModuleManifest ManifestWithMerchants = ManifestWithTimeDoors with
    {
        Resources = [.. ManifestWithTimeDoors.Resources, new ResourceIndex(MerchantTextKey, MerchantTextPath)]
    };
    private static readonly ModuleManifest ManifestWithSettlementText = ManifestWithMerchants with
    {
        Resources = [.. ManifestWithMerchants.Resources, new ResourceIndex(SettlementTextKey, SettlementTextPath)]
    };
    private static readonly ModuleManifest ManifestWithCombatText = ManifestWithSettlementText with
    {
        Resources = [.. ManifestWithSettlementText.Resources, new ResourceIndex(CombatTextKey, CombatTextPath)]
    };
    private static readonly ModuleManifest ManifestWithExchangeText = ManifestWithCombatText with
    {
        Resources = [.. ManifestWithCombatText.Resources, new ResourceIndex(ExchangeTextKey, ExchangeTextPath)]
    };
    private static readonly ModuleManifest ManifestWithStealText = ManifestWithExchangeText with
    {
        Resources = [.. ManifestWithExchangeText.Resources, new ResourceIndex(StealTextKey, StealTextPath)]
    };
    private static readonly ModuleManifest ManifestWithEndingText = ManifestWithStealText with
    {
        Resources = [.. ManifestWithStealText.Resources, new ResourceIndex(EndingTextKey, EndingTextPath)]
    };
    private static readonly ModuleManifest ManifestWithVehicleText = ManifestWithEndingText with
    {
        Resources = [.. ManifestWithEndingText.Resources, new ResourceIndex(VehicleTextKey, VehicleTextPath)]
    };
    private static readonly ModuleManifest ManifestWithSpaceRules = ManifestWithVehicleText with
    {
        Resources = [.. ManifestWithVehicleText.Resources, new ResourceIndex(SpaceRulesKey, SpaceRulesPath)]
    };
    private static readonly ModuleManifest ManifestWithInteriorText = ManifestWithSpaceRules with
    {
        Resources = [.. ManifestWithSpaceRules.Resources, new ResourceIndex(InteriorTextKey, InteriorTextPath)]
    };
    private static readonly ModuleManifest ManifestWithSharedText = ManifestWithInteriorText with
    {
        Resources = [.. ManifestWithInteriorText.Resources, new ResourceIndex(SharedTextKey, SharedTextPath)]
    };
    private static readonly PackManifest Pack = new("rules", IndexFor(Catalog.Where(file => file.Scope == PackId)),
        new Dictionary<string, string>());
    private static readonly PackManifest PackWithSurfaceTiles = Pack with
    {
        Resources = [.. Pack.Resources, new ResourceIndex(SurfaceTilesKey, SurfaceTilesPath)]
    };
    private static readonly PackManifest PackWithInteriorGeometry = PackWithSurfaceTiles with
    {
        Resources = [.. PackWithSurfaceTiles.Resources, new ResourceIndex(InteriorGeometryKey, InteriorGeometryPath)]
    };
    private static readonly PackManifest PackWithHitMark = PackWithInteriorGeometry with
    {
        Resources = [.. PackWithInteriorGeometry.Resources, new ResourceIndex(HitMarkKey, HitMarkPath)]
    };

    public static void Import(string programMaster, string playerMaster, string galactic, string moduleDirectory,
        string? pc98ProgramDirectory = null)
    {
        var inputs = ReadInputs(programMaster, playerMaster, galactic, out var program);
        var output = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var blocks = new List<Block>(Catalog.Length);
        foreach (var file in Catalog)
        {
            var bytes = inputs[file.Id];
            try
            {
                Decode(file, bytes.AsSpan(0, file.PayloadLength).ToArray(), output);
                if (file.TrailerLength > 0)
                    output.Add(file.TrailerPath, bytes[file.PayloadLength..]);
            }
            catch (InvalidDataException exception)
            {
                throw new InvalidDataException($"{file.InputName}: {exception.Message}", exception);
            }
            blocks.Add(new(file.Id, bytes.Length, Hash(bytes), file.Recipe()));
        }

        output.Add(SourcePath, Json(new SourceManifest("dos", Release, Adapter, Version, InputIndex(), blocks.ToArray())));
        output.Add(PackPath, Json(PackWithHitMark));
        output.Add(SurfaceTilesPath, Json(DecodeSurfaceTiles(program)));
        output.Add(InteriorGeometryPath, Json(DecodeInteriorGeometry(program)));
        output.Add(HitMarkPath, Json(DecodeHitMark(program)));
        output.Add(TimeDoorsPath, Json(DecodeTimeDoors(program)));
        output.Add(MerchantTextPath, Json(DecodeMerchantText(program)));
        output.Add(SettlementTextPath, Json(DecodeSettlementText(program)));
        output.Add(CombatTextPath, Json(DecodeCombatText(program)));
        output.Add(ExchangeTextPath, Json(DecodeExchangeText(program)));
        output.Add(StealTextPath, Json(DecodeStealText(program)));
        output.Add(EndingTextPath, Json(DecodeEndingText(program)));
        output.Add(VehicleTextPath, Json(DecodeVehicleText(program)));
        output.Add(SpaceRulesPath, Json(DecodeSpaceRules(program)));
        output.Add(InteriorTextPath, Json(DecodeInteriorText(program)));
        output.Add(SharedTextPath, Json(DecodeSharedText(program)));
        if (pc98ProgramDirectory is not null)
            Ultima2Pc98Pack.Export(pc98ProgramDirectory, output);
        output.Add(ManifestPath, Json(WithPc98Pack(ManifestWithSharedText, pc98ProgramDirectory is not null)));
        new RetailModuleFiles(moduleDirectory).Write(output);
    }

    /// <summary>Rebuilds every declared data file, indexed by disk-qualified block ID.</summary>
    public static IReadOnlyDictionary<string, byte[]> Rebuild(string moduleDirectory) => Rebuild(moduleDirectory, null);

    private static IReadOnlyDictionary<string, byte[]> Rebuild(string moduleDirectory,
        Dictionary<string, byte[]>? originals)
    {
        var files = new RetailModuleFiles(moduleDirectory);
        var module = Ultima2DosModule.Load(moduleDirectory);
        var manifest = module.HasSharedText ? ManifestWithSharedText : module.HasInteriorText ? ManifestWithInteriorText : module.HasSpaceRules ? ManifestWithSpaceRules : module.HasVehicleText ? ManifestWithVehicleText : module.HasEndingText ? ManifestWithEndingText :
            module.HasStealText ? ManifestWithStealText : module.HasExchangeText ? ManifestWithExchangeText :
            module.HasCombatText ? ManifestWithCombatText :
            module.HasSettlementText ? ManifestWithSettlementText :
            module.HasMerchantText ? ManifestWithMerchants : module.HasTimeDoors ? ManifestWithTimeDoors : Manifest;
        var hasPc98 = Ultima2Pc98Presentation.Load(moduleDirectory) is not null;
        RequireJson(files.ReadJson<ModuleManifest>(ManifestPath), WithPc98Pack(manifest, hasPc98), "module manifest");
        if (module.HasTimeDoors)
            module.TimeDoors();
        module.MerchantText();
        module.SettlementText();
        module.CombatText();
        module.ExchangeText();
        module.StealText();
        module.EndingText();
        module.VehicleText();
        module.SpaceRules();
        module.InteriorText();
        module.SharedText();
        if (module.HasSurfaceTiles)
            module.SurfaceTiles();
        module.InteriorGeometry();
        module.HitMark();
        RequireJson(files.ReadJson<PackManifest>(PackPath), module.HasHitMark ? PackWithHitMark : module.HasInteriorGeometry ? PackWithInteriorGeometry :
            module.HasSurfaceTiles ? PackWithSurfaceTiles : Pack, "DOS pack");
        var sources = files.ReadJson<SourceManifest>(SourcePath);
        if (sources is not { Platform: "dos", Release: Release, Adapter: Adapter, ImporterVersion: Version } ||
            sources.Blocks.Length != Catalog.Length)
            throw new InvalidDataException("Invalid Ultima II DOS source manifest.");
        RequireJson(sources.Inputs, InputIndex(), "source input index");

        var rebuilt = RetailReconstruction.Build(files, sources, Cga.Length + TrailerBytes, Encode, ValidateBlock);
        foreach (var block in sources.Blocks)
        {
            var bytes = rebuilt[block.Id];
            if (originals is not null)
            {
                var expected = originals[block.Id];
                var difference = expected.AsSpan().CommonPrefixLength(bytes);
                if (difference != expected.Length)
                    throw new InvalidDataException($"rules/{block.Id}: reconstructed bytes differ at offset {difference}.");
            }
            if (Hash(bytes) != block.Sha256)
                throw new InvalidDataException($"rules/{block.Id}: reconstructed SHA-256 does not match the source manifest.");
        }
        return rebuilt;

        void Encode(Block block, Part part, Span<byte> destination)
        {
            var file = Layouts[block.Id];
            switch (file.Type)
            {
                case Kind.Map:
                    module.Map(file.Map).Cells.CopyTo(destination);
                    break;
                case Kind.Actors:
                    EncodeActors(module.Actors(file.Map), destination);
                    break;
                case Kind.Dialogue:
                    EncodeDialogue(module.Dialogue(file.Map) ??
                        throw new InvalidDataException($"Missing dialogue {file.InputName}."), destination);
                    break;
                case Kind.Player:
                    module.PlayerMaster().Payload.CopyTo(destination);
                    break;
                case Kind.Monsters:
                    EncodeMonsters(module.MonsterGraphics(), destination);
                    break;
                case Kind.Picture:
                    Cga.Encode(module.Picture(file.Name).Pixels.Span, destination);
                    var padding = files.ReadJson<byte[]>(part.Metadata!);
                    if (padding.Length != PictureBankGap * 2)
                        throw new InvalidDataException($"Invalid CGA bank padding in {file.InputName}.");
                    padding.AsSpan(0, PictureBankGap).CopyTo(destination[PictureBankUsed..]);
                    padding.AsSpan(PictureBankGap).CopyTo(destination[(PictureBankBytes + PictureBankUsed)..]);
                    break;
            }
        }

        static void ValidateBlock(Block block)
        {
            if (!Layouts.TryGetValue(block.Id, out var file) || block.Length != file.Length)
                throw new InvalidDataException($"Invalid source block '{block.Id}'.");
            RequireJson(block.Parts, file.Recipe(), $"recipe for {block.Id}");
        }
    }

    public static IReadOnlyList<BlockVerification> Verify(string programMaster, string playerMaster, string galactic,
        string moduleDirectory, string? pc98ProgramDirectory = null)
    {
        var originals = ReadInputs(programMaster, playerMaster, galactic, out var program);
        var rebuilt = Rebuild(moduleDirectory, originals);
        var module = Ultima2DosModule.Load(moduleDirectory);
        if (module.HasTimeDoors)
            RequireJson(module.TimeDoors(), DecodeTimeDoors(program), "Earth time-door locations");
        if (module.HasMerchantText)
            RequireJson(module.MerchantText(), DecodeMerchantText(program), "settlement merchant text");
        if (module.HasSettlementText)
        {
            var actual = module.SettlementText()!;
            var expected = DecodeSettlementText(program);
            if (!actual.ContainsKey("TransactPrompt"))
                expected.Remove("TransactPrompt");
            RequireJson(actual, expected, "settlement actor text");
        }
        if (module.HasCombatText)
            RequireJson(module.CombatText(), DecodeCombatText(program), "surface combat text");
        if (module.HasExchangeText)
            RequireJson(module.ExchangeText(), DecodeExchangeText(program), "surface exchange text");
        if (module.HasStealText)
            RequireJson(module.StealText(), DecodeStealText(program), "surface Steal text");
        if (module.HasEndingText)
            RequireJson(module.EndingText(), DecodeEndingText(program), "ending text");
        if (module.HasVehicleText)
            RequireJson(module.VehicleText(), DecodeVehicleText(program), "surface vehicle text");
        if (module.HasSpaceRules)
            RequireJson(module.SpaceRules(), DecodeSpaceRules(program), "space travel data");
        if (module.HasInteriorText)
            RequireJson(module.InteriorText(), DecodeInteriorText(program), "interior text");
        if (module.HasSharedText)
        {
            var actual = module.SharedText()!;
            var expected = DecodeSharedText(program);
            if (!actual.HasEventText)
                foreach (var key in Ultima2DosSharedText.EventKeys)
                    expected.Lines.Remove(key);
            if (!actual.HasTitleCards)
                foreach (var key in Ultima2DosSharedText.TitleCardKeys)
                    expected.Startup.Remove(key);
            if (!actual.HasHudText)
                foreach (var key in Ultima2DosSharedText.HudKeys)
                    expected.Status.Remove(key);
            if (!actual.HasCommandWindowText)
                foreach (var key in Ultima2DosSharedText.CommandWindowKeys)
                    expected.Status.Remove(key);
            RequireJson(actual, expected, "shared command and status text");
        }
        if (module.HasSurfaceTiles)
            RequireJson(module.SurfaceTiles(), DecodeSurfaceTiles(program), "surface tile pixels");
        if (module.HasInteriorGeometry)
            RequireJson(module.InteriorGeometry(), DecodeInteriorGeometry(program), "interior geometry");
        if (module.HitMark() is { } hitMark)
            RequireJson(hitMark, DecodeHitMark(program), "hit mark");
        var hasPc98 = Ultima2Pc98Presentation.Load(moduleDirectory) is not null;
        if (hasPc98 != (pc98ProgramDirectory is not null))
            throw new InvalidDataException("Supply the PC-9801 Program directory when verifying a module with that pack.");
        var results = Catalog.Select(file => new BlockVerification(file.Id, rebuilt[file.Id].Length,
            file.TrailerLength > 0 || file.Type is Kind.Picture or Kind.Monsters)).ToList();
        if (pc98ProgramDirectory is not null)
            results.AddRange(Ultima2Pc98Pack.Verify(pc98ProgramDirectory, moduleDirectory));
        return results;
    }

    private static ModuleManifest WithPc98Pack(ModuleManifest manifest, bool hasPc98) => hasPc98 ? manifest with
    {
        PresentationPacks = [.. manifest.PresentationPacks, Ultima2Pc98Pack.PackIndex],
        SourceSets = [.. manifest.SourceSets, Ultima2Pc98Pack.SourceIndex]
    } : manifest;

    public sealed record BlockVerification(string Id, int Length, bool ContainsOpaqueRanges)
    {
        public string SourceSet { get; init; } = "rules";
    }

    private static void Decode(FileLayout file, byte[] payload, Dictionary<string, byte[]> output)
    {
        switch (file.Type)
        {
            case Kind.Map:
                output.Add(file.ResourcePath, Json(DecodeMap(file.Map, payload)));
                break;
            case Kind.Actors:
                output.Add(file.ResourcePath, Json(DecodeActors(payload)));
                break;
            case Kind.Dialogue:
                output.Add(file.ResourcePath, Json(DecodeDialogue(payload)));
                break;
            case Kind.Player:
                output.Add(file.ResourcePath, Json(payload));
                break;
            case Kind.Monsters:
                output.Add(file.ResourcePath, Json(DecodeMonsters(payload)));
                break;
            case Kind.Picture:
                var pixels = file.ResourcePath[..^".json".Length] + ".bin";
                output.Add(file.ResourcePath, Json(new ImageResource(Cga.Encoding, Cga.Width, Cga.Height, 1, 1, pixels)));
                output.Add(pixels, Cga.Decode(payload));
                output.Add(file.PaddingPath, Json<byte[]>(
                    [.. payload.AsSpan(PictureBankUsed, PictureBankGap),
                     .. payload.AsSpan(PictureBankBytes + PictureBankUsed, PictureBankGap)]));
                break;
        }
    }

    private static Ultima2DosTimeDoor[][] DecodeTimeDoors(byte[] program)
    {
        var eras = new Ultima2DosTimeDoor[EarthEraCount][];
        var offset = EarthTimeDoorsProgramOffset;
        for (var era = 0; era < eras.Length; era++)
        {
            var doors = new Ultima2DosTimeDoor[TimeDoorsPerEra];
            for (var index = 0; index < doors.Length; index++)
            {
                doors[index] = new Ultima2DosTimeDoor(program[offset], program[offset + 1]);
                offset += 2;
            }
            eras[era] = doors;
        }
        return eras;
    }

    /// <summary>Whether a folder has the names of a disk's files.</summary>
    internal static bool HoldsPlayerMaster(IReadOnlySet<string> names) => Holds(PlayerMasterBank, names);
    internal static bool HoldsGalactic(IReadOnlySet<string> names) => Holds(GalacticBank, names);
    private static bool Holds(string bank, IReadOnlySet<string> names) =>
        Catalog.Where(file => file.Bank == bank).All(file => names.Contains(file.Name));

    /// <summary>Refuse a folder that does not hold the disk of the retail edition.</summary>
    internal static void CheckProgram(string directory)
    {
        var disk = ReadDirectory(directory);
        ReadProgram(disk);
        ReadDisk(disk, ProgramBank);
    }

    internal static void CheckPlayerMaster(string directory) => ReadDisk(ReadDirectory(directory), PlayerMasterBank);
    internal static void CheckGalactic(string directory) => ReadDisk(ReadDirectory(directory), GalacticBank);

    private static Dictionary<string, byte[]> ReadInputs(string programMaster, string playerMaster, string galactic,
        out byte[] program)
    {
        var programDisk = ReadDirectory(programMaster);
        program = ReadProgram(programDisk);
        return ReadDisk(programDisk, ProgramBank).Concat(ReadDisk(ReadDirectory(playerMaster), PlayerMasterBank))
            .Concat(ReadDisk(ReadDirectory(galactic), GalacticBank)).ToDictionary();
    }

    private static byte[] ReadProgram(ILookup<string, string> disk)
    {
        var program = ReadFile(disk, ProgramBank, ProgramName, ProgramLength);
        return Hash(program) == ProgramHash ? program :
            throw new InvalidDataException("Program Master ULTIMAII.COM does not match the 1983 Sierra IBM DOS retail edition.");
    }

    private static List<KeyValuePair<string, byte[]>> ReadDisk(ILookup<string, string> disk, string bank) =>
        [.. Catalog.Where(file => file.Bank == bank).Select(file => KeyValuePair.Create(file.Id, ReadFile(disk, bank, file.Name, file.Length)))];

    private static ILookup<string, string> ReadDirectory(string path) =>
        Directory.EnumerateFiles(path).ToLookup(file => Path.GetFileName(file), StringComparer.OrdinalIgnoreCase);

    private static byte[] ReadFile(ILookup<string, string> disk, string bank, string name, int length)
    {
        var paths = disk[name].ToArray();
        if (paths.Length != 1)
            throw new InvalidDataException($"Expected one {bank}/{name}; found {paths.Length}.");
        using var input = File.OpenRead(paths[0]);
        if (input.Length != length)
            throw new InvalidDataException($"{bank}/{name} must contain {length} bytes; found {input.Length}.");
        var bytes = new byte[length];
        input.ReadExactly(bytes);
        return bytes;
    }

    private static IEnumerable<FileLayout> MapFiles(Ultima2DosDisk disk, string maps, string talks)
    {
        var dialogue = talks.Split(' ').ToHashSet(StringComparer.Ordinal);
        foreach (var selector in maps.Split(' '))
        {
            var map = new Ultima2DosMapId(disk, selector[0] - '0', selector[1] - '0');
            yield return new(map.Bank, "MAPX" + selector, map.Key("map"), Kind.Map, MapBytes, TrailerBytes, map);
            yield return new(map.Bank, "MONX" + selector, map.Key("actor-table"), Kind.Actors, ActorBytes, TrailerBytes, map);
            if (dialogue.Contains(selector))
                yield return new(map.Bank, "TLKX" + selector, map.Key("string-table"), Kind.Dialogue, DialogueBytes, TrailerBytes, map);
        }
    }

    private static ResourceIndex[] IndexFor(IEnumerable<FileLayout> files) =>
        files.Select(file => new ResourceIndex(file.Key, file.ResourcePath)).ToArray();

    private static Input[] InputIndex() => Catalog.Select(file => new Input(file.InputName, file.Id)).ToArray();

    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static void RequireJson<T>(T actual, T expected, string name)
    {
        if (!Json(actual).AsSpan().SequenceEqual(Json(expected)))
            throw new InvalidDataException($"Unexpected Ultima II DOS {name}.");
    }

    private enum Kind { Picture, Map, Actors, Dialogue, Monsters, Player }

    private sealed record FileLayout(string Bank, string Name, string Key, Kind Type, int PayloadLength, int TrailerLength,
        Ultima2DosMapId Map = default)
    {
        public string InputName => $"{Bank}/{Name}";
        public string Id => $"{Bank}/{Name.ToLowerInvariant()}";
        public string TrailerPath => $"{SourceDirectory}trailers/{Id}.bin";
        public string PaddingPath => $"{SourceDirectory}padding/{Id}.json";
        public string Scope => Type is Kind.Picture or Kind.Monsters ? PackId : "module";
        public string ResourcePath => (Scope == PackId ? PackDirectory : "data/") + Key + ".json";
        public int Length => PayloadLength + TrailerLength;

        public Part[] Recipe()
        {
            var payload = new Part("encode", PayloadLength, Codec: Type.ToString().ToLowerInvariant() + "-v1",
                Scope: Scope, Resources: [Key], Blocks: [], Metadata: Type == Kind.Picture ? PaddingPath : null);
            return TrailerLength == 0 ? [payload] : [payload, new Part("raw", TrailerLength, Path: TrailerPath)];
        }
    }

    private sealed record PackManifest(string SourceSet, ResourceIndex[] Resources, Dictionary<string, string> Bindings);
}
