using System.Text;
using OpenSosaria.Data;

namespace OpenSosaria.Importer;

public static partial class Ultima2DosImporter
{
    // COM programs load at offset 0100. These addresses name data strings in that segment.
    private const int ComLoadOffset = 0x100;
    private const int TavernReplyBank = 0x161C;
    private const int ClueReplyBank = 0x1ACA;
    private const int LabelBank = 0x4B90;
    private const int WeaponLabel = 0x14;
    private const int ArmourLabel = 0x1E;
    private const int SpellLabel = 0x25;

    private static Ultima2DosMerchantText DecodeMerchantText(byte[] program)
    {
        var lines = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["WeaponsMenu"] = Text(0x1DB3),
            ["ArmourMenu"] = Text(0x1C81),
            ["FoodOffer"] = Text(0x16FD) + "{gold}" + Text(0x1728),
            ["HorseOffer"] = Text(0x1ED9) + "{gold}" + Text(0x1F23),
            ["TavernMenu"] = Text(0x1548),
            ["ClericMenu"] = Text(0x17FD),
            ["WizardMenu"] = Text(0x193B),
            ["ClueMenu"] = Text(0x1A44),
            ["ConfirmWeapons"] = Offer(0x1E39, 0x1E51, 0x1E77),
            ["ConfirmArmour"] = Offer(0x1D13, 0x1D29, 0x1D51),
            ["ConfirmCleric"] = Offer(0x1875, 0x1887, 0x18A5),
            ["ConfirmWizard"] = Offer(0x19BC, 0x19CE, 0x19EC),
            ["TavernTip"] = Text(0x15B5),
            ["InvalidEquipment"] = Text(0x1CF2),
            ["InvalidCleric"] = Text(0x1852),
            ["InvalidWizard"] = Text(0x199D),
            ["RefuseCleric"] = Text(0x17AF),
            ["RefuseWizard"] = Text(0x191D),
            ["DeclineEquipment"] = Text(0x1D7E),
            ["DeclineCleric"] = Text(0x18C3),
            ["DeclineWizard"] = Text(0x1A0A) + Text(0x199D),
            ["DeclineFood"] = Text(0x174C),
            ["DeclineHorse"] = Text(0x1F52),
            ["SoldEquipment"] = Text(0x1D92),
            ["SoldCleric"] = Text(0x18E1),
            ["SoldWizard"] = Text(0x1A13) + Text(0x1A32),
            ["SoldFood"] = Text(0x1787),
            ["SoldHorse"] = Text(0x1F6D),
            ["InsufficientGold"] = Text(0x1FEB)
        };
        var tavern = Bank(TavernReplyBank, 1, 10);
        lines["TavernDrink"] = Text(0x158D) + Text(0x15ED) + tavern[1];
        for (var index = 0; index < tavern.Length; index++)
            tavern[index] = Text(0x15ED) + tavern[index];

        return new(lines, tavern, Bank(ClueReplyBank, 1, 10), Bank(LabelBank, WeaponLabel, 8),
            Bank(LabelBank, ArmourLabel, 6), Bank(LabelBank, SpellLabel, 9));

        string Offer(int beforeName, int afterName, int afterPrice) =>
            Text(beforeName) + "{item}" + Text(afterName) + "{gold}" + Text(afterPrice);

        string Text(int address) => ReadProgramText(program, address);

        string[] Bank(int address, int first, int count) => ReadProgramTextBank(program, address, first, count);
    }

    private static Dictionary<string, string> DecodeSettlementText(byte[] program)
    {
        var addresses = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["TransactPrompt"] = 0x3F87,
            ["NoResponse"] = 0x3FDD,
            ["Guard"] = 0x4017,
            ["Jester"] = 0x403F,
            ["Merchant"] = 0x4063,
            ["Fighter"] = 0x4096,
            ["Cleric"] = 0x40BF,
            ["Wizard"] = 0x40E1,
            ["Thief"] = 0x4110,
            ["TributeGreeting"] = 0x417B,
            ["TributeRequest"] = 0x4193,
            ["TributeAward"] = 0x41BF,
            ["NoDoor"] = 0x4241,
            ["NoKeys"] = 0x4276
        };
        return addresses.ToDictionary(pair => pair.Key, pair => ReadProgramText(program, pair.Value),
            StringComparer.Ordinal);
    }

    private static Ultima2DosCombatText DecodeCombatText(byte[] program)
    {
        var addresses = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["ReadyMenu"] = 0x3D87,
            ["WearMenu"] = 0x4324,
            ["WeaponNotOwned"] = 0x3DF9,
            ["ArmourNotOwned"] = 0x43A3,
            ["NotAgile"] = 0x3E1A,
            ["NotStrong"] = 0x43C4,
            ["WeaponReady"] = 0x3E48,
            ["ArmourReady"] = 0x43F1,
            ["AttackPrompt"] = 0x2AD2,
            ["Paralysed"] = 0x2AF0,
            ["DirectionExpired"] = 0x22ED,
            ["Miss"] = 0x2D4C,
            ["Hit"] = 0x2B2F,
            ["Killed"] = 0x2CE5,
            ["Experience"] = 0x2D19,
            ["MinaxRelocated"] = 0x2BD2
        };
        var lines = addresses.ToDictionary(pair => pair.Key, pair => ReadProgramText(program, pair.Value),
            StringComparer.Ordinal);
        return new(lines, ReadProgramTextBank(program, LabelBank, WeaponLabel - 1, 10),
            ReadProgramTextBank(program, LabelBank, ArmourLabel - 1, 7));
    }

    private static Dictionary<string, string> DecodeExchangeText(byte[] program)
    {
        var addresses = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["Get"] = 0x357E,
            ["NothingToGet"] = 0x359B,
            ["WeaponPile"] = 0x35A8,
            ["ArmourPile"] = 0x35DE,
            ["EmptyPile"] = 0x35D0,
            ["Direction"] = 0x3B65,
            ["NoRecipient"] = 0x3B93,
            ["Amount"] = 0x3BA8,
            ["InsufficientGold"] = 0x1FEB,
            ["Thanks"] = 0x3BEE,
            ["Quicksword"] = 0x3C2B,
            ["EarnRing"] = 0x3C55,
            ["Ring"] = 0x3C6B,
            ["WeaponGift"] = 0x3C9F,
            ["AttributeGift"] = 0x3CE3
        };
        return addresses.ToDictionary(pair => pair.Key, pair => ReadProgramText(program, pair.Value),
            StringComparer.Ordinal);
    }

    private static Dictionary<string, string> DecodeStealText(byte[] program)
    {
        var addresses = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["Direction"] = 0x3E5C,
            ["Failed"] = 0x3EB5,
            ["Food"] = 0x3F14,
            ["Armour"] = 0x3F31,
            ["Weapon"] = 0x3F5C
        };
        return addresses.ToDictionary(pair => pair.Key, pair => ReadProgramText(program, pair.Value),
            StringComparer.Ordinal);
    }

    private static Dictionary<string, string> DecodeEndingText(byte[] program) => new(StringComparer.Ordinal)
    {
        ["Death"] = ReadProgramText(program, 0x70F9),
        ["StrangeForce"] = ReadProgramText(program, 0x7164),
        ["Completion"] = ReadProgramText(program, 0x719C) + ReadProgramText(program, 0x71FB)
    };

    private static Dictionary<string, string> DecodeVehicleText(byte[] program)
    {
        var board = ReadProgramText(program, 0x2EB2);
        var xit = ReadProgramText(program, 0x4405);
        var fire = ReadProgramText(program, 0x3504);
        var launch = ReadProgramText(program, 0x3937);
        return new(StringComparer.Ordinal)
        {
            ["BoardHorse"] = board + ReadProgramText(program, 0x2F19),
            ["BoardFrigate"] = board + ReadProgramText(program, 0x2F7C),
            ["BoardPlane"] = board + ReadProgramText(program, 0x2FCC),
            ["BoardWhat"] = board + ReadProgramText(program, 0x2F03),
            ["AlreadyAboard"] = board + ReadProgramText(program, 0x2EC2),
            ["FrigateRefused"] = board + ReadProgramText(program, 0x2F41),
            ["PlaneRefused"] = board + ReadProgramText(program, 0x2FA4),
            ["Xit"] = xit,
            ["XitWhat"] = xit + ReadProgramText(program, 0x4414),
            ["XitBlocked"] = xit + ReadProgramText(program, 0x4443),
            ["FirePrompt"] = fire + ReadProgramText(program, 0x3521),
            ["FireWhat"] = fire + ReadProgramText(program, 0x3513),
            ["LaunchWhat"] = ReadProgramText(program, 0x3802),
            ["LaunchPlane"] = launch + ReadProgramText(program, 0x398D),
            ["LaunchRefused"] = launch + ReadProgramText(program, 0x394F),
            ["LandPlane"] = ReadProgramText(program, 0x3A91),
            ["LandBlocked"] = ReadProgramText(program, 0x3AA9),
            ["FlightNorth"] = ReadProgramText(program, 0x3A1C),
            ["FlightSouth"] = ReadProgramText(program, 0x3A37),
            ["FlightEast"] = ReadProgramText(program, 0x3A52),
            ["FlightWest"] = ReadProgramText(program, 0x3A6D)
        };
    }

    private static string[] ReadProgramTextBank(byte[] program, int address, int first, int count)
    {
        var strings = new string[count];
        for (var entry = 0; entry < first + count; entry++)
        {
            var line = ReadProgramText(program, address);
            if (entry >= first)
                strings[entry - first] = line;
            address += line.Length + 1;
        }
        return strings;
    }

    private static string ReadProgramText(byte[] program, int address)
    {
        var start = address - ComLoadOffset;
        var end = Array.IndexOf(program, (byte)0, start);
        if (end < 0)
            throw new InvalidDataException("Unterminated Ultima II DOS Program Master text.");
        return Encoding.ASCII.GetString(program[start..end].Select(value => (byte)(value & 0x7F)).ToArray());
    }
}
