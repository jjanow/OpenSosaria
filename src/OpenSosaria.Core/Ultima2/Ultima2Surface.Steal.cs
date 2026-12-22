namespace OpenSosaria.Core;

internal enum Ultima2StealMessage { Direction, Failed, Food, Armour, Weapon }

internal sealed partial class Ultima2Surface
{
    private const int ThiefProfession = 3;
    private const int ThiefAgilityMultiplier = 3;
    private const int ShopQuadrant = Ultima2SurfaceMap.Width / 2;

    private Ultima2SurfaceResult ResolveSteal(int dx, int dy, ushort emptyDirectionPolls)
    {
        if (StealProbe(dx, dy, 1) is not (PlainCounterTile or >= FirstDecoratedCounterTile) ||
            StealProbe(dx, dy, 2) != MerchantTile)
            return FailedSteal(emptyDirectionPolls, nothingThere: true);

        var agility = PackedAmount(combat.PackedAgility);
        if (Trade.Profession == ThiefProfession)
            agility *= ThiefAgilityMultiplier;
        if (random() > agility || Map.Actors[0].Selector == PursuingActor)
            return FailedSteal(emptyDirectionPolls);

        if (Area == Ultima2EarthArea.Town && X >= ShopQuadrant && Y >= ShopQuadrant &&
            Vehicle == Ultima2Vehicle.OnFoot)
        {
            Vehicle = Ultima2Vehicle.Horse;
            return Ultima2SurfaceResult.StoleHorse;
        }

        if (Y >= ShopQuadrant)
            return FailedSteal(emptyDirectionPolls, nothingThere: true);

        if (Area == Ultima2EarthArea.Village && X >= ShopQuadrant)
        {
            Food = (Food + FoodBundle) % (FoodBundle * StockLimit);
            LastDialogue = stealText?.Invoke(Ultima2StealMessage.Food);
            return Ultima2SurfaceResult.StoleFood;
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

        return FailedSteal(emptyDirectionPolls, nothingThere: true);
    }

    private byte? StealProbe(int dx, int dy, int distance)
    {
        var x = unchecked((byte)(X + dx * distance));
        var y = unchecked((byte)(Y + dy * distance));
        var index = y * Ultima2SurfaceMap.Width + x;
        return index < Map.Cells.Length ? Map.Cells[index] : null;
    }

    private Ultima2SurfaceResult FailedSteal(ushort emptyDirectionPolls, bool nothingThere = false)
    {
        LastDialogue = stealText?.Invoke(Ultima2StealMessage.Failed);
        if (nothingThere)
            report?.Invoke(Ultima2TurnEvent.CommandRefused);
        if ((random() & 7) == 0 && Area != Ultima2EarthArea.Surface)
        {
            var pursuitIndex = emptyDirectionPolls >> 8;
            AlertGuards(pursuitIndex);

            // The next two fields after the selector array are the saved movement deltas.
            // Limit the delayed write to the actor table.
            var actors = Map.Actors;
            var field = pursuitIndex / actors.Length;
            var slot = pursuitIndex % actors.Length;
            if (field == 1)
                actors[slot] = actors[slot] with { DeltaX = PursuingActor };
            else if (field == 2)
                actors[slot] = actors[slot] with { DeltaY = PursuingActor };
        }
        return Ultima2SurfaceResult.StealFailed;
    }
}
