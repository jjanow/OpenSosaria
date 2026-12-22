using OpenSosaria.Core;

namespace OpenSosaria.Data;

/// <summary>What a data file of the Origin DOS edition holds.</summary>
public enum Ultima3DosFileKind
{
    Map, Dungeon, CombatMap, View, DemoMap, DemoMoves, Party, Roster, Tiles, Font, Picture, WalkFrames, Signature, DungeonArt
}

/// <summary>One run of bytes in a file. Picture runs are kept as one CGA palette index per pixel.</summary>
internal sealed record Ultima3DosField(string Name, int Length, Ultima3DosPixels? Pixels = null)
{
    internal int StoredLength => Pixels?.Count ?? Length;
}

/// <summary>
/// Four-colour pictures packed four pixels to a byte. With <see cref="Interlaced"/>, the even rows of each picture come
/// first, padded to <see cref="BankPadding"/>, and the odd rows after them, as CGA memory holds them.
/// </summary>
internal sealed record Ultima3DosPixels(int Width, int Height, int Pictures, bool Interlaced, int BankPadding = 0)
{
    internal int Count => Width * Height * Pictures;
    private int RowLength => Width / 4;
    internal int EncodedLength => (RowLength * Height + 2 * BankPadding) * Pictures;

    internal byte[] Decode(ReadOnlySpan<byte> source)
    {
        var pixels = new byte[Count];
        for (var row = 0; row < Height * Pictures; row++)
        {
            var bytes = source.Slice(RowOffset(row), RowLength);
            for (var x = 0; x < Width; x++)
                pixels[row * Width + x] = (byte)(bytes[x / 4] >> (6 - x % 4 * 2) & 3);
        }
        return pixels;
    }

    internal byte[] Encode(ReadOnlySpan<byte> pixels)
    {
        var result = new byte[EncodedLength];
        for (var row = 0; row < Height * Pictures; row++)
        for (var x = 0; x < Width; x++)
        {
            var pixel = pixels[row * Width + x];
            if (pixel > 3)
                throw new InvalidDataException("A CGA picture has four colours.");
            result[RowOffset(row) + x / 4] |= (byte)(pixel << (6 - x % 4 * 2));
        }
        return result;
    }

    private int RowOffset(int row)
    {
        if (!Interlaced)
            return row * RowLength;
        var bank = RowLength * Height / 2 + BankPadding;
        var y = row % Height;
        return row / Height * 2 * bank + (y & 1) * bank + y / 2 * RowLength;
    }
}

/// <summary>A data file by its DOS name, and the module resource that holds it.</summary>
internal sealed record Ultima3DosFile(string Name, Ultima3DosFileKind Kind)
{
    internal const string PackId = "dos-retail";

    internal string Id => Name.ToLowerInvariant();
    internal IReadOnlyList<Ultima3DosField> Fields => Ultima3DosFiles.Fields(Kind);
    internal int Length => Fields.Sum(part => part.Length);
    internal bool IsArt => Kind is Ultima3DosFileKind.Tiles or Ultima3DosFileKind.Font or Ultima3DosFileKind.Picture or
        Ultima3DosFileKind.WalkFrames or Ultima3DosFileKind.Signature or Ultima3DosFileKind.DungeonArt;
    internal string Scope => IsArt ? PackId : "module";

    internal string Key => Kind switch
    {
        Ultima3DosFileKind.Map => "map",
        Ultima3DosFileKind.Dungeon => "dungeon",
        Ultima3DosFileKind.CombatMap => "combat-map",
        Ultima3DosFileKind.View => "view",
        Ultima3DosFileKind.DemoMap or Ultima3DosFileKind.DemoMoves => "demo",
        Ultima3DosFileKind.Party or Ultima3DosFileKind.Roster => "save",
        _ => "image"
    } + "/" + (IsArt ? "dos" : "base") + "/" + Path.GetFileNameWithoutExtension(Id);

    internal string ResourcePath => (IsArt ? $"packs/{PackId}/" : "data/") + Key + ".json";

    /// <summary>Splits a file into its fields.</summary>
    internal Dictionary<string, byte[]> Decode(ReadOnlySpan<byte> file)
    {
        if (file.Length != Length)
            throw new InvalidDataException($"{Name} must contain {Length} bytes; found {file.Length}.");
        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var field in Fields)
        {
            var bytes = file[..field.Length];
            result.Add(field.Name, field.Pixels?.Decode(bytes) ?? bytes.ToArray());
            file = file[field.Length..];
        }
        return result;
    }

    /// <summary>Puts the fields back into the bytes of the file.</summary>
    internal byte[] Encode(IReadOnlyDictionary<string, byte[]> resource)
    {
        var result = new byte[Length];
        var offset = 0;
        foreach (var field in Fields)
        {
            if (!resource.TryGetValue(field.Name, out var value) || value is null || value.Length != field.StoredLength)
                throw new InvalidDataException($"Invalid field '{field.Name}' for {Name}.");
            (field.Pixels?.Encode(value) ?? value).CopyTo(result.AsSpan(offset));
            offset += field.Length;
        }
        if (resource.Count != Fields.Count)
            throw new InvalidDataException($"Unexpected fields for {Name}.");
        return result;
    }
}

/// <summary>The data files of the 1987 Origin DOS retail disk and their layouts. See docs/re/ultima3/dos-formats.md.</summary>
internal static class Ultima3DosFiles
{
    internal const string Cells = "cells";
    internal const string PixelsField = "pixels";

    internal static readonly Ultima3DosPixels TilePixels = new(16, 16, 80, Interlaced: true);
    internal static readonly Ultima3DosPixels FontPixels = new(8, 8, 128, Interlaced: true);
    internal static readonly Ultima3DosPixels ScreenPixels = new(320, 200, 1, Interlaced: true, BankPadding: 192);
    internal static readonly Ultima3DosPixels WalkPixels = new(92, 16, 16, Interlaced: false);

    internal static readonly Ultima3DosFile[] All =
    [
        .. Files(Ultima3DosFileKind.Map, "AMBROSIA.ULT BRITISH.ULT DAWN.ULT DEATH.ULT DEVIL.ULT EXODUS.ULT FAWN.ULT " +
            "GREY.ULT LCB.ULT MONTOR-E.ULT MONTOR-W.ULT MOON.ULT SOSARIA.ULT YEW.ULT"),
        .. Files(Ultima3DosFileKind.Dungeon, "DARDIN.ULT FIRE.ULT M.ULT MINE.ULT P.ULT PERINIAN.ULT TIME.ULT"),
        .. Files(Ultima3DosFileKind.CombatMap, "CNFLCT-A.ULT CNFLCT-B.ULT CNFLCT-C.ULT CNFLCT-F.ULT CNFLCT-G.ULT " +
            "CNFLCT-M.ULT CNFLCT-Q.ULT CNFLCT-R.ULT CNFLCT-S.ULT"),
        .. Files(Ultima3DosFileKind.View, "BRAND.IMG FOUNTAIN.IMG SHRINE.IMG TIME.IMG"),
        new("DEMO.ULT", Ultima3DosFileKind.DemoMap),
        new("MOVES.ULT", Ultima3DosFileKind.DemoMoves),
        new("PARTY.ULT", Ultima3DosFileKind.Party),
        new("ROSTER.ULT", Ultima3DosFileKind.Roster),
        new("SHAPES.ULT", Ultima3DosFileKind.Tiles),
        new("CHARSET.ULT", Ultima3DosFileKind.Font),
        .. Files(Ultima3DosFileKind.Picture, "BLANK.IBM EXOD.IBM"),
        new("ANIMATE.DAT", Ultima3DosFileKind.WalkFrames),
        new("NAME.DAT", Ultima3DosFileKind.Signature),
        new("DUNGEON.DAT", Ultima3DosFileKind.DungeonArt)
    ];

    internal static Ultima3DosFile? Find(string name) =>
        Array.Find(All, file => file.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<Ultima3DosFile> Files(Ultima3DosFileKind kind, string names) =>
        names.Split(' ').Select(name => new Ultima3DosFile(name, kind));

    internal static IReadOnlyList<Ultima3DosField> Fields(Ultima3DosFileKind kind) => kind switch
    {
        // Talk is eight word offsets, then the texts. The creature arrays are described with Ultima3Map.
        Ultima3DosFileKind.Map => [new(Cells, 4096), new("talk", 384), new("creatures", 160), new("cycle", 8)],
        Ultima3DosFileKind.Dungeon => [new(Cells, 2048), new("messages", 144)],
        Ultima3DosFileKind.CombatMap => [new(Cells, 121), new("placement", 55)],
        Ultima3DosFileKind.View => [new(Cells, 121)],
        Ultima3DosFileKind.DemoMap => [new(Cells, 114)],
        Ultima3DosFileKind.DemoMoves => [new("positions", 512), new("tiles", 512)],
        Ultima3DosFileKind.Party => [new("header", Ultima3Party.HeaderLength),
            new("members", Ultima3Party.MaximumMembers * Ultima3Character.Length)],
        Ultima3DosFileKind.Roster => [new("characters", 20 * Ultima3Character.Length)],
        Ultima3DosFileKind.Tiles => [Picture(TilePixels)],
        Ultima3DosFileKind.Font => [Picture(FontPixels)],
        Ultima3DosFileKind.Picture => [Picture(ScreenPixels)],
        Ultima3DosFileKind.WalkFrames => [Picture(WalkPixels)],
        Ultima3DosFileKind.Signature => [new("points", 640)],
        // The view's tables follow its entry jump and working bytes. The routine after them is kept only so the file
        // can be verified: nothing reads it.
        Ultima3DosFileKind.DungeonArt => [new("entry", 7), new("right", 32), new("ahead", 32), new("ladders", 172),
            new("chests", 84), new("walls", 512), new("routine", 1027)],
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static Ultima3DosField Picture(Ultima3DosPixels pixels) => new(PixelsField, pixels.EncodedLength, pixels);
}
