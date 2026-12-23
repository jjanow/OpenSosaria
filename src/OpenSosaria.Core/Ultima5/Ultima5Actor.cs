namespace OpenSosaria.Core;

/// <summary>What holds for one in a fight: the third byte of its record.</summary>
[Flags]
public enum Ultima5ActorFlags : byte
{
    None = 0,
    /// <summary>Fights for the other side.</summary>
    Charmed = 1,
    Flees = 2,
    /// <summary>Dragged under by a corpser: not on the field until it comes up again.</summary>
    Swallowed = 4,
    Asleep = 8,
    Unseen = 0x10,
    /// <summary>Dead, but the body still lies there.</summary>
    Gone = 0x20,
    Foe = 0x40,
    Member = 0x80
}

/// <summary>An eight-byte record of one in a fight (ba14). Records 0 to 5 are for members. A record without flags is free.</summary>
public readonly struct Ultima5Actor
{
    public const int Length = 8, Count = 32;
    /// <summary>Turns come every 36 less the dexterity rounds.</summary>
    internal const int SlowestTurn = 36;
    private readonly Memory<byte> record;
    internal Ultima5Actor(Memory<byte> record) => this.record = record;

    /// <summary>A foe's hit points. Members have theirs in <see cref="Ultima5Character"/>.</summary>
    public byte HitPoints { get => record.Span[0]; set => record.Span[0] = value; }
    /// <summary>How well it evades, and how often it has a turn.</summary>
    public byte Dexterity { get => record.Span[1]; set => record.Span[1] = value; }
    public Ultima5ActorFlags Flags { get => (Ultima5ActorFlags)record.Span[2]; set => record.Span[2] = (byte)value; }
    /// <summary>The member's place in the party, or the kind of foe: the entry of <see cref="Ultima5Rules.Foe"/>.</summary>
    public byte Number { get => record.Span[3]; set => record.Span[3] = value; }
    /// <summary>The object that shows it.</summary>
    public byte Thing { get => record.Span[4]; set => record.Span[4] = value; }
    /// <summary>Rounds until its next turn.</summary>
    public byte Wait { get => record.Span[5]; set => record.Span[5] = value; }
    public byte X { get => record.Span[6]; set => record.Span[6] = value; }
    public byte Y { get => record.Span[7]; set => record.Span[7] = value; }

    public bool IsMember => Is(Ultima5ActorFlags.Member);
    public bool IsFoe => Is(Ultima5ActorFlags.Foe);
    public bool IsFree => Flags == Ultima5ActorFlags.None;
    /// <summary>Whether any of the flags is set.</summary>
    public bool Is(Ultima5ActorFlags flags) => (Flags & flags) != 0;

    internal void Set(Ultima5ActorFlags flags) => Flags |= flags;
    internal void Clear(Ultima5ActorFlags flags) => Flags &= ~flags;
    internal void StartWait() => Wait = (byte)(SlowestTurn - Dexterity);
    internal Span<byte> Record => record.Span;
}
