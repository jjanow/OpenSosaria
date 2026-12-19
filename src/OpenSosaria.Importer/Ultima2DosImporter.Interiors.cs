using OpenSosaria.Data;

namespace OpenSosaria.Importer;

public static partial class Ultima2DosImporter
{
    private static Ultima2DosInteriorText DecodeInteriorText(byte[] program)
    {
        var addresses = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["Advance"] = 0x27AD,
            ["Retreat"] = 0x28C3,
            ["TurnLeft"] = 0x285E,
            ["TurnRight"] = 0x2890,
            ["Blocked"] = 0x27BF,
            ["Trap"] = 0x2805,
            ["EscapedTrap"] = 0x2831,
            ["Dark"] = 0x120C,
            ["TorchBurnedOut"] = 0x1224,
            ["Ignite"] = 0x36D7,
            ["NoTorch"] = 0x36F8,
            ["Climb"] = 0x3734,
            ["Descend"] = 0x3290,
            ["NoLadder"] = 0x3748,
            ["Level"] = 0x376D,
            ["Chest"] = 0x361C,
            ["ChestGold"] = 0x365C,
            ["ChestTriLithium"] = 0x369D,
            ["ChestWeapon"] = 0x3694,
            ["AttackHit"] = 0x2DD1,
            ["AttackMiss"] = 0x2EA7,
            ["TorchBlownOut"] = 0x1322,
            ["StolenFood"] = 0x134A,
            ["StrongMagic"] = 0x1381,
            ["MagicMenu"] = 0x3AC9,
            ["SpellReady"] = 0x3AE6,
            ["Cast"] = 0x304E,
            ["NeedWandOrStaff"] = 0x30AA,
            ["NoSpell"] = 0x30DF,
            ["SpellFailed"] = 0x3175
        };
        return new(addresses.ToDictionary(pair => pair.Key, pair => ReadProgramText(program, pair.Value),
            StringComparer.Ordinal), ReadProgramTextBank(program, LabelBank, SpellLabel - 1, 10));
    }
}
