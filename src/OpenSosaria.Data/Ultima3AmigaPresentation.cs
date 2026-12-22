using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

/// <summary>Text at a character cell. An ink is a pattern byte for each bit plane, the lowest plane in the lowest byte.</summary>
public sealed record Ultima3AmigaLabel(int Column, int Row, uint Ink, string Text);
/// <summary>A value of the character page: packed decimal bytes of the record from an offset.</summary>
public sealed record Ultima3AmigaField(int Offset, int Count, int Column, int Row);
/// <summary>A mark or card of the character page, shown when its bit is set.</summary>
public sealed record Ultima3AmigaMark(int Bit, int Column, string Text);

/// <summary>The page that shows everything about one character.</summary>
/// <param name="Lines">Ends of white lines: x and y of both ends.</param>
/// <param name="Exit">The box of the Exit button: left, top, right and bottom.</param>
/// <param name="Words">Names by the kind of letter and the letter of the record, such as "race-H".</param>
public sealed record Ultima3AmigaPage(Ultima3AmigaLabel[] Labels, Ultima3AmigaField[] Fields, int[][] Lines, int[] Exit,
    Ultima3AmigaLabel ExitLabel, Ultima3AmigaMark[] Marks, int MarksRow, Dictionary<string, string> Words, string[] Weapons,
    string[] Armour);

/// <summary>Artwork of Origin's 1986 Amiga edition, decoded from the player's disk.</summary>
/// <param name="Palette">Sixteen colours as 0xRGB.</param>
/// <param name="Tiles">Eighty tiles of four planes, each sixteen rows of two bytes.</param>
/// <param name="Font">128 characters of eight rows, a bit a pixel.</param>
/// <param name="Caps">The two ends of a gap in the frame: four planes of eight rows each.</param>
/// <param name="Picture">The 320 by 200 picture that the title is put together from, a colour a pixel.</param>
/// <param name="Walls">Sixty-four walls and doors of the dungeon view, eight bytes each.</param>
/// <param name="DemoMap">The battle of the view: 19 by 6 tile codes, twice the tile's number.</param>
/// <param name="DemoMoves">Its 512 places and then its 512 tile codes.</param>
public sealed record Ultima3AmigaArt(int[] Palette, byte[] Tiles, byte[] Font, byte[] Caps, byte[] Picture, byte[] Signature,
    byte[] Walls, byte[] DemoMap, byte[] DemoMoves, string DemoTitle, string DemoPrompt, Ultima3AmigaPage Page)
{
    public const int TileCount = 80, TileBytes = 128, CharacterCount = 128, CharacterRows = 8, CapBytes = 32,
        WallCount = 64, WallBytes = 8, DemoCells = 19 * 6, DemoMoveBytes = 1024, PageMarks = 8, WeaponCount = 16, ArmourCount = 8;

    internal void Validate()
    {
        const int columns = 40, rows = 25, width = 320, height = 200, recordBytes = 64;
        if (Palette.Length != 16 || Palette.Any(color => color is < 0 or > 0xFFF) || Tiles.Length != TileCount * TileBytes ||
            Font.Length != CharacterCount * CharacterRows || Caps.Length != 2 * CapBytes || Picture.Length != width * height ||
            Picture.Any(color => color > 15) || Signature.Length == 0 || Signature.Length % 2 != 0 ||
            Walls.Length != WallCount * WallBytes || DemoMap.Length != DemoCells || DemoMoves.Length != DemoMoveBytes)
            throw new InvalidDataException("Invalid Ultima III Amiga artwork.");
        if (Page.Labels.Append(Page.ExitLabel).Any(label => label.Column < 0 || label.Row is < 0 or >= rows ||
                label.Column + label.Text.Length > columns) ||
            Page.Fields.Any(field => field.Offset < 0 || field.Count is < 1 or > 4 || field.Offset + field.Count > recordBytes ||
                field.Column < 0 || field.Column + field.Count * 2 > columns || field.Row is < 0 or >= rows) ||
            Page.Lines.Append(Page.Exit).Any(line => line.Length != 4 || line[0] is < 0 or >= width || line[2] is < 0 or >= width ||
                line[1] is < 0 or >= height || line[3] is < 0 or >= height) ||
            Page.Marks.Length != PageMarks || Page.Marks.Any(mark => mark.Bit is < 0 or > 7 || mark.Column < 0 ||
                mark.Column + mark.Text.Length > columns) || Page.MarksRow is < 0 or > rows - PageMarks / 2 ||
            Page.Weapons.Length != WeaponCount || Page.Armour.Length != ArmourCount ||
            Page.Weapons.Concat(Page.Armour).Any(name => name.Length > columns / 4))
            throw new InvalidDataException("Invalid Ultima III Amiga character page.");
    }
}

/// <summary>An effect: a sample and the period it plays at. Null where a fanfare takes its place.</summary>
public sealed record Ultima3AmigaEffect(string Sample, int Period);
/// <summary>A note of a fanfare: its period, and how many units of the program's delay it sounds and rests.</summary>
public sealed record Ultima3AmigaNote(int Period, int Sounds, int Rests);

/// <summary>Music and effects of the Amiga edition.</summary>
/// <param name="Score">The songs in the form the program's player reads. See docs/re/ultima3/amiga-audio.md.</param>
/// <param name="Voices">What the player's four voices start with, in the order of its own tables.</param>
/// <param name="Periods">The periods of the twelve notes.</param>
/// <param name="Waves">A wave for each octave, from the lowest: 256 signed bytes down to 8.</param>
/// <param name="Samples">Signed eight-bit sounds by name.</param>
/// <param name="Effects">The program's 22 effects by number.</param>
public sealed record Ultima3AmigaAudio(byte[] Score, byte[] Voices, int[] Periods, byte[][] Waves,
    Dictionary<string, byte[]> Samples, Ultima3AmigaEffect?[] Effects, Ultima3AmigaNote[] Conflict, Ultima3AmigaNote[] Victory,
    byte[] DemoSongs)
{
    public const int VoiceBytes = 80, WaveCount = 6, LongestWave = 256, EffectCount = 22, FanfareWave = 3;

    internal void Validate()
    {
        const int shortestPeriod = 113;
        if (Score.Length < 2 || Score[0] == 0 || Voices.Length != VoiceBytes || Periods.Length != 12 ||
            Periods.Any(period => period < shortestPeriod) || Waves.Length != WaveCount ||
            Waves.Where((wave, octave) => wave is null || wave.Length != LongestWave >> octave).Any() ||
            Effects.Length != EffectCount || Effects.Any(effect => effect is not null &&
                (effect.Period < shortestPeriod || !Samples.TryGetValue(effect.Sample, out var sample) || sample is not { Length: > 1 })) ||
            Conflict.Concat(Victory).Any(note => note.Period < shortestPeriod || note.Sounds < 0 || note.Rests < 0) ||
            DemoSongs.Length == 0)
            throw new InvalidDataException("Invalid Ultima III Amiga audio.");
    }
}

/// <summary>Loads the optional Amiga pack of an Ultima III module.</summary>
public static class Ultima3AmigaPresentation
{
    public const string PackId = "amiga-origin";
    internal const string PackDirectory = "packs/" + PackId + "/";
    internal const string PackPath = PackDirectory + "pack.json";
    internal const string ArtKey = "image/amiga/art";
    internal const string ArtPath = PackDirectory + "art.json";
    internal const string AudioKey = "audio/amiga/music-and-effects";
    internal const string AudioPath = PackDirectory + "audio.json";
    internal const string SourcePath = "sources/" + PackId + "/source.json";

    /// <summary>The pack's art and audio, or null when the module was imported without the Amiga disk.</summary>
    public static (Ultima3AmigaArt Art, Ultima3AmigaAudio Audio)? Load(string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        using var manifest = ModulePaths.Open(root, "module.json");
        var resources = ReadJson(manifest, "module", module =>
        {
            var indices = RequiredProperty(module, "presentationPacks", JsonValueKind.Array).EnumerateArray()
                .Where(pack => ReadString(pack, "id") == PackId).ToArray();
            if (indices.Length == 0)
                return null;
            if (indices.Length != 1 || ReadString(indices[0], "path") != PackPath ||
                ReadProfile(module, out _).Id != Ultima3DosModule.Profile)
                throw new InvalidDataException("Invalid Ultima III Amiga pack index.");
            using var packFile = ModulePaths.Open(root, PackPath);
            return ReadJson(packFile, "Amiga pack", pack =>
            {
                ValidateFields(pack, "presentation pack", "sourceSet", "resources", "bindings");
                if (ReadString(pack, "sourceSet") != PackId)
                    throw new InvalidDataException("Invalid Ultima III Amiga source set.");
                return new ModuleResources(root, ReadResourceIndex(pack), PackDirectory);
            });
        });
        if (resources is null)
            return null;
        var art = resources.Read(ArtKey, Deserialize<Ultima3AmigaArt>);
        var audio = resources.Read(AudioKey, Deserialize<Ultima3AmigaAudio>);
        art.Validate();
        audio.Validate();
        return (art, audio);
    }

    private static T Deserialize<T>(JsonElement resource) => resource.Deserialize<T>(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    }) ?? throw new InvalidDataException("Missing Amiga presentation resource.");
}
