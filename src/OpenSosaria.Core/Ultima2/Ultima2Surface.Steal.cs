namespace OpenSosaria.Core;

internal enum Ultima2StealMessage { Direction, Failed, Key, Armour, Weapon }

internal sealed partial class Ultima2Surface
{
    private const int ThiefProfession = 3;
    private const int StealRollLimit = 128;
    private const int ShopQuadrant = Ultima2SurfaceMap.Width / 2;

    private Ultima2SurfaceResult ResolveSteal(int dx, int dy)
    {
        if (StealProbe(dx, dy, 1) is not (PlainCounterTile or >= FirstDecoratedCounterTile) ||
            StealProbe(dx, dy, 2) != MerchantTile)
            return FailedSteal();

        // [?] Research the manual's Agility rule in other editions. DOS tests profession and random bytes.
        if (Trade.Profession != ThiefProfession && random() >= StealRollLimit || random() >= StealRollLimit ||
            Map.Actors[0].Selector == PursuingActor || Y >= ShopQuadrant)
            return FailedSteal();

        if (Area == Ultima2EarthArea.Village && X >= ShopQuadrant)
        {
            Keys = (Keys + 1) % StockLimit;
            LastDialogue = stealText?.Invoke(Ultima2StealMessage.Key);
            return Ultima2SurfaceResult.StoleKey;
        }

        if (Area == Ultima2EarthArea.Town)
        {
            if (X < ShopQuadrant)
            {
                AddStock(Trade.Weapons, (random() & 7) + 1, 1);
                LastDialogue = stealText?.Invoke(Ultima2StealMessage.Weapon);
                return Ultima2SurfaceResult.StoleWeapon;
            }

            AddStock(Trade.Armour, (random() & 3) + 1, 1);
            LastDialogue = stealText?.Invoke(Ultima2StealMessage.Armour);
            return Ultima2SurfaceResult.StoleArmour;
        }

        return FailedSteal();
    }

    private byte? StealProbe(int dx, int dy, int distance)
    {
        var x = unchecked((byte)(X + dx * distance));
        var y = unchecked((byte)(Y + dy * distance));
        var index = y * Ultima2SurfaceMap.Width + x;
        return index < Map.Cells.Length ? Map.Cells[index] : null;
    }

    private Ultima2SurfaceResult FailedSteal()
    {
        LastDialogue = stealText?.Invoke(Ultima2StealMessage.Failed);
        if ((random() & 7) == 0 && Area != Ultima2EarthArea.Surface)
        {
            // The direction-poll high byte is zero for immediate headless input.
            // Delayed DOS input's additional selector write belongs to the direction-timing work.
            AlertGuards(0);
        }
        return Ultima2SurfaceResult.StealFailed;
    }
}
