using static OpenSosaria.Core.Ultima1Text;

namespace OpenSosaria.Core;

public sealed partial class Ultima1Session
{
    private const int RescueReward = 500;
    private const int RescueDisclosureVessels = 20;
    private const int RescueDisclosureExperience = 7000;
    private const int TimeMachineLimit = 9;
    private const int TimeMachinePlacementAttempts = 500;

    private readonly Func<int, byte[]>? readSettlement;
    private Ultima1Settlement? settlement;

    public Ultima1SettlementState? CurrentSettlement => settlement?.Capture(areas.ActiveArea.State.Position);
    public IReadOnlyList<string> LastSettlementMessages => settlement?.Messages.ToArray() ?? [];
    public IReadOnlyList<Ultima1SettlementActor> LastGuardAttacks => settlement?.GuardAttacks.ToArray() ?? [];
    /// <summary>The settlement pass's sounds in the last command: people's steps, then guard swings and landed blows.</summary>
    public IReadOnlyList<Ultima1SettlementSound> LastSettlementSounds => settlement?.Sounds.ToArray() ?? [];
    public Ultima1SettlementRescue? LastSettlementRescue { get; private set; }

    /// <summary>Copies the entire settlement in draw order, including residents and the player.</summary>
    public OverworldMap<ushort>? CaptureSettlementViewport() =>
        settlement?.CaptureViewport(areas.ActiveArea.State.Position);

    private void EnterSettlement(Ultima1SettlementEntry entry)
    {
        var local = new Ultima1Settlement(entry, random, rules.Text);
        var outside = session.State;
        var destination = new OverworldSession<byte, SurfaceTravel>(entry.Layout, outside with { Position = entry.Position },
            new((turn, _, _) =>
            {
                Character = local.Advance(turn.Position, Character);
                CheckForDeath(turn.Player.Food);
                return turn.Player;
            })
            {
                ResolveMove = (position, _) =>
                    (position, local.MovementBlocker(position, areas.ActiveArea.State.Position)),
                BlockedMovementAdvancesTurn = true,
                CanExit = (_, _) => true,
                AdvanceArrival = (turn, _) => turn.Player
            });

        areas.TravelTo(destination, outside.Player);
        AreaEntry = entry;
        settlement = local;
        LastSettlementRescue = null;
        hostileAttacks.Clear();
    }

    private (OverworldSession<byte, SurfaceTravel>, SurfaceTravel) ReturnFromSettlement(
        OverworldSession<byte, SurfaceTravel> departing, OverworldAction _)
    {
        if (settlement!.CanRescue(departing.State.Position))
        {
            var disclose = (short)Character.EnemyVesselsDestroyed >= RescueDisclosureVessels &&
                (short)Experience >= RescueDisclosureExperience;
            Coin = unchecked((ushort)(Coin + RescueReward));
            Character = Character.WithHitPoints(unchecked((ushort)(Character.HitPoints + RescueReward)));
            Experience = unchecked((ushort)(Experience + RescueReward));
            LastSettlementRescue = new(disclose, disclose ? GrantTimeMachine() : null);
        }
        return (session, departing.State.Player);
    }

    private (int X, int Y)? GrantTimeMachine()
    {
        const int timeMachine = Ultima1Transport.TimeMachine;
        var count = (short)Character.GetTransportQuantity(timeMachine);
        if (count >= TimeMachineLimit)
            return null;
        Character = Character.WithTransportQuantity(timeMachine, unchecked((ushort)(count + 1)));

        var continent = Continent(Position);
        var originX = (continent & 1) != 0 ? Ultima1World.ContinentWidth - 1 : 0;
        var originY = (continent & 2) != 0 ? Ultima1World.ContinentHeight - 1 : 0;
        for (var attempt = 0; attempt < TimeMachinePlacementAttempts; attempt++)
        {
            var x = originX + random.Roll(12, 21);
            var y = originY + random.Roll(11, 15);
            if (SurfaceFrame((x, y), firstSlot: 1) != Ultima1SurfaceFrame.Woods)
                continue;
            if (objects.Count == Ultima1SurfaceObjects.Capacity)
                return null;

            objects.Append(new(Ultima1SurfaceFrame.TimeMachine, Ultima1SurfaceFrame.Woods, (ushort)x, (ushort)y, 0));
            return (x, y);
        }
        return null;
    }

    /// <summary>Tries the lock underfoot and spends a settlement turn.</summary>
    public Ultima1SettlementUnlockOutcome UnlockSettlementCell()
    {
        var local = settlement ?? throw new InvalidOperationException("The character is outside a settlement.");
        BeginSettlementCommand();
        var outcome = local.Unlock(areas.ActiveArea.State.Position);
        areas.TakeAction(OverworldAction.Wait);
        return outcome;
    }

    private Ultima1OutdoorResponse Get(Ultima1Settlement local)
    {
        BeginSettlementCommand();
        var text = RequireText();
        var area = areas.ActiveArea;
        var player = area.State.Player;
        var label = text.Read(GetCommand);
        var cache = local.IsTown ? (byte)0 : local.CacheAtOrNextTo(area.State.Position);

        Ultima1OutdoorResponse response;
        if (local.IsTown)
            response = new(label + text.Read(GetInTown) + text.Read(QuestionMark), Character.SoundEnabled);
        else if (cache == 0)
            response = new(label + text.Read(NothingHere), false);
        else if (local.CachePermissions == 0)
            response = new(label + "\n" + text.Read(CacheRefusedLine1) + "\n" + text.Read(CacheRefusedLine2),
                Character.SoundEnabled);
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
        var label = text.Read(StealCommand);

        Ultima1OutdoorResponse response;
        if (counter is not (Ultima1SettlementTile.ArmourCache or Ultima1SettlementTile.FoodCache or
            Ultima1SettlementTile.WeaponCache))
            response = new(label + text.Read(NothingHere), Character.SoundEnabled);
        else if (local.IsCaughtStealing(Character.ClassIndex))
            response = new(label + "\n" + text.Read(CaughtStealing), false);
        else
            response = new(label + "\n" + TakeCacheReward(counter, text, ref player), false);

        area.TakeStationaryTurn(player);
        return response;
    }

    private string TakeCacheReward(byte cache, Ultima1TextCatalogue text, ref SurfaceTravel player)
    {
        if (cache == Ultima1SettlementTile.FoodCache)
        {
            var amount = random.Roll(2, 31);
            var food = (ushort)Math.Clamp((int)unchecked((short)(player.Food + amount)), 0, Ultima1World.CounterCap);
            player = player with { Food = food };
            return FormattableString.Invariant(
                $"{text.Read(FoundPrefix)}{amount}{text.Read(FoundFoodUnit)}\n{text.Read(FoundFoodSuffix)}");
        }

        if (cache == Ultima1SettlementTile.ArmourCache)
        {
            var index = random.Roll(1, 5);
            var name = TradeName(Ultima1Merchant.Armour, index, text);
            var quantity = Character.GetArmourQuantity(index);
            if ((short)quantity < Ultima1World.QuantityCap)
                Character = Character.WithArmourQuantity(index, unchecked((ushort)(quantity + 1)));

            var article = index == 5 ? text.Read(FoundArmourArticle) : "";
            return text.Read(FoundPrefix) + article + name;
        }

        var weapon = random.Roll(1, 15);
        var weaponName = TradeName(Ultima1Merchant.Weapons, weapon, text);
        var weaponQuantity = Character.GetWeaponQuantity(weapon);
        if ((short)weaponQuantity < Ultima1World.QuantityCap)
            Character = Character.WithWeaponQuantity(weapon, unchecked((ushort)(weaponQuantity + 1)));

        var suffix = weaponName.Length > 0 && char.ToUpperInvariant(weaponName[0]) is 'A' or 'E' or 'I' or 'O' or 'U'
            ? "n" : "";
        var separator = weaponName.Length > 8 ? "\n" : " ";
        return text.Read(FoundWeaponPrefix) + suffix + separator + weaponName;
    }
}
