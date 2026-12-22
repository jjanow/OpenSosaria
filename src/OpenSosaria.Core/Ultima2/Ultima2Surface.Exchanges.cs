namespace OpenSosaria.Core;

/// <summary>An Offer recipient is waiting for a digit specifying hundreds of gold.</summary>
public sealed record Ultima2OfferPrompt(string? Text);

internal enum Ultima2ExchangeMessage
{
    Get, NothingToGet, WeaponPile, ArmourPile, EmptyPile, Direction, NoRecipient, Amount,
    InsufficientGold, Thanks, Quicksword, EarnRing, Ring, WeaponGift, AttributeGift
}

internal sealed partial class Ultima2Surface
{
    private const int ArmourPileDisplayCode = 42;
    private const int WeaponPileDisplayCode = 44;
    private const int ExchangeEra = 3;
    private const int QuickswordWeapon = 9;
    private const int QuestPrice = 500;
    private const int OfferUnit = 100;
    private const byte QuickswordSeller = 129;
    private const byte RingSeller = 130;
    private const byte WeaponGiver = 131;

    private readonly byte[] packedAttributes =
    [
        combat.PackedStrength, combat.PackedAgility, packedStamina, trade?.PackedCharisma ?? 0,
        packedWisdom, trade?.PackedIntelligence ?? 0
    ];
    private byte offerSelector;

    public IReadOnlyList<byte> PackedAttributes => packedAttributes;
    public Ultima2OfferPrompt? OfferPrompt { get; private set; }

    private Ultima2SurfaceResult Get(byte centerTile)
    {
        var code = DisplayCode(centerTile);
        LastDialogue = exchangeText?.Invoke(Ultima2ExchangeMessage.Get);
        if (code is not (ArmourPileDisplayCode or WeaponPileDisplayCode))
        {
            if (exchangeText is not null)
                LastDialogue += exchangeText(Ultima2ExchangeMessage.NothingToGet);
            return Ultima2SurfaceResult.NothingToGet;
        }

        var weapon = code == WeaponPileDisplayCode;
        Map.SetCell(X, Y, GrassTile);
        if (exchangeText is not null)
            LastDialogue += exchangeText(weapon ? Ultima2ExchangeMessage.WeaponPile : Ultima2ExchangeMessage.ArmourPile);
        var id = random() & (weapon ? 7 : 3);
        if (id == 0)
        {
            if (exchangeText is not null)
                LastDialogue += exchangeText(Ultima2ExchangeMessage.EmptyPile);
            return Ultima2SurfaceResult.EmptyPile;
        }

        AddStock(weapon ? Trade.Weapons : Trade.Armour, id, 1);
        return weapon ? Ultima2SurfaceResult.GotWeapon : Ultima2SurfaceResult.GotArmour;
    }

    private Ultima2SurfaceResult ResolveOffer(int dx, int dy)
    {
        var x = X + dx;
        var y = Y + dy;
        var actors = Map.Actors;
        var slot = Array.FindLastIndex(actors, actor => actor.Tile != 0 && actor.X == x && actor.Y == y);
        if (slot <= 0)
            return ExchangeReply(Ultima2SurfaceResult.OfferNoTarget, Ultima2ExchangeMessage.NoRecipient);

        offerSelector = actors[slot].Selector;
        OfferPrompt = new(exchangeText?.Invoke(Ultima2ExchangeMessage.Amount));
        LastDialogue = OfferPrompt.Text;
        return Ultima2SurfaceResult.AwaitingOfferInput;
    }

    public Ultima2SurfaceResult PressOfferKey(char key)
    {
        if (OfferPrompt is null)
            throw new InvalidOperationException("No gold offer is waiting for input.");
        if (key is < '0' or > '9')
            return Ultima2SurfaceResult.AwaitingOfferInput;

        var digit = key - '0';
        var price = digit * OfferUnit;
        var result = TryDebit(price) ? RewardOffer(price, digit) :
            ExchangeReply(Ultima2SurfaceResult.OfferInsufficientGold, Ultima2ExchangeMessage.InsufficientGold);
        OfferPrompt = null;
        ReportRefusal(result);
        UpdateWorld(Map.Cell(X, Y));
        return IsDead ? Ultima2SurfaceResult.Died : result;
    }

    private Ultima2SurfaceResult RewardOffer(int price, int digit)
    {
        if (Area != Ultima2EarthArea.Town || World != ExchangeEra || offerSelector < FirstDialogueActor)
            return ExchangeReply(Ultima2SurfaceResult.OfferAccepted, Ultima2ExchangeMessage.Thanks);

        switch (offerSelector)
        {
            case QuickswordSeller when price >= QuestPrice:
                Trade.Weapons[QuickswordWeapon - 1] = 1;
                return ExchangeReply(Ultima2SurfaceResult.OfferRewarded, Ultima2ExchangeMessage.Quicksword);
            case RingSeller when price >= QuestPrice:
                if (RingQuestFlag == 0)
                    return ExchangeReply(Ultima2SurfaceResult.OfferRingNotEarned, Ultima2ExchangeMessage.EarnRing);
                items[Ring] = 1;
                return ExchangeReply(Ultima2SurfaceResult.OfferRewarded, Ultima2ExchangeMessage.Ring);
            case QuickswordSeller or RingSeller:
                break;
            case WeaponGiver:
                AddStock(Trade.Weapons, (random() & 7) + 1, 1);
                return ExchangeReply(Ultima2SurfaceResult.OfferRewarded, Ultima2ExchangeMessage.WeaponGift);
            default:
                var attribute = random() & 7;
                if (attribute >= packedAttributes.Length)
                    break;
                IncreaseAttribute(attribute, digit);
                return ExchangeReply(Ultima2SurfaceResult.OfferRewarded, Ultima2ExchangeMessage.AttributeGift);
        }

        return ExchangeReply(Ultima2SurfaceResult.OfferAccepted, Ultima2ExchangeMessage.Thanks);
    }

    private void IncreaseAttribute(int attribute, int digit)
    {
        var packed = packedAttributes[attribute];
        var value = (packed >> 4) * 10 + (packed & 15);
        var carry = 0;
        for (var addition = 0; addition < 4; addition++)
        {
            value += digit + carry;
            carry = value / StockLimit;
            value %= StockLimit;
        }
        packedAttributes[attribute] = (byte)((value / 10 << 4) | value % 10);
    }

    private Ultima2SurfaceResult ExchangeReply(Ultima2SurfaceResult result, Ultima2ExchangeMessage message)
    {
        LastDialogue = exchangeText?.Invoke(message);
        return result;
    }
}
