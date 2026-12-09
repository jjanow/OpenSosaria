using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

/// <summary>One point of a DOS dungeon picture: a move plots the point and sets the pen, a line continues to it.</summary>
public readonly record struct Ultima1DosDungeonStroke(bool Move, sbyte X, sbyte Y);

/// <summary>
/// The edge tables, picture baselines and stroke pictures the DOS program uses to draw the dungeon view,
/// imported from the player's <c>OUT.EXE</c>. See <c>docs/re/ultima1/dos-dungeon-view.md</c>.
/// </summary>
public sealed record Ultima1DosDungeonArt(int[] ColumnInsets, int[] RowInsets, int[] Baselines,
    Ultima1DosDungeonStroke[][] Pictures)
{
    public const int Depths = 6;
    public const int ScaleRows = 5;
    public const int PictureCount = 30;
    internal const string ResourceKey = "vector/dos/dungeon-view";
    internal const string ResourcePath = Ultima1DosAudio.PackDirectory + "dungeon-view.json";
    private const int MaximumStrokes = 512;

    public Ultima1DosDungeonArt Validate()
    {
        if (ColumnInsets.Length != Depths || RowInsets.Length != Depths || Baselines.Length != ScaleRows ||
            Pictures.Length != PictureCount)
            throw new InvalidDataException("Unexpected DOS dungeon table sizes.");
        // Edges stay inside the 304 by 144 view; picture points outside it are clipped when drawn.
        if (ColumnInsets.Any(inset => inset is < 0 or > 144) || RowInsets.Any(inset => inset is < 0 or > 72) ||
            Baselines.Any(row => row is < 8 or > 151))
            throw new InvalidDataException("DOS dungeon tables fall outside the view.");
        if (Pictures.Any(picture => picture.Length > MaximumStrokes || picture.Length > 0 && !picture[0].Move))
            throw new InvalidDataException("Invalid DOS dungeon picture.");
        return this;
    }

    internal static Ultima1DosDungeonArt Read(JsonElement document)
    {
        ValidateFields(document, "DOS dungeon view", "columnInsets", "rowInsets", "baselines", "pictures");
        var pictures = RequiredProperty(document, "pictures", JsonValueKind.Array);
        return new Ultima1DosDungeonArt(Numbers(document, "columnInsets"), Numbers(document, "rowInsets"),
            Numbers(document, "baselines"), pictures.EnumerateArray().Select(ReadPicture).ToArray()).Validate();

        static int[] Numbers(JsonElement document, string name) =>
            RequiredProperty(document, name, JsonValueKind.Array).EnumerateArray().Select(Number).ToArray();

        static Ultima1DosDungeonStroke[] ReadPicture(JsonElement picture)
        {
            if (picture.ValueKind != JsonValueKind.Array || picture.GetArrayLength() > MaximumStrokes)
                throw new InvalidDataException("Invalid DOS dungeon picture.");
            return picture.EnumerateArray().Select(stroke =>
            {
                ValidateFields(stroke, "DOS dungeon stroke", "move", "x", "y");
                var move = stroke.TryGetProperty("move", out var flag) && flag.ValueKind is JsonValueKind.True or JsonValueKind.False
                    ? flag.GetBoolean() : throw new InvalidDataException("Invalid DOS dungeon stroke.");
                return new Ultima1DosDungeonStroke(move, Coordinate(stroke, "x"), Coordinate(stroke, "y"));
            }).ToArray();
        }

        static sbyte Coordinate(JsonElement stroke, string name) =>
            Number(RequiredProperty(stroke, name, JsonValueKind.Number)) is var value and >= sbyte.MinValue and <= sbyte.MaxValue
                ? (sbyte)value : throw new InvalidDataException("Invalid DOS dungeon stroke.");

        static int Number(JsonElement element) => element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var value)
            ? value : throw new InvalidDataException("Invalid DOS dungeon table entry.");
    }
}
