using System.Globalization;
using static OpenSosaria.Core.Ultima1Text;

namespace OpenSosaria.Core;

public enum Ultima1DropStage { Category, Armour, Weapon, Pence }

public sealed record Ultima1DropPrompt(Ultima1DropStage Stage, IReadOnlyList<string> Lines,
    IReadOnlyList<Ultima1ReadyChoice> Choices, string AmountInput = "");

public sealed partial class Ultima1Session
{
    private const int SpellDonationChance = 16;
    private const int WeaponDonationMinimum = 10;
    private const int PencePerAttributePoint = 10;
    private const int FoodPerPence = 3;

    public Ultima1DropPrompt? DropPrompt { get; private set; }
    public Ultima1OutdoorResponse? LastDropResult { get; private set; }

    private Ultima1OutdoorResponse StartDrop()
    {
        BeginAreaCommand();
        var text = RequireText();
        LastDropResult = null;
        if (settlement is null)
        {
            var response = new Ultima1OutdoorResponse(text.Read(DropCommand), Character.SoundEnabled);
            FinishDrop(response);
            return response;
        }

        var label = text.Read(DropCategoryPrompt);
        DropPrompt = new(Ultima1DropStage.Category, [label], []);
        return new(label, false);
    }

    /// <summary>Feeds a key to Drop. The final selection or cancellation spends one turn.</summary>
    public void EnterDropKey(char key)
    {
        var prompt = DropPrompt ?? throw new InvalidOperationException("The Drop prompt is closed.");
        if (key == '\0')
            return;

        var text = RequireText();
        switch (prompt.Stage)
        {
            case Ultima1DropStage.Category:
                switch (key)
                {
                    case 'a' or 'A':
                        OpenDropItems(Ultima1EquipmentKind.Armour, text);
                        break;
                    case 'w' or 'W':
                        OpenDropItems(Ultima1EquipmentKind.Weapon, text);
                        break;
                    case 'p' or 'P':
                        DropPrompt = new(Ultima1DropStage.Pence, [text.Read(DropPencePrompt)], []);
                        break;
                    default:
                        FinishDrop(new(text.Read(DropCancelled), false));
                        break;
                }
                break;
            case Ultima1DropStage.Pence:
                var (digits, submitted) = ReadQuantityKey(prompt.AmountInput, key);
                if (submitted)
                    DropPence(digits.Length == 0 ? 0 : int.Parse(digits, CultureInfo.InvariantCulture), text);
                else
                    DropPrompt = prompt with { AmountInput = digits };
                break;
            case Ultima1DropStage.Armour:
            case Ultima1DropStage.Weapon:
                DropItem(prompt, key, text);
                break;
        }
    }

    private void OpenDropItems(Ultima1EquipmentKind kind, Ultima1TextCatalogue text)
    {
        var choices = RequireInventory().Choices(Character, kind, first: 1);
        var armour = kind == Ultima1EquipmentKind.Armour;
        var label = text.Read(armour ? DropArmourPrompt : DropWeaponPrompt);
        if (choices.Count == 0)
        {
            FinishDrop(new(label + text.Read(DropNothing), false));
            return;
        }

        var separator = text.Read(DropItemSeparator);
        DropPrompt = new(armour ? Ultima1DropStage.Armour : Ultima1DropStage.Weapon,
            [label, text.Read(DropItemHeading), .. choices.Select(choice => choice.Letter + separator + choice.Name)],
            choices);
    }

    private void DropItem(Ultima1DropPrompt prompt, char key, Ultima1TextCatalogue text)
    {
        var letter = key is >= 'A' and <= 'Z' ? (char)(key + 'a' - 'A') : key;
        var choice = prompt.Choices.FirstOrDefault(item => item.Letter == letter);
        if (choice is null)
        {
            FinishDrop(new(text.Read(DropNothing), false));
            return;
        }

        var index = choice.Index;
        if (prompt.Stage == Ultima1DropStage.Armour)
        {
            var remaining = (ushort)(Character.GetArmourQuantity(index) - 1);
            Character = Character.WithArmourQuantity(index, remaining);
            if (remaining == 0 && Character.ArmourIndex == index)
                Character = Character.WithEquipment(Ultima1EquipmentKind.Armour, 0);
        }
        else
        {
            var remaining = (ushort)(Character.GetWeaponQuantity(index) - 1);
            Character = Character.WithWeaponQuantity(index, remaining);
            if (remaining == 0 && Character.WeaponIndex == index)
                Character = Character.WithEquipment(Ultima1EquipmentKind.Weapon, 0);
        }

        FinishDrop(new(choice.Name, false));
    }

    private void DropPence(int amount, Ultima1TextCatalogue text)
    {
        if (amount == 0)
        {
            FinishDrop(new(text.Read(DropNothing), false));
            return;
        }
        if (amount > (short)Coin)
        {
            FinishDrop(new(text.Read(DropCannotAfford), Character.SoundEnabled));
            return;
        }

        Coin = (ushort)Math.Min((short)Coin - amount, Ultima1World.CounterCap);
        var tile = settlement!.CounterAt(areas.ActiveArea.State.Position);
        if (settlement.IsTown && tile == Ultima1SettlementTile.TownHealingOffering)
        {
            Character = Character.WithHitPoints(DonationCounter(Character.HitPoints, amount * 3 / 2));
            var message = DropDonation;
            if (random.Roll(1, 255) <= SpellDonationChance)
            {
                const int skippedSpell = 3;
                var roll = random.Roll(1, 7);
                if (roll == skippedSpell)
                    roll++;
                // The donation table starts at the second spell quantity.
                var spell = roll + 1;
                Character = Character.WithSpellQuantity(spell,
                    unchecked((ushort)(Character.GetSpellQuantity(spell) + 1)));
                message = DropSpellReward;
            }
            FinishDrop(new(text.Read(message), false) { PlayDonationSound = Character.SoundEnabled });
            return;
        }

        if (settlement.IsTown || tile is not (Ultima1SettlementTile.CastleAttributeOffering or
            Ultima1SettlementTile.CastleWeaponOffering or Ultima1SettlementTile.CastleFoodOffering))
        {
            FinishDrop(new(text.Read(DropAcknowledged), false));
            return;
        }

        ushort? food = null;
        if (tile == Ultima1SettlementTile.CastleAttributeOffering)
        {
            var attribute = (Ultima1Attribute)random.Roll((int)Ultima1Attribute.Strength, (int)Ultima1Attribute.Intelligence);
            Character = Character.WithAttributeGain(attribute, amount / PencePerAttributePoint);
        }
        else if (tile == Ultima1SettlementTile.CastleWeaponOffering && amount >= WeaponDonationMinimum)
        {
            var weapon = random.Roll(1, Ultima1DosSave.WeaponCount - 1);
            var quantity = Character.GetWeaponQuantity(weapon);
            if ((short)quantity < Ultima1World.QuantityCap)
                Character = Character.WithWeaponQuantity(weapon, unchecked((ushort)(quantity + 1)));
        }
        else if (tile == Ultima1SettlementTile.CastleFoodOffering)
            food = DonationCounter(Food, amount * FoodPerPence);

        FinishDrop(new(text.Read(DropDonation), false) { PlayDonationSound = Character.SoundEnabled }, food);
    }

    private static ushort DonationCounter(ushort value, int gain) =>
        (ushort)Math.Clamp((int)unchecked((short)(value + gain)), 0, Ultima1World.CounterCap);

    private void FinishDrop(Ultima1OutdoorResponse result, ushort? food = null)
    {
        DropPrompt = null;
        LastDropResult = result;
        var area = areas.ActiveArea;
        area.TakeStationaryTurn(area.State.Player with { Food = food ?? area.State.Player.Food });
    }
}
