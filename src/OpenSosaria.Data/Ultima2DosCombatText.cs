using OpenSosaria.Core;

namespace OpenSosaria.Data;

internal sealed record Ultima2DosCombatText(Dictionary<string, string> Lines, string[] Weapons, string[] Armour)
{
    public void Validate()
    {
        if (Lines is null || Enum.GetValues<Ultima2CombatMessage>().Any(message =>
                message is not (Ultima2CombatMessage.WeaponName or Ultima2CombatMessage.ArmourName) &&
                Lines.GetValueOrDefault(message.ToString()) is null) ||
            Weapons?.Length != 10 || Weapons.Any(line => line is null) ||
            Armour?.Length != 7 || Armour.Any(line => line is null))
            throw new InvalidDataException("Invalid Ultima II DOS surface combat text.");
    }

    internal string Message(Ultima2CombatMessage message, int id) => message switch
    {
        Ultima2CombatMessage.WeaponName => Weapons[id],
        Ultima2CombatMessage.ArmourName => Armour[id],
        _ => Lines[message.ToString()]
    };
}
