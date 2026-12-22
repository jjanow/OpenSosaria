namespace OpenSosaria.Core;

/// <summary>The party's transport, as the tile number that stands for the party in the view.</summary>
public enum Ultima3Transport : byte { None = 0, Horse = 10, Ship = 11, Whirlpool = 12, Foot = 63 }

/// <summary>What the wind does to a ship. A ship cannot sail in the direction the wind is named after.</summary>
public enum Ultima3Wind : byte { Calm, North, East, South, West }

/// <summary>The view is shown: eleven rows of eleven tile numbers, as they were at that moment.</summary>
public sealed record Ultima3ViewEvent(IReadOnlyList<byte> Tiles) : Ultima3Event;
/// <summary>The view's window is blanked.</summary>
public sealed record Ultima3ClearViewEvent : Ultima3Event;
/// <summary>The view's window changes to its negative, or back.</summary>
public sealed record Ultima3InvertViewEvent : Ultima3Event;
/// <summary>A character's number (0 to 3) changes to its negative, or back.</summary>
public sealed record Ultima3MarkMemberEvent(int Member) : Ultima3Event;
/// <summary>A file of 121 tile numbers replaces the view.</summary>
public sealed record Ultima3PictureEvent(string File) : Ultima3Event;
/// <summary>The gem's plan of the map, or of the dungeon level, fills the view until a key.</summary>
public sealed record Ultima3PlanEvent : Ultima3Event;
/// <summary>The whole screen is blanked and its frame drawn again. The text starts on the bottom line.</summary>
public sealed record Ultima3FrameEvent : Ultima3Event;
/// <summary>Keys typed ahead are forgotten.</summary>
public sealed record Ultima3ForgetKeysEvent : Ultima3Event;

public sealed partial class Ultima3Party
{
    public Ultima3Transport Transport { get => (Ultima3Transport)header[0]; internal set => header[0] = (byte)value; }
    internal Ultima3Place Place { get => (Ultima3Place)header[2]; set => header[2] = (byte)value; }
    /// <summary>Four packed decimal pairs, lowest first.</summary>
    internal Span<byte> MoveDigits => header.AsSpan(3, 4);
    public int Moves => Ultima3Bcd.ToInt(MoveDigits[3]) * 1_000_000 + Ultima3Bcd.ToInt(MoveDigits[2]) * 10_000 +
        Ultima3Bcd.ToInt(MoveDigits[1]) * 100 + Ultima3Bcd.ToInt(MoveDigits[0]);
    /// <summary>How many characters the party was formed with. The dead count.</summary>
    public byte Size { get => header[7]; internal set => header[7] = value; }
    /// <summary>The place in Sosaria that leaving a towne or resuming a game returns to.</summary>
    /// <summary>The party's column in Sosaria, or the one it entered its place from.</summary>
    public byte SosariaX { get => header[8]; internal set => header[8] = value; }
    internal byte SosariaY { get => header[9]; set => header[9] = value; }
    internal Span<byte> RosterNumbers => header.AsSpan(10, MaximumMembers);
    /// <summary>These four add the last letters to the weapon and armour choices.</summary>
    internal bool ExoticWeaponFound { get => header[14] == Seen; set => header[14] = value ? Seen : (byte)0; }
    internal bool ExoticArmourFound { get => header[15] == Seen; set => header[15] = value ? Seen : (byte)0; }
    internal bool DawnWeaponsSeen { get => header[16] == Seen; set => header[16] = value ? Seen : (byte)0; }
    internal bool DawnArmourSeen { get => header[17] == Seen; set => header[17] = value ? Seen : (byte)0; }
    private const byte Seen = 0xFF;
}

public sealed partial class Ultima3Map
{
    private const int TalkOffset = 0x1000, GroundOffset = 0x11A0, ColumnOffset = 0x11C0, RowOffset = 0x11E0,
        FlagsOffset = 0x1200, WhirlpoolOffset = 0x1220, MoonOffset = 0x1224;
    internal const byte Hostile = 0xC0;

    /// <summary>A slot with tile 0 is empty.</summary>
    internal Span<byte> CreatureTiles => data.AsSpan(CreatureOffset, CreatureCount);
    internal Span<byte> CreatureGrounds => data.AsSpan(GroundOffset, CreatureCount);
    internal Span<byte> CreatureX => data.AsSpan(ColumnOffset, CreatureCount);
    internal Span<byte> CreatureY => data.AsSpan(RowOffset, CreatureCount);
    /// <summary>The top two bits say how the creature moves; the rest is the number of its speech, from 1.</summary>
    internal Span<byte> CreatureFlags => data.AsSpan(FlagsOffset, CreatureCount);
    internal ref byte WhirlpoolX => ref data[WhirlpoolOffset];
    internal ref byte WhirlpoolY => ref data[WhirlpoolOffset + 1];
    internal ref byte WhirlpoolDriftX => ref data[WhirlpoolOffset + 2];
    internal ref byte WhirlpoolDriftY => ref data[WhirlpoolOffset + 3];
    internal ref byte Trammel => ref data[MoonOffset];
    internal ref byte Felucca => ref data[MoonOffset + 1];
    internal ref byte TrammelCount => ref data[MoonOffset + 2];
    internal ref byte FeluccaCount => ref data[MoonOffset + 3];

    /// <summary>
    /// Finds a cell as the program addresses it. Coordinates past the edge fall in a neighbouring row, or outside
    /// the map, where there is nothing (-1).
    /// </summary>
    internal static int CellBeyondEdge(byte x, byte y)
    {
        var offset = (y << 6 & 0xFF00) | (byte)((y << 6) + x);
        return offset < CellCount ? offset : -1;
    }

    /// <summary>The last slot that stands on a cell, or -1.</summary>
    internal int FindCreature(byte x, byte y)
    {
        for (var slot = CreatureCount - 1; slot >= 0; slot--)
            if (CreatureTiles[slot] != 0 && CreatureX[slot] == x && CreatureY[slot] == y)
                return slot;
        return -1;
    }

    internal string Speech(int number)
    {
        var talk = data.AsSpan(TalkOffset, CreatureOffset - TalkOffset);
        var pointer = (number - 1) * 2;
        var start = talk[pointer] | talk[pointer + 1] << 8;
        if (start >= talk.Length)
            return "";
        var speech = talk[start..];
        var end = speech.IndexOf((byte)0);
        return System.Text.Encoding.Latin1.GetString(end < 0 ? speech : speech[..end]);
    }
}
