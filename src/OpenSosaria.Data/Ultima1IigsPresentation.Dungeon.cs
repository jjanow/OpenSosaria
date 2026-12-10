using System.Text.Json;
using static OpenSosaria.Data.ModuleRules;

namespace OpenSosaria.Data;

public sealed partial class Ultima1IigsPresentation
{
    internal const string DungeonSlot = "dungeon-sprites";
    internal const string DungeonEncoding = "indexed8-untouched255";
    internal const string DungeonRowsSlot = "dungeon-rows";
    internal const string DungeonRowsDoorNear = "doorNear";
    internal const string DungeonRowsDoorFar = "doorFar";
    internal const string DungeonRowsInset = "inset";
    internal const string DungeonRowsNearFloor = "nearFloor";
    internal const string DungeonRowsFarFloor = "farFloor";
    internal const string DungeonRowsDoorTop = "doorTop";
    internal const string DungeonRowsDoorNearRight = "doorNearRight";
    internal const string DungeonRowsDoorFarRight = "doorFarRight";
    internal const string DungeonRowsInsetRight = "insetRight";
    private const int MaximumRowLength = 16;
    private const int MaximumColour = 0xff_ffff;

    private Ultima1IigsDungeonArt ReadDungeon() => resources.Read(GetBinding(DungeonSlot), art =>
    {
        ValidateFields(art, "Apple IIGS dungeon pictures", "encoding", "palette", "spritePalettes", "frames", "data");
        if (ReadString(art, "encoding") != DungeonEncoding)
            throw new InvalidDataException("Invalid Apple IIGS dungeon picture encoding.");
        var palette = ReadColours(RequiredProperty(art, "palette", JsonValueKind.Array));
        var spritePalettes = RequiredProperty(art, "spritePalettes", JsonValueKind.Array).EnumerateArray()
            .Select(ReadColours).ToArray();
        if (spritePalettes.Length != Ultima1IigsDungeon.SpriteCount)
            throw new InvalidDataException("Invalid Apple IIGS dungeon picture count.");

        var boxes = RequiredProperty(art, "frames", JsonValueKind.Array).EnumerateArray().Select(ReadBox).ToArray();
        if (boxes.Length != Ultima1IigsDungeon.SpriteCount * Ultima1IigsDungeon.SpriteDistances)
            throw new InvalidDataException("Invalid Apple IIGS dungeon frame count.");
        var total = boxes.Sum(box => box.Width * box.Height);
        using var file = OpenPackPayload(art);
        if (file.Length != total)
            throw new InvalidDataException("Invalid Apple IIGS dungeon pixel count.");
        var pixels = new byte[total];
        file.ReadExactly(pixels);
        if (pixels.Any(pixel => pixel >= palette.Length && pixel != Ultima1IigsDungeon.Untouched))
            throw new InvalidDataException("Invalid Apple IIGS dungeon palette index.");

        var frames = new Ultima1IigsDungeonFrame[Ultima1IigsDungeon.SpriteCount][];
        var offset = 0;
        for (var sprite = 0; sprite < frames.Length; sprite++)
        {
            frames[sprite] = new Ultima1IigsDungeonFrame[Ultima1IigsDungeon.SpriteDistances];
            for (var size = 0; size < Ultima1IigsDungeon.SpriteDistances; size++)
            {
                var (x, y, width, height) = boxes[sprite * Ultima1IigsDungeon.SpriteDistances + size];
                frames[sprite][size] = new(x, y, width, height, pixels.AsMemory(offset, width * height));
                offset += width * height;
            }
        }
        return new Ultima1IigsDungeonArt(palette, spritePalettes, frames, ReadDungeonRows());
    });

    private Ultima1IigsDungeonRows ReadDungeonRows() => resources.Read(GetBinding(DungeonRowsSlot), rows =>
    {
        ValidateFields(rows, "Apple IIGS dungeon rows", DungeonRowsDoorNear, DungeonRowsDoorFar, DungeonRowsInset,
            DungeonRowsNearFloor, DungeonRowsFarFloor, DungeonRowsDoorTop, DungeonRowsDoorNearRight,
            DungeonRowsDoorFarRight, DungeonRowsInsetRight);
        return new Ultima1IigsDungeonRows(X(DungeonRowsDoorNear), X(DungeonRowsDoorFar), X(DungeonRowsInset),
            Y(DungeonRowsNearFloor), Y(DungeonRowsFarFloor), Y(DungeonRowsDoorTop), X(DungeonRowsDoorNearRight),
            X(DungeonRowsDoorFarRight), X(DungeonRowsInsetRight));

        int[] X(string name) => Row(name, Ultima1IigsDungeon.ViewRight);
        int[] Y(string name) => Row(name, Ultima1IigsDungeon.ViewBottom);
        int[] Row(string name, int maximum)
        {
            var row = RequiredProperty(rows, name, JsonValueKind.Array);
            if (row.GetArrayLength() is 0 or > MaximumRowLength)
                throw new InvalidDataException("Invalid Apple IIGS dungeon row length.");
            return row.EnumerateArray().Select(value => value.ValueKind == JsonValueKind.Number &&
                value.TryGetInt32(out var v) && v >= 0 && v <= maximum ? v :
                throw new InvalidDataException("Invalid Apple IIGS dungeon row value.")).ToArray();
        }
    });

    private static uint[] ReadColours(JsonElement palette)
    {
        if (palette.ValueKind != JsonValueKind.Array || palette.GetArrayLength() != PaletteSize)
            throw new InvalidDataException("Invalid Apple IIGS dungeon palette size.");
        return palette.EnumerateArray().Select(colour => colour.ValueKind == JsonValueKind.Number &&
            colour.TryGetUInt32(out var rgb) && rgb <= MaximumColour ? rgb :
            throw new InvalidDataException("Invalid Apple IIGS dungeon palette colour.")).ToArray();
    }

    private static (int X, int Y, int Width, int Height) ReadBox(JsonElement box)
    {
        if (box.ValueKind != JsonValueKind.Array || box.GetArrayLength() != 4 ||
            !box[0].TryGetInt32(out var x) || !box[1].TryGetInt32(out var y) ||
            !box[2].TryGetInt32(out var width) || !box[3].TryGetInt32(out var height) ||
            x < 0 || y < 0 || width < 0 || height < 0 || (width == 0) != (height == 0) ||
            x + width > Ultima1IigsDungeon.ScreenWidth || y + height > Ultima1IigsDungeon.ScreenHeight)
            throw new InvalidDataException("Invalid Apple IIGS dungeon frame box.");
        return (x, y, width, height);
    }
}
