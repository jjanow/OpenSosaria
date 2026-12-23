namespace OpenSosaria.Core;

public sealed partial class Ultima4Rules
{
    /// <summary>The most hit points of a creature (23d2).</summary>
    internal byte CreatureHitPoints(byte tile) => Table("creature-hit-points")[Ultima4Creatures.Kind(tile)];
    /// <summary>What may come with a creature (2406).</summary>
    internal byte Companion(byte tile) => Table("creature-companion")[Ultima4Creatures.Kind(tile)];
    /// <summary>How many of it come (242a).</summary>
    internal byte CreatureNumber(byte tile) => Table("creature-number")[Ultima4Creatures.Kind(tile)];
    /// <summary>What a weapon adds to the strength for the most harm it does (2450).</summary>
    internal byte WeaponDamage(int weapon) => Table("weapon-damage")[weapon];
    internal bool IsRanged(int weapon) => Table("weapon-ranged")[weapon] != 0;
    /// <summary>The chance of 256 that armour stops a hit (2460).</summary>
    internal byte ArmourDefence(int armour) => Table("armour-defence")[armour];
    /// <summary>Data that the program reads as cells near the world's edge (8652). Past the table nothing is read.</summary>
    internal byte MessageBeforeMap(int place) => Table("messages-before-map")[place];
    /// <summary>The same, further from the map (6852).</summary>
    internal byte TextBeforeMap(int place) => Table("text-before-map") is var table && (uint)place < table.Length ? table[place] : (byte)0;
    internal byte Ambusher(int number) => Table("ambusher")[number];

    internal byte SpellCost(int spell) => Table("spell-cost")[spell];
    /// <summary>The reagents of a spell, the first in the highest bit (277e).</summary>
    internal byte SpellRecipe(int spell) => Table("spell-recipe")[spell];

    /// <summary>A step in a dungeon by the way the party looks (080c, 0810).</summary>
    internal (int X, int Y) DungeonStep(int facing) => ((sbyte)Table("dungeon-step-x")[facing], (sbyte)Table("dungeon-step-y")[facing]);
    /// <summary>The number of the battlefield for the high half of a dungeon cell (256e).</summary>
    internal int DungeonGround(int kind) => Word("dungeon-ground", kind);
    /// <summary>Which dungeon an altar room opens to, by its principle and the way out (261a).</summary>
    internal byte AltarRoomExit(int principle, int way) => Table("altar-room-exit")[principle * 4 + way];
    internal (byte X, byte Y) AltarRoomPlace(int location) =>
        (Table("altar-room-place-x")[location], Table("altar-room-place-y")[location]);
    /// <summary>The four stones an altar room takes, a bit a virtue (010e).</summary>
    internal byte AltarRoomStones(int principle) => Table("altar-room-stones")[principle];
    /// <summary>What a magic ball does in a dungeon, by the dungeon from 0.</summary>
    internal (int Damage, bool Strength, bool Dexterity, bool Intelligence) Orb(int dungeon) => (Word("orb-damage", dungeon),
        Word("orb-strength", dungeon) != 0, Word("orb-dexterity", dungeon) != 0, Word("orb-intelligence", dungeon) != 0);
    /// <summary>Where the party wakes when a question of the Codex was not answered.</summary>
    internal (byte X, byte Y) CodexReturn(int question) => (Table("codex-return-x")[question], Table("codex-return-y")[question]);
    /// <summary>A coordinate of the dungeon view. The columns are named in Ultima4Session.DungeonView.cs.</summary>
    internal byte DungeonView(int column, int depth) => Table("dungeon-view")[column + depth];
}
