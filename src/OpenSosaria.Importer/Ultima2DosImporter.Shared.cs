using OpenSosaria.Data;

namespace OpenSosaria.Importer;

public static partial class Ultima2DosImporter
{
    private static Ultima2DosSharedText DecodeSharedText(byte[] program)
    {
        var commands = new Dictionary<string, int>
        {
            ["Jump"] = 0x371F,
            ["Negate"] = 0x3B05,
            ["NoCoin"] = 0x3B1B,
            ["RubCoin"] = 0x3B47,
            ["Quit"] = 0x3CFE,
            ["QuitOutdoors"] = 0x3D1B,
            ["QuitEarth"] = 0x3D38,
            ["QuitFoot"] = 0x3D55,
            ["Saving"] = 0x3D6A,
            ["ViewWhat"] = 0x42B6,
            ["ViewHelm"] = 0x42CE,
            ["Yell"] = 0x4473,
            ["Enter"] = 0x32CC, ["EnterWhat"] = 0x3345, ["EnterFoot"] = 0x32F1,
            ["EnterVillage"] = 0x3352, ["EnterTown"] = 0x338A, ["EnterCastle"] = 0x33F8,
            ["EnterTower"] = 0x33BF, ["EnterDungeon"] = 0x342F, ["Sign"] = 0x3468,
            ["SignLegends"] = 0x34A8, ["SignPrehistoric"] = 0x34BD, ["SignAncient"] = 0x34D8,
            ["SignPresent"] = 0x34EE, ["SignFuture"] = 0x3492,
            ["FieldAverted"] = 0x241F, ["FieldDamage"] = 0x2443, ["LegsParalysed"] = 0x248A,
            ["LegMagic"] = 0xDE0, ["LegMagicAverted"] = 0xE0B, ["ArmMagic"] = 0xE32, ["ArmMagicAverted"] = 0xE5D,
            ["MagicMissile"] = 0xE82, ["SleepMagic"] = 0xEB8, ["SleepMagicAverted"] = 0xEE0,
            ["MinaxAttack"] = 0xEFF, ["Theft"] = 0xF65
        };
        var status = new Dictionary<string, int>
        {
            ["Level"] = 0x44B1,
            ["Male"] = 0x4F67,
            ["Female"] = 0x4F70,
            ["Weapon"] = 0x44F5,
            ["Armour"] = 0x453B,
            ["Spell"] = 0x457E,
            ["Torches"] = 0x451A,
            ["Keys"] = 0x4560,
            ["Tools"] = 0x45A0,
            ["Weapons"] = 0x4679,
            ["Armours"] = 0x46D3,
            ["Spells"] = 0x472B,
            ["Items"] = 0x4784,
            ["Plural"] = 0x47B2,
            ["Separator"] = 0x47B7,
            ["HitPoints"] = 0x5009, ["Food"] = 0x5034,
            ["Experience"] = 0x505F, ["Gold"] = 0x5080, ["Command"] = 0x7F4,
            ["North"] = 0x8C9, ["South"] = 0x8F0, ["East"] = 0x93D, ["West"] = 0x917,
            ["Pass"] = 0x874, ["InvalidMove"] = 0x972, ["UnlockDirection"] = 0x4222,
            ["Fuel"] = 0x6870, ["Xeno"] = 0x688A, ["Yako"] = 0x68A4, ["Zabo"] = 0x68BE
        };
        var startup = new Dictionary<string, int>
        {
            ["Presents1"] = 0x14A, ["Presents2"] = 0x165,
            ["Credits1"] = 0x19A, ["Credits2"] = 0x1AE,
            ["Credits3"] = 0x1D1, ["Credits4"] = 0x1F7,
            ["Title"] = 0x263,
            ["Title1"] = 0x27A,
            ["Title2"] = 0x28F,
            ["Title3"] = 0x2A4,
            ["Copyright"] = 0x2BD,
            ["Publisher"] = 0x2E3,
            ["Type"] = 0x303,
            ["Demo"] = 0x317,
            ["Play"] = 0x33E,
            ["Create"] = 0x36A,
            ["Choice"] = 0x394,
            ["Generation"] = 0x539E,
            ["Points"] = 0x53BF,
            ["Demo1a"] = 0x3EB, ["Demo1b"] = 0x419,
            ["Demo2a"] = 0x465, ["Demo2b"] = 0x498,
            ["Demo3a"] = 0x4E2, ["Demo3b"] = 0x511,
            ["Demo4a"] = 0x552, ["Demo4b"] = 0x585,
            ["Demo5a"] = 0x5CF, ["Demo5b"] = 0x5FF,
            ["Demo6a"] = 0x64D, ["Demo6b"] = 0x67F
        };
        return new(commands.ToDictionary(pair => pair.Key, pair => ReadProgramText(program, pair.Value)),
            status.ToDictionary(pair => pair.Key, pair => ReadProgramText(program, pair.Value)),
            startup.ToDictionary(pair => pair.Key, pair => ReadProgramText(program, pair.Value)),
            Bank(WeaponLabel - 1, 10), Bank(ArmourLabel - 1, 7), Bank(SpellLabel - 1, 10),
            Bank(46, 16), Bank(62, 6), Bank(68, 4), Bank(72, 4));

        string[] Bank(int first, int count) => ReadProgramTextBank(program, LabelBank, first, count);
    }

    private const int SurfacePictures = 0x7820;
    private const int HitMarkPicture = 0x5186;
    private const int SurfacePictureHeader = 2;
    private const int SurfacePictureBytes = 64;

    private static byte[][] DecodeSurfaceTiles(byte[] program)
    {
        var tiles = new byte[Ultima2DosModule.SurfaceTileCount][];
        for (var tile = 0; tile < tiles.Length; tile++)
            tiles[tile] = DecodePicture(program, SurfacePictures + tile * (SurfacePictureHeader + SurfacePictureBytes));
        return tiles;
    }

    private static byte[] DecodeHitMark(byte[] program) => DecodePicture(program, HitMarkPicture);

    private static byte[] DecodePicture(byte[] program, int address)
    {
        var offset = address - ComLoadOffset;
        if (program[offset] != 4 || program[offset + 1] != Ultima2DosModule.SurfaceTileSize)
            throw new InvalidDataException("Invalid Ultima II DOS surface tile dimensions.");
        var pixels = new byte[Ultima2DosModule.SurfaceTileSize * Ultima2DosModule.SurfaceTileSize];
        for (var index = 0; index < pixels.Length; index++)
            pixels[index] = (byte)((program[offset + SurfacePictureHeader + index / 4] >> (6 - (index % 4) * 2)) & 3);
        return pixels;
    }
}
