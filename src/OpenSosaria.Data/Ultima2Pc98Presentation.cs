using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

/// <summary>A 32 by 32 tile in the PC-9801's three colour planes, with its preserve mask.</summary>
public sealed record Ultima2Pc98Tile(byte[] Pixels, byte[] PreserveMask);

/// <summary>Artwork decoded from the player's Pony Canyon Program disk.</summary>
public sealed record Ultima2Pc98Art(Ultima2Pc98Tile[] Tiles, Ultima2Pc98Tile[] RedTerrain,
    Ultima2Pc98Tile[] BlueTerrain, byte[] Origin, byte[][] TitleFrames, byte[][] EndingPictures, byte[][] Glyphs,
    byte[][] DungeonPictures, byte[] DeathPicture, string[] Credits, Ultima2Pc98InteriorGeometry InteriorGeometry,
    Ultima2Pc98EndingScene[] EndingScenes, string Presents, string[] CounterLabels, string[] SpaceLabels,
    Ultima2Pc98CollapseText CollapseText,
    byte[][]? CursorFrames = null, byte[][]? PromptArrows = null,
    string[]? Trademarks = null, string? MinaxSight = null)
{
    public const int TileSize = 32;
    public const int ScreenWidth = 640;
    public const int ScreenHeight = 400;
    public const int OriginWidth = 440;
    public const int OriginHeight = 179;
    public const int GlyphSize = 16;
    public const int MessageColumns = 29;
    public const int DungeonPictureSize = 64;
    public const int DeathWidth = 176;
    public const int DeathHeight = 249;

    public Ultima2Pc98Tile Tile(int index, int terrainBank = 0) => terrainBank switch
    {
        1 when index < RedTerrain.Length => RedTerrain[index],
        2 when index < BlueTerrain.Length => BlueTerrain[index],
        _ => Tiles[index]
    };

    /// <summary>Returns the alphanumeric glyph in the original italic character set, if present.</summary>
    public byte[]? Glyph(char character) => character switch
    {
        >= '0' and <= '9' => Glyphs[character - '0'],
        >= 'A' and <= 'Z' => Glyphs[10 + character - 'A'],
        >= 'a' and <= 'z' => Glyphs[36 + character - 'a'],
        _ => null
    };

    internal void Validate()
    {
        ValidateTiles(Tiles, 115);
        ValidateTiles(RedTerrain, 13);
        ValidateTiles(BlueTerrain, 13);
        ValidatePixels(Origin, OriginWidth * OriginHeight, 1);
        ValidateFrames(TitleFrames, 7, ScreenWidth * ScreenHeight, 7);
        ValidateFrames(EndingPictures, 5, ScreenWidth * ScreenHeight, 7);
        ValidateFrames(Glyphs, 63, GlyphSize * GlyphSize, 1);
        ValidateFrames(DungeonPictures, 26, DungeonPictureSize * DungeonPictureSize, 7);
        ValidatePixels(DeathPicture, DeathWidth * DeathHeight, 7);
        if (Credits.Length != 7 || Credits.Any(line => string.IsNullOrWhiteSpace(line) || line.Length > 40 ||
            line.Any(character => character is < ' ' or > '~')))
            throw new InvalidDataException("Invalid PC-9801 credit lines.");
        if (string.IsNullOrWhiteSpace(Presents) || Presents.Length > 20 || CounterLabels.Length != 4 ||
            SpaceLabels.Length != 4 || CounterLabels.Concat(SpaceLabels).Any(label => label is null || label.Length != 5))
            throw new InvalidDataException("Invalid PC-9801 display labels.");
        if (Trademarks is not null && (Trademarks.Length != 4 || Trademarks.Any(line =>
            string.IsNullOrWhiteSpace(line) || line.Length > 40)))
            throw new InvalidDataException("Invalid PC-9801 trademark lines.");
        InteriorGeometry.Validate();
        if (CursorFrames is not null)
            ValidateFrames(CursorFrames, 4, GlyphSize * GlyphSize, 7);
        if (PromptArrows is not null)
            ValidateFrames(PromptArrows, 2, GlyphSize * GlyphSize, 7);
        if (EndingScenes.Length != 11 || EndingScenes.Any(scene => scene is null ||
            (uint)scene.PictureIndex >= EndingPictures.Length || scene.Captions.Any(caption => caption is null ||
                caption.X < 0 || caption.Y < 0 || caption.Y + GlyphSize > ScreenHeight ||
                string.IsNullOrEmpty(caption.Text) || caption.X + caption.Text.Length * GlyphSize > ScreenWidth)))
            throw new InvalidDataException("Invalid PC-9801 ending scene.");
        if (MinaxSight is not null && (string.IsNullOrWhiteSpace(MinaxSight) ||
            MinaxSight.Split('\r').Any(line => line.Length > MessageColumns)))
            throw new InvalidDataException("Invalid PC-9801 message about Minax.");
        if (new[] { CollapseText.Message, CollapseText.ContinuePrompt }.Any(text =>
            string.IsNullOrWhiteSpace(text) || text.Length > MessageColumns))
            throw new InvalidDataException("Invalid PC-9801 ending message.");
    }

    private static void ValidateTiles(Ultima2Pc98Tile[] tiles, int count)
    {
        if (tiles.Length != count || tiles.Any(tile => tile is null))
            throw new InvalidDataException("Invalid PC-9801 tile bank.");
        foreach (var tile in tiles)
        {
            ValidatePixels(tile.Pixels, TileSize * TileSize, 7);
            ValidatePixels(tile.PreserveMask, TileSize * TileSize, 1);
        }
    }

    private static void ValidateFrames(byte[][] frames, int count, int size, byte maximum)
    {
        if (frames.Length != count)
            throw new InvalidDataException("Invalid PC-9801 picture count.");
        foreach (var pixels in frames)
            ValidatePixels(pixels, size, maximum);
    }

    private static void ValidatePixels(byte[] pixels, int size, byte maximum)
    {
        if (pixels is null || pixels.Length != size || pixels.Any(pixel => pixel > maximum))
            throw new InvalidDataException("Invalid PC-9801 indexed image.");
    }
}

public static class Ultima2Pc98Presentation
{
    public const string PackId = "pc98-pony-canyon";
    internal const string PackDirectory = "packs/" + PackId + "/";
    internal const string PackPath = PackDirectory + "pack.json";
    internal const string ArtKey = "image/pc98/art";
    internal const string ArtPath = PackDirectory + "art.json";
    internal const string MusicKey = "audio/pc98/music";
    internal const string MusicPath = PackDirectory + "music.json";
    internal const string SourcePath = "sources/" + PackId + "/source.json";

    public static Ultima2Pc98Art? Load(string directory)
    {
        var art = Resources(directory)?.Read(ArtKey, Deserialize<Ultima2Pc98Art>);
        art?.Validate();
        return art;
    }

    public static Ultima2Pc98Music? LoadMusic(string directory)
    {
        var music = Resources(directory)?.Read(MusicKey, Deserialize<Ultima2Pc98Music>);
        music?.Validate();
        return music;
    }

    private static ModuleResources? Resources(string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        using var manifest = ModulePaths.Open(root, "module.json");
        return ReadJson(manifest, "module", module =>
        {
            var indices = RequiredProperty(module, "presentationPacks", JsonValueKind.Array)
                .EnumerateArray().Where(pack => ReadString(pack, "id") == PackId).ToArray();
            if (indices.Length == 0)
                return null;
            if (indices.Length != 1 || ReadString(indices[0], "path") != PackPath ||
                ReadProfile(module, out _).Id != Core.RulesProfile.Ultima2DosRetailId)
                throw new InvalidDataException("Invalid Ultima II PC-9801 pack index.");
            using var packFile = ModulePaths.Open(root, PackPath);
            return ReadJson(packFile, "PC-9801 pack", pack =>
            {
                ValidateFields(pack, "presentation pack", "sourceSet", "resources", "bindings");
                if (ReadString(pack, "sourceSet") != PackId)
                    throw new InvalidDataException("Invalid Ultima II PC-9801 source set.");
                return new ModuleResources(root, ReadResourceIndex(pack), PackDirectory);
            });
        });
    }

    private static T Deserialize<T>(JsonElement resource) => resource.Deserialize<T>(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    }) ?? throw new InvalidDataException("Missing PC-9801 presentation resource.");
}
