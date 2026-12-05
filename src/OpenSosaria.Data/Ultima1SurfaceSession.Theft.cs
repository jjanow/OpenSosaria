namespace OpenSosaria.Data;

public sealed partial class Ultima1SurfaceSession
{
    private Ultima1OutdoorResponse Get(Ultima1Settlement local)
    {
        BeginSettlementCommand();
        var text = RequireText();
        var area = areas.ActiveArea;
        var player = area.State.Player;
        var label = text.Read(0xc25);
        var cache = local.IsTown ? (byte)0 : local.CacheAtOrNextTo(area.State.Position);

        Ultima1OutdoorResponse response;
        if (local.IsTown)
            response = new(label + text.Read(0xc29) + text.Read(0x235), Character.SoundEnabled);
        else if (cache == 0)
            response = new(label + text.Read(0xc14), false);
        else if (local.CachePermissions == 0)
            response = new(label + "\n" + text.Read(0xbef) + "\n" + text.Read(0xc08), Character.SoundEnabled);
        else
        {
            local.CachePermissions--;
            response = new(label + "\n" + TakeCacheReward(cache, text, ref player), false);
        }

        area.TakeStationaryTurn(player);
        return response;
    }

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
        else
            response = new(label + "\n" + TakeCacheReward(counter, text, ref player), false);

        area.TakeStationaryTurn(player);
        return response;
    }

    private string TakeCacheReward(byte cache, Ultima1DosText text, ref SurfaceTravel player)
    {
        if (cache == 57)
        {
            var amount = random.Roll(2, 31);
            var food = (ushort)Math.Clamp((int)unchecked((short)(player.Food + amount)), 0, 9999);
            player = player with { Food = food };
            return FormattableString.Invariant($"{text.Read(0xc3a)}{amount}{text.Read(0xd8e)}\n{text.Read(0xd97)}");
        }

        if (cache == 55)
        {
            var index = random.Roll(1, 5);
            var name = TradeName(Ultima1Merchant.Armour, index, text);
            var quantity = Character.GetArmourQuantity(index);
            if ((short)quantity < 255)
                Character = Character.WithArmourQuantity(index, unchecked((ushort)(quantity + 1)));

            var article = index == 5 ? text.Read(0xd9d) : "";
            return text.Read(0xc3a) + article + name;
        }

        var weapon = random.Roll(1, 15);
        var weaponName = TradeName(Ultima1Merchant.Weapons, weapon, text);
        var weaponQuantity = Character.GetWeaponQuantity(weapon);
        if ((short)weaponQuantity < 255)
            Character = Character.WithWeaponQuantity(weapon, unchecked((ushort)(weaponQuantity + 1)));

        var suffix = weaponName.Length > 0 && char.ToUpperInvariant(weaponName[0]) is 'A' or 'E' or 'I' or 'O' or 'U'
            ? "n" : "";
        var separator = weaponName.Length > 8 ? "\n" : " ";
        return text.Read(0xd7d) + suffix + separator + weaponName;
    }
}
