using System.Buffers.Binary;

namespace OpenSosaria.Core;

/// <summary>One 32-byte character record of a saved game.</summary>
public sealed class Ultima5Character
{
    public const int Length = 32, NameLength = 9;
    public const byte Good = (byte)'G', Poisoned = (byte)'P', Asleep = (byte)'S', Dead = (byte)'D', Empty = 0xFF;
    private readonly Memory<byte> record;

    internal Ultima5Character(Memory<byte> record) => this.record = record;

    public string Name
    {
        get
        {
            var bytes = record.Span[..NameLength];
            var end = bytes.IndexOf((byte)0);
            return System.Text.Encoding.Latin1.GetString(end < 0 ? bytes : bytes[..end]);
        }
    }

    /// <summary>The font character for the sex, 0B or 0C.</summary>
    public byte Sex { get => record.Span[9]; set => record.Span[9] = value; }
    /// <summary>A, B, F or M for avatar, bard, fighter and mage. Other letters come from Ultima IV.</summary>
    public byte Profession { get => record.Span[10]; set => record.Span[10] = value; }
    public byte Status { get => record.Span[11]; set => record.Span[11] = value; }
    public byte Strength { get => record.Span[12]; set => record.Span[12] = value; }
    public byte Dexterity { get => record.Span[13]; set => record.Span[13] = value; }
    public byte Intelligence { get => record.Span[14]; set => record.Span[14] = value; }
    public byte MagicPoints { get => record.Span[15]; set => record.Span[15] = value; }
    public short HitPoints { get => Word(16); set => Word(16, value); }
    public short MaximumHitPoints { get => Word(18); set => Word(18, value); }
    public ushort Experience { get => (ushort)Word(20); set => Word(20, (short)value); }
    public byte Level { get => record.Span[22]; set => record.Span[22] = value; }
    /// <summary>Months at an inn.</summary>
    public byte Months { get => record.Span[23]; set => record.Span[23] = value; }
    /// <summary>What protects against hits (byte 24). It is 7 in every new game, and the 1.16 program never changes it. Fights here go by what is worn.</summary>
    public byte Armour { get => record.Span[24]; set => record.Span[24] = value; }
    /// <summary>What is worn: helmet, armour, weapon hand, shield hand, ring, amulet. <see cref="Empty"/> for nothing.</summary>
    public Span<byte> Worn => record.Span.Slice(25, 6);
    /// <summary>0 in the party, 7F killed for good, FF not joined, else the place of the inn.</summary>
    public byte Whereabouts { get => record.Span[31]; set => record.Span[31] = value; }

    public bool CanAct => Status is Good or Poisoned;
    internal Span<byte> Record => record.Span;
    internal Memory<byte> NameField => record[..NameLength];
    private short Word(int offset) => BinaryPrimitives.ReadInt16LittleEndian(record.Span[offset..]);
    private void Word(int offset, short value) => BinaryPrimitives.WriteInt16LittleEndian(record.Span[offset..], value);
}

/// <summary>An eight-byte record of a person, creature or thing on the map (5c5a).</summary>
public readonly struct Ultima5Object
{
    public const int Length = 8, Count = 32;
    private readonly Memory<byte> record;
    internal Ultima5Object(Memory<byte> record) => this.record = record;

    /// <summary>The first tile of its kind. 0 for an unused record. Tiles of things and creatures are the second 256.</summary>
    public byte Tile { get => record.Span[0]; set => record.Span[0] = value; }
    /// <summary>The tile shown now.</summary>
    public byte Shown { get => record.Span[1]; set => record.Span[1] = value; }
    public byte X { get => record.Span[2]; set => record.Span[2] = value; }
    public byte Y { get => record.Span[3]; set => record.Span[3] = value; }
    public byte Floor { get => record.Span[4]; set => record.Span[4] = value; }
    /// <summary>What it depends on: a ship's hull, the kind of a thing, a creature's hit points.</summary>
    public byte Quality { get => record.Span[5]; set => record.Span[5] = value; }
    /// <summary>The step of its animation above, and turns to wait below.</summary>
    public byte Animation { get => record.Span[6]; set => record.Span[6] = value; }
    public byte Extra { get => record.Span[7]; set => record.Span[7] = value; }
    internal Span<byte> Record => record.Span;
}

/// <summary>
/// What the program keeps in memory: the saved game, the map around the party and the working tables of the view and of
/// fights. Places in comments are in the program map, docs/re/ultima5/program-map.md.
/// </summary>
public sealed partial class Ultima5State
{
    public const int SaveLength = 0x1060, Members = 16, PartySize = 6, MapSide = 32, ViewSide = 11;
    internal const int SightStart = 0xA9FC;
    private const int SaveStart = 0x55A6, ViewStart = 0xAB02;

    /// <summary>SAVED.GAM as it is in memory (55a6). It includes the objects.</summary>
    public byte[] Save { get; } = new byte[SaveLength];
    /// <summary>The 32 by 32 tiles around the party (6608) and the cell for all that lies outside (6a07 is the last of them).</summary>
    public byte[] Cells { get; } = new byte[MapSide * MapSide];
    /// <summary>
    /// The objects set aside, the view, the objects in it, lit cells or battlefield, and the tiles' present pictures. They follow each
    /// other in memory (a9fc to b21d), and the light's search relies on that at the edge of the view and of a map.
    /// </summary>
    internal byte[] Sight { get; } = new byte[0xB21E - SightStart];
    /// <summary>The view's tiles, 32 bytes a row (ab02). 0 is a cell with an object or unlit, FF cannot be seen.</summary>
    public Span<byte> View => Sight.AsSpan(ViewStart - SightStart, 0x160);
    /// <summary>The objects in the view, 16 bytes a row (ac64).</summary>
    public Span<byte> Shown => Sight.AsSpan(0xAC64 - SightStart, 0xB0);
    /// <summary>The cells in the light of lamps, or the battlefield, 32 bytes a row (ad14).</summary>
    public Span<byte> Field => Sight.AsSpan(0xAD14 - SightStart, 0x400);
    /// <summary>The picture each tile shows now (b11e).</summary>
    public Span<byte> Frames => Sight.AsSpan(0xB11E - SightStart, 0x100);
    /// <summary>Those who take part in a fight, 32 of eight bytes (ba14).</summary>
    public byte[] Actors { get; } = new byte[0x100];
    public Ultima5Actor Actor(int index) => new(Actors.AsMemory(index * Ultima5Actor.Length, Ultima5Actor.Length));
    /// <summary>
    /// What a dungeon's battlefield is made of (bb14): its walls, its ground, and whether its ladder leads both up and down.
    /// </summary>
    internal byte[] Arena { get; } = new byte[3];
    internal ref byte ArenaWall => ref Arena[0];
    internal ref byte ArenaGround => ref Arena[1];
    internal ref byte HasDoubleLadder => ref Arena[2];
    /// <summary>The objects of the place while a fight uses their table (a9fc).</summary>
    public Span<byte> Aside => Sight.AsSpan(0, 0x100);
    /// <summary>Columns and rows of the battlefield where members (1724, 172c) and foes (1704, 1714) come in.</summary>
    public byte[] PartyEntryX { get; } = new byte[PartySize];
    public byte[] PartyEntryY { get; } = new byte[PartySize];
    public const int FoeEntries = 16;
    public byte[] FoeEntryX { get; } = new byte[FoeEntries];
    public byte[] FoeEntryY { get; } = new byte[FoeEntries];
    /// <summary>SAVED.OOL: the objects of Britannia and of the Underworld while the party is elsewhere (b21e).</summary>
    public byte[] Away { get; } = new byte[0x200];
    /// <summary>The places of up to two lighthouses' lamps in the loaded map, and how far their beams have turned (217e).</summary>
    internal (int X, int Y)[] Lamps { get; } = [(-1, -1), (-1, -1)];
    internal const int FieldInSight = 0xAD14 - SightStart, ViewInSight = ViewStart - SightStart;
    internal byte BeamStep { get; set; } = 0xFF;

    public Ultima5Character Character(int index) => new(Save.AsMemory(2 + index * Ultima5Character.Length, Ultima5Character.Length));
    public Ultima5Object Object(int index) => new(Save.AsMemory(0x5C5A - SaveStart + index * Ultima5Object.Length, Ultima5Object.Length));
    internal Span<byte> Objects => Save.AsSpan(0x5C5A - SaveStart, 0x100);

    /// <summary>A byte of the saved game by its place in the program's memory, for what has no name of its own.</summary>
    internal ref byte At(int address) => ref Save[address - SaveStart];
    internal short WordAt(int address) => Word(address);
    internal void WordAt(int address, short value) => Word(address, value);
    private short Word(int address) => BinaryPrimitives.ReadInt16LittleEndian(Save.AsSpan(address - SaveStart));
    private void Word(int address, short value) => BinaryPrimitives.WriteInt16LittleEndian(Save.AsSpan(address - SaveStart), value);

    public short Food { get => Word(0x57A8); set => Word(0x57A8, value); }
    public short Gold { get => Word(0x57AA); set => Word(0x57AA, value); }
    /// <summary>Keys, gems and torches by number.</summary>
    internal ref byte Tools(int kind) => ref At(0x57AC + kind);
    public ref byte Keys => ref At(0x57AC);
    public ref byte Gems => ref At(0x57AD);
    public ref byte Torches => ref At(0x57AE);
    public ref byte PartyCount => ref At(0x585B);
    public short Year { get => Word(0x5874); set => Word(0x5874, value); }
    /// <summary>The two words that prompts and searches leave their answer in (5876, 5878): a step to the east and to the south.</summary>
    public short StepX { get => Word(0x5876); set => Word(0x5876, value); }
    public short StepY { get => Word(0x5878); set => Word(0x5878, value); }
    /// <summary>The letter of the spell at work, or 0 (587a).</summary>
    public ref byte Aura => ref At(0x587A);
    /// <summary>The active player, or FF (587b).</summary>
    public ref byte ActivePlayer => ref At(0x587B);
    /// <summary>What the party is, as a tile: 1C on foot, 12 on a horse, 14 on a carpet, 20 to 27 a ship, 28 to 2B a skiff (587c).</summary>
    public ref byte Vehicle => ref At(0x587C);
    public ref byte Month => ref At(0x587D);
    public ref byte Day => ref At(0x587E);
    public ref byte Hour => ref At(0x587F);
    /// <summary>The hour that was last dealt with (5880).</summary>
    public ref byte HourSeen => ref At(0x5880);
    public ref byte Minute => ref At(0x5881);
    /// <summary>Turns since the wind changed (5883).</summary>
    public ref byte SailTurns => ref At(0x5883);
    /// <summary>Strokes the clocks have left to strike (5884).</summary>
    public ref byte Strokes => ref At(0x5884);
    /// <summary>The digits of the two moons' phases (5885, 5886).</summary>
    public ref byte Trammel => ref At(0x5885);
    public ref byte Felucca => ref At(0x5886);
    /// <summary>How far the moongates are out of the ground, up to 16 (5887).</summary>
    public ref byte GateHeight => ref At(0x5887);
    public ref byte Karma => ref At(0x5888);
    /// <summary>Turns since the party last gave alms (588b), hours until it can rest again (588c).</summary>
    public ref byte TurnsSinceAlms => ref At(0x588B);
    public ref byte RestHours => ref At(0x588C);
    /// <summary>Turns left of the spell at work (588e).</summary>
    public ref byte AuraTurns => ref At(0x588E);
    /// <summary>How the next redraw treats time: 0 stands still, 1 moves, FF leaves the creatures out (5891).</summary>
    public ref byte Animates => ref At(0x5891);
    /// <summary>0 calm, 1 north, 2 south, 3 east, 4 west (5892).</summary>
    public ref byte Wind => ref At(0x5892);
    /// <summary>0 Britannia, 1 to 20 a place, 21 to 28 a dungeon, 80 and more a fight (5893).</summary>
    public ref byte Location => ref At(0x5893);
    /// <summary>The location that a fight began in (5894).</summary>
    public ref byte LocationBefore => ref At(0x5894);
    /// <summary>The storey, or FF for the Underworld and for cellars (5895).</summary>
    public ref byte Floor => ref At(0x5895);
    public ref byte X => ref At(0x5896);
    public ref byte Y => ref At(0x5897);
    /// <summary>Whether a sight for aiming is shown (5898), and its column and row (5899, 589a).</summary>
    public ref byte Aims => ref At(0x5898);
    public ref byte AimX => ref At(0x5899);
    public ref byte AimY => ref At(0x589A);
    /// <summary>The corner of the loaded part of Britannia (589b, 589c).</summary>
    public ref byte CornerX => ref At(0x589B);
    public ref byte CornerY => ref At(0x589C);
    /// <summary>Whose turn it is in a fight, or FF (589e).</summary>
    public ref byte Acting => ref At(0x589E);
    public ref byte FrameBlinks => ref At(0x589F);
    /// <summary>Whether the view can be drawn (58a4).</summary>
    public ref byte ViewShown => ref At(0x58A4);
    /// <summary>How far one sees, as a distance of the light table (58a5), with turns left of a spell's light and of a torch (58a6, 58a7).</summary>
    public ref byte Light => ref At(0x58A5);
    public ref byte SpellLight => ref At(0x58A6);
    public ref byte TorchLight => ref At(0x58A7);

    /// <summary>Grapples (57af), magic carpets that are carried (57b0), the Amulet (57b3), the Sceptre (57b5) and the shards (57b6).</summary>
    public ref byte Grapples => ref At(0x57AF);
    public ref byte Carpets => ref At(0x57B0);
    public ref byte Amulet => ref At(0x57B3);
    public ref byte Sceptre => ref At(0x57B5);
    public ref byte Shard(int shadowlord) => ref At(0x57B6 + shadowlord);
    /// <summary>80 and more once the plans of HMS Cape make ships faster (57bb).</summary>
    public ref byte ShipPlans => ref At(0x57BB);
    /// <summary>Mixed spells (57f0) and reagents (5850).</summary>
    public ref byte Spells(int spell) => ref At(0x57F0 + spell);
    public ref byte Reagents(int reagent) => ref At(0x5850 + reagent);
    /// <summary>The Shadowlord whose name was yelled last (58cb), and a bit for each shrine whose task is open (58cc).</summary>
    public ref byte CalledShadowlord => ref At(0x58CB);
    public ref byte ShrineTasks => ref At(0x58CC);
    /// <summary>A bit for each shrine for which the Codex was read (58ce).</summary>
    public ref byte CodexTasks => ref At(0x58CE);
    /// <summary>Whether a word of power has opened a dungeon, 0 if not (58d0).</summary>
    public ref byte DungeonOpen(int dungeon) => ref At(0x58D0 + dungeon);
    /// <summary>80 and more for a shrine in ruins (58d8).</summary>
    public ref byte ShrineRuined(int shrine) => ref At(0x58D8 + shrine);
    /// <summary>The bridges of a castle's gate, up to 32: column, row and tile (58ee, 590e, 592e), and their number (594e).</summary>
    internal ref byte BridgeX(int bridge) => ref At(0x58EE + bridge);
    internal ref byte BridgeY(int bridge) => ref At(0x590E + bridge);
    internal ref byte BridgeTile(int bridge) => ref At(0x592E + bridge);
    internal ref byte Bridges => ref At(0x594E);
    /// <summary>The door that stands open: its tile or 0 (594f), its column and row (5950, 5951) and turns until it falls shut (5952).</summary>
    public ref byte DoorTile => ref At(0x594F);
    public ref byte DoorX => ref At(0x5950);
    public ref byte DoorY => ref At(0x5951);
    public ref byte DoorTurns => ref At(0x5952);
    /// <summary>Where a bought ship or skiff waits (5953, 5954), and 80 for a ship or 40 for a skiff with the skiffs on board (6605).</summary>
    public ref byte OrderX => ref At(0x5953);
    public ref byte OrderY => ref At(0x5954);
    public ref byte Order => ref At(0x6605);
    /// <summary>Whether the next command outdoors begins a new line (5956).</summary>
    internal ref byte NeedsPrompt => ref At(0x5956);
    /// <summary>Staggers left from drink (5957).</summary>
    public ref byte Drunkenness => ref At(0x5957);
    /// <summary>The Shadowlord in this place, or FF (5958).</summary>
    public ref byte ShadowlordHere => ref At(0x5958);
    /// <summary>The floors of the dungeon the party is in (595a).</summary>
    internal Span<byte> Dungeon => Save.AsSpan(0x595A - SaveStart, 0x200);
    /// <summary>The bits of those who are gone from a place for good, by their numbers (5b56).</summary>
    internal uint Lost
    {
        get => LostIn(Location);
        set => LoseIn(Location, value);
    }
    internal uint LostIn(int location) => BinaryPrimitives.ReadUInt32LittleEndian(Save.AsSpan(0x5B56 + location * 4 - SaveStart));
    internal void LoseIn(int location, uint people) => BinaryPrimitives.WriteUInt32LittleEndian(Save.AsSpan(0x5B56 + location * 4 - SaveStart), people);
    /// <summary>What a person of a place wants of the party after the last turn: a to attack, t to talk (65be), and who (65bf).</summary>
    public ref byte Approach => ref At(0x65BE);
    public ref byte Approaching => ref At(0x65BF);

    /// <summary>One of the 32 people of a place.</summary>
    public Ultima5Person Person(int index) => new(Save, index);

    public bool IsOutdoors => Location == 0;
    public bool IsInPlace => Location is > 0 and < 0x21;
    public bool IsInDungeon => Location is > 0x20 and < 0x29;
    /// <summary>Whether the party is outdoors or in a place, not in a dungeon or a fight.</summary>
    public bool IsOnMap => Location < 0x21;
    public bool IsInFight => Location > 0x7F;
    public bool IsUnderground => Floor > 0x7F;

    /// <summary>
    /// The tile of a map or battlefield cell (routine 4402). All cells outside a place are one cell, the last of the map.
    /// </summary>
    public ref byte Cell(int row, int column)
    {
        if (IsInFight)
            return ref Sight[FieldInSight + row * MapSide + column];
        if (!IsOutdoors)
            return ref row is < 0 or >= MapSide || column is < 0 or >= MapSide ? ref Cells[^1] : ref Cells[row * MapSide + column];
        const int part = 16;
        (row, column) = (row - CornerY & MapSide - 1, column - CornerX & MapSide - 1);
        return ref Cells[(row / part * 2 + column / part) * part * part + row % part * part + column % part];
    }
}
