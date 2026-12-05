namespace OpenSosaria.Data;

public sealed partial class Ultima1SurfaceSession
{
    private Ultima1OutdoorResponse Steal(Ultima1Settlement local)
    {
        BeginSettlementCommand();
        var text = RequireText();
        var area = areas.ActiveArea;
        var counter = local.CounterAt(area.State.Position);
        var player = area.State.Player;
        var label = text.Read(0xda0);

        Ultima1OutdoorResponse response;
        if (counter is not (55 or 57 or 59))
            response = new(label + text.Read(0xc14), Character.SoundEnabled);
        else if (local.IsCaughtStealing(Character.ClassIndex))
            response = new(label + "\n" + text.Read(0xd63), false);
        else if (counter == 57)
        {
            var amount = random.Roll(2, 31);
            var food = (ushort)Math.Clamp((int)unchecked((short)(player.Food + amount)), 0, 9999);
            player = player with { Food = food };
            response = new(FormattableString.Invariant(
                $"{label}\n{text.Read(0xc3a)}{amount}{text.Read(0xd8e)}\n{text.Read(0xd97)}"), false);
        }
        else if (counter == 55)
        {
            var index = random.Roll(1, 5);
            var name = TradeName(Ultima1Merchant.Armour, index, text);
            var quantity = Character.GetArmourQuantity(index);
            if ((short)quantity < 255)
                Character = Character.WithArmourQuantity(index, unchecked((ushort)(quantity + 1)));

            var article = index == 5 ? text.Read(0xd9d) : "";
            response = new(label + "\n" + text.Read(0xc3a) + article + name, false);
        }
        else
        {
            var index = random.Roll(1, 15);
            var name = TradeName(Ultima1Merchant.Weapons, index, text);
            var quantity = Character.GetWeaponQuantity(index);
            if ((short)quantity < 255)
                Character = Character.WithWeaponQuantity(index, unchecked((ushort)(quantity + 1)));

            var suffix = name.Length > 0 && char.ToUpperInvariant(name[0]) is 'A' or 'E' or 'I' or 'O' or 'U'
                ? "n" : "";
            var separator = name.Length > 8 ? "\n" : " ";
            response = new(label + "\n" + text.Read(0xd7d) + suffix + separator + name, false);
        }

        area.TakeStationaryTurn(player);
        return response;
    }
}
