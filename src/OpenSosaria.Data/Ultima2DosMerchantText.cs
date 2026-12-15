using OpenSosaria.Core;

namespace OpenSosaria.Data;

internal sealed record Ultima2DosMerchantText(Dictionary<string, string> Lines, string[] TavernReplies, string[] Clues,
    string[] Weapons, string[] Armour, string[] Spells)
{
    public void Validate()
    {
        if (Lines is null || Enum.GetValues<Ultima2MerchantMessage>().Any(message =>
                message is not (Ultima2MerchantMessage.TavernReply or Ultima2MerchantMessage.ClueReply) &&
                Lines.GetValueOrDefault(message.ToString()) is null) ||
            !Valid(TavernReplies, 10) || !Valid(Clues, 10) || !Valid(Weapons, 8) ||
            !Valid(Armour, 6) || !Valid(Spells, 9))
            throw new InvalidDataException("Invalid Ultima II DOS settlement merchant text.");

        static bool Valid(string[]? bank, int length) => bank?.Length == length && bank.All(line => line is not null);
    }

    internal string Message(Ultima2MerchantMessage message, int reply) => message switch
    {
        Ultima2MerchantMessage.TavernReply => TavernReplies[reply],
        Ultima2MerchantMessage.ClueReply => Clues[reply],
        Ultima2MerchantMessage.ConfirmWeapons => Offer(message, Weapons[reply - 1]),
        Ultima2MerchantMessage.ConfirmArmour => Offer(message, Armour[reply - 1]),
        Ultima2MerchantMessage.ConfirmCleric or Ultima2MerchantMessage.ConfirmWizard => Offer(message, Spells[reply - 1]),
        _ => Lines[message.ToString()]
    };

    private string Offer(Ultima2MerchantMessage message, string name) =>
        Lines[message.ToString()].Replace("{item}", name, StringComparison.Ordinal);
}
