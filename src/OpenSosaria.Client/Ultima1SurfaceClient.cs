using OpenSosaria.Core;
using static OpenSosaria.Client.Ultima1PreviewText;

namespace OpenSosaria.Client;

internal readonly record struct Ultima1Choice(char Key, string Label);

internal sealed partial class Ultima1SurfaceClient(Ultima1Session session, Action<Ultima1SoundCue> playCue)
{
    private const int PollInterval = 3;
    internal static readonly TimeSpan DosTick = TimeSpan.FromTicks(549_254);
    private const int AimPollLimit = 1500;
    private static readonly Ultima1Choice[] Commands =
    [
        new('a', Ui("Attack")), new('b', Ui("Board")), new('c', Ui("Cast")), new('d', Ui("Drop")), new('e', Ui("Enter")),
        new('f', Ui("Fire")), new('g', Ui("Get")), new('h', Ui("HyperJump")), new('i', Ui("Inform")),
        new('k', Ui("Klimb")), new('n', Ui("Noise")), new('o', Ui("Open")), new('q', Ui("SaveAndQuit")),
        new('r', Ui("Ready")), new('s', Ui("Steal")), new('t', Ui("Transact")), new('u', Ui("Unlock")),
        new('v', Ui("ViewChange")), new('x', Ui("Dismount")), new('z', Ui("Ztats")), new(' ', Ui("Pass"))
    ];

    private readonly List<string> messages = [];
    private uint reportedTurn = session.Turns;
    private char aim;
    private int aimPolls;
    private int pollTicks;

    internal Ultima1Session Session => session;
    internal IReadOnlyList<string> Messages => messages;
    internal bool IsHandoff => session.OverlayTransfer is not null && session.Space is null && session.Mondain is null;
    internal bool IsCommand => session.IsAlive && !IsHandoff && Prompt is null;
    internal object? Prompt => session.Space is { } space
        ? (object?)space.ZtatsPage ?? (space.Stage == Ultima1SpaceStage.Flight ? null : (object)space.Stage)
        : session.Mondain is { } mondain
            ? (object?)mondain.ZtatsPage ?? mondain.ReadyMenu ?? (object?)mondain.ReadyCategoryPrompt ??
                (mondain.NeedsDirection ? typeof(Ultima1MondainCommand) :
                    mondain.Stage == Ultima1MondainStage.Chamber ? null : (object)mondain.Stage)
            : aim != '\0' ? aim : (object?)session.CastPrompt ?? session.ReadyCategoryPrompt ??
        (object?)session.ReadyMenu ?? session.ZtatsPage ?? (object?)session.DropPrompt ??
        session.TradePrompt ?? (object?)session.CastleAudiencePrompt;
    internal bool Aiming => aim != '\0' || session.CastPrompt is not null || session.Mondain?.NeedsDirection == true;
    internal bool UsesDirections => IsCommand || Aiming || session.Space?.Stage == Ultima1SpaceStage.ShipChoice;
    internal Ultima1ZtatsPage? ZtatsPage => session.Space?.ZtatsPage ?? session.Mondain?.ZtatsPage ?? session.ZtatsPage;
    internal object? PromptContext => Prompt switch
    {
        Ultima1ZtatsPage page => page,
        Ultima1DropPrompt drop => drop.Stage,
        Ultima1TradePrompt trade => trade.Stage,
        Ultima1CastleAudiencePrompt audience => audience.Stage,
        Ultima1SpaceStage stage => stage,
        Ultima1MondainStage stage => stage,
        Type type => type,
        char command => command,
        object prompt => prompt.GetType(),
        _ => null
    };

    internal IReadOnlyList<string> PromptLines()
    {
        if (aim != '\0')
            return [aim == 'a' ? Ui("AttackDirection") : Ui("FireDirection")];
        if (session.CastPrompt is { } cast)
            return [cast.Text];
        if ((session.Mondain?.ReadyCategoryPrompt ?? session.ReadyCategoryPrompt) is { } category)
            return [category];
        if ((session.Mondain?.ReadyMenu ?? session.ReadyMenu) is { } ready)
            return [ready.Heading, ready.Prompt];
        if (ZtatsPage is { } ztats)
        {
            return [.. new[] { ztats.Heading, ztats.PlayerLine, ztats.Description }.OfType<string>(),
                .. ztats.Entries.Select(row => row.IsEquipped
                    ? $"{row.Name}  {row.Quantity}  ·  {Ui("Equipped")}" : $"{row.Name}  {row.Quantity}"),
                ztats.MoreLabel ?? ztats.ContinuePrompt];
        }
        if (session.Mondain?.NeedsDirection == true)
            return session.Mondain.Messages;
        if (session.DropPrompt is { } drop)
            return drop.Stage == Ultima1DropStage.Pence ? [.. drop.Lines, drop.AmountInput + "▏"] : drop.Lines;
        if (session.TradePrompt is { } trade)
            return trade.Stage == Ultima1TradeStage.FoodQuantity ? [.. trade.Lines, trade.QuantityInput + "▏"] : trade.Lines;
        if (session.CastleAudiencePrompt is { } audience)
            return audience.Stage == Ultima1CastleAudienceStage.Payment
                ? [.. audience.Lines, audience.PaymentInput + "▏"] : audience.Lines;
        return [];
    }

    internal IReadOnlyList<Ultima1Choice> Choices()
    {
        if (ZtatsPage is { } ztats)
            return [new('\r', ztats.MoreLabel is null ? Ui("Return") : Ui("NextPage"))];
        if (session.Space is { } space)
            return VitessePageDrawing ? [] : SpaceChoices(space);
        if (session.Mondain is { Stage: not Ultima1MondainStage.Chamber } mondain)
            return MondainSceneChoices(mondain.Stage);
        if (Aiming)
            return [new('\x1b', Ui("Cancel"))];
        if ((session.Mondain?.ReadyCategoryPrompt ?? session.ReadyCategoryPrompt) is not null)
            return [new('w', Ui("Weapon")), new('a', Ui("Armour")), new('s', Ui("Spell")), new('\x1b', Ui("Cancel"))];
        if ((session.Mondain?.ReadyMenu ?? session.ReadyMenu) is { } ready)
            return [.. ready.Choices.Select(item => new Ultima1Choice(item.Letter, item.Name)), new('\x1b', Ui("KeepEquipment"))];
        if (session.DropPrompt is { } drop)
            return drop.Stage switch
            {
                Ultima1DropStage.Category => [new('a', Ui("Armour")), new('w', Ui("Weapon")), new('p', Ui("Pence")), new('\x1b', Ui("Cancel"))],
                Ultima1DropStage.Pence => QuantityChoices(),
                _ => [.. drop.Choices.Select(item => new Ultima1Choice(item.Letter, item.Name)), new('\x1b', Ui("Cancel"))]
            };
        if (session.TradePrompt is { } trade)
            return trade.Stage switch
            {
                Ultima1TradeStage.BuyOrSell => [new('b', Ui("Buy")), new('s', Ui("Sell")), new('\x1b', Ui("Cancel"))],
                Ultima1TradeStage.FoodQuantity => QuantityChoices(),
                Ultima1TradeStage.TavernAdvice => [new('\r', Ui("Continue"))],
                _ => [.. trade.Offers.Select(item => new Ultima1Choice(item.Key,
                        item.ExperienceCost == 0 ? $"{item.Name}  ·  {item.Price}" :
                            Ui("ExperiencePrice", item.Name, item.Price, item.ExperienceCost))),
                    new('\x1b', Ui("Cancel"))]
            };
        if (session.CastleAudiencePrompt is { } audience)
            return audience.Stage switch
            {
                Ultima1CastleAudienceStage.Offer => [new('p', Ui("Pay")), new('s', Ui("Service")), new('\x1b', Ui("Cancel"))],
                Ultima1CastleAudienceStage.Payment => QuantityChoices(),
                _ => [new('\r', Ui("Continue"))]
            };
        return IsCommand ? Commands : [];
    }

    /// <summary>
    /// The program looks for a key now, as it does all the time in flight. It does not after a death, in the chamber's scenes, during the countdown, or while the
    /// jump to light speed and the pages of the flight are drawn.
    /// </summary>
    internal bool KeepsTime => IsHandoff || session.IsAlive && (session.Space is { } space ? !DrawsFlight(space) : session.Mondain?.SceneRuns != true);

    /// <summary>Whether the command to save and quit would save now: at the outdoor prompt.</summary>
    internal bool CanSaveCopy => IsCommand && session is { HasQuit: false, AreaEntry: null, Space: null, Mondain: null, OverlayTransfer: null };

    private bool DrawsFlight(Ultima1SpaceFlight space) => space.Stage == Ultima1SpaceStage.LiftOff || flightMarks.Count > 0 || VitessePageDrawing;

    internal bool Advance(int ticks) => Advance(ticks, DosTick * ticks);

    /// <summary>Advances by whole DOS timer ticks; flight, which keeps a finer pace, uses the elapsed time.</summary>
    internal bool Advance(int ticks, TimeSpan elapsed)
    {
        if (session.IsAlive)
            flightDeath = false;
        if (IsHandoff)
            return false;
        if (session.Space is { } space)
            return AdvanceSpace(space, ticks, elapsed);
        if (session.Mondain is { } mondain)
            return AdvanceMondain(mondain, ticks);
        if (!session.IsAlive)
        {
            session.AdvanceResurrection(ticks);
            CueLife();
            return ticks != 0;
        }

        var changed = false;
        pollTicks += ticks;
        while (pollTicks >= PollInterval)
        {
            pollTicks -= PollInterval;
            if (aim != '\0')
            {
                if (++aimPolls == AimPollLimit)
                {
                    Input('\0', OverworldAction.Wait);
                    changed = true;
                }
                continue;
            }

            if (IsCommand && session.AreaEntry is null)
            {
                AnimationPolls++;
                WaterScrolls++;
                changed = true;
            }
            var ready = session.ReadyCategoryPrompt is not null;
            var cast = session.CastPrompt is not null;
            if (session.PollIdle())
            {
                if (SoundOn)
                    playCue(Ultima1SoundCue.PromptTimeout);
                Report(ready ? session.LastReadyMessage : cast ? session.LastCastResult?.Text : Ui("Pass"));
                changed = true;
            }
            if (!session.IsAlive)
                break;
        }
        return changed;
    }

    internal void Input(char key, OverworldAction? direction = null)
    {
        if (!session.IsAlive || session.HasQuit || IsHandoff)
            return;

        key = char.ToLowerInvariant(key);
        if (session.Space is { } space)
        {
            InputSpace(space, key, direction);
            return;
        }
        if (session.Mondain is { } mondain)
        {
            InputMondain(mondain, key, direction);
            return;
        }
        if (aim != '\0')
        {
            var fire = aim == 'f';
            aim = '\0';
            ReportAttack(fire ? session.Fire(direction) : session.Attack(direction), fire);
        }
        else if (session.CastPrompt is not null)
        {
            var cast = session.ChooseCastDirection(direction);
            CueCast(cast);
            Report(cast.Text);
        }
        else if (session.ReadyCategoryPrompt is not null)
        {
            session.ChooseReadyCategory(EquipmentCategory(key));
            if (session.ReadyMenu is null)
                Report(session.LastReadyMessage);
        }
        else if (session.ReadyMenu is not null)
        {
            session.ChooseReadyItem(key is >= 'a' and <= 'z' ? key - 'a' : null);
            Report(session.LastReadyMessage);
        }
        else if (session.ZtatsPage is not null)
        {
            if (key is '\r' or ' ')
            {
                session.AdvanceZtats();
                if (session.ZtatsPage is null)
                    Report(Ui("Ztats"));
            }
        }
        else if (session.DropPrompt is not null)
        {
            session.EnterDropKey(PromptKey(key));
            if (session.DropPrompt is null)
                ReportCommand(session.LastDropResult);
        }
        else if (session.TradePrompt is not null)
        {
            session.EnterTradeKey(PromptKey(key));
            if (session.TradePrompt is null)
                Report(session.LastTradeResult?.Lines ?? []);
        }
        else if (session.CastleAudiencePrompt is not null)
        {
            session.EnterCastleAudienceKey(PromptKey(key));
            if (session.CastleAudiencePrompt is null)
            {
                if (session.LastCastleAudienceResult?.PlayRejectionSound == true)
                    playCue(Ultima1SoundCue.Rejection);
                Report(session.LastCastleAudienceResult?.Lines ?? []);
            }
        }
        else if (direction is { } movement)
            Move(movement);
        else
            Command(key);
    }

    private void Command(char key)
    {
        var indoors = session.AreaEntry is not null;
        var dungeon = session.AreaEntry is Ultima1DungeonEntry;
        switch (key)
        {
            case ' ':
                Move(OverworldAction.Wait);
                break;
            case 'a' when !dungeon && session.CanAimWeapon:
            case 'f' when session.CanAimVehicle:
                aim = key;
                aimPolls = 0;
                pollTicks = 0;
                break;
            case 'a':
                ReportAttack(session.Attack());
                break;
            case 'f':
                ReportAttack(session.Fire(null), vehicle: true);
                break;
            case '8': ReportAttack(session.Attack(OverworldAction.North)); break;
            case '2': ReportAttack(session.Attack(OverworldAction.South)); break;
            case '4': ReportAttack(session.Attack(OverworldAction.West)); break;
            case '6': ReportAttack(session.Attack(OverworldAction.East)); break;
            case 'b' when !indoors:
                SpaceEvent = Ultima1SpaceEvent.None;
                var boarded = session.Board();
                // OUT's Board (11fe) names the craft: "Mount" for the horse and cart, "Board" for the rest.
                var boardLine = DosPresentation && session.LastBoardedCraft is { } craft
                    ? Ui(craft.Mounted ? "Mount" : "Board") + " " + craft.Name
                    : Ui("Board");
                Report(boarded switch
                {
                    Ultima1BoardOutcome.AlreadyMounted => [Ui("AlreadyAboard")],
                    Ultima1BoardOutcome.NoTransport => [Ui("NoTransport")],
                    Ultima1BoardOutcome.MissingGems when DosPresentation && session.LastBoardedCraft is not null =>
                        [boardLine, Ui("MissingGems")],
                    Ultima1BoardOutcome.MissingGems => [Ui("MissingGems")],
                    _ => new[] { boardLine }
                });
                break;
            case 'b' or 'e' or 'x' when indoors:
                session.TakeAction(OverworldAction.Wait);
                Report(key switch { 'b' => Ui("BoardRefusal"), 'e' => Ui("EnterRefusal"), _ => Ui("DismountRefusal") });
                break;
            case 'c':
                session.StartCast();
                if (session.CastPrompt is null)
                {
                    CueCast(session.LastCastResult);
                    Report(session.LastCastResult?.Text);
                }
                break;
            case 'e' when !indoors:
                var enter = session.Enter();
                if (enter.Signpost is { } signpost)
                {
                    CueSignpost(signpost);
                    Report([.. signpost.Inscription,
                        .. (signpost.RewardName is { } name ? new[] { $"+{signpost.Amount} {name}" } : Array.Empty<string>())]);
                }
                else
                    Report(enter.Landmark is { } site ? Ui("SiteEntered", site.Name) : Ui("NoEntrance"));
                break;
            case 'i':
                Report(session.InformAndSearch().Description);
                break;
            case 'q':
                if (!session.TrySaveAndQuit())
                {
                    if (session.LastSaveRefusal is { } refusal)
                        ReportCommand(refusal);
                    else
                        Report(session.SaveError?.Message);
                }
                break;
            case 'r':
                session.StartReady();
                break;
            case 'u' when session.AreaEntry is Ultima1SettlementEntry:
                var unlock = session.UnlockSettlementCell();
                if (unlock == Ultima1SettlementUnlockOutcome.Unlocked && SoundOn)
                    playCue(Ultima1SoundCue.ContainerOpened);
                Report(unlock switch
                {
                    Ultima1SettlementUnlockOutcome.NoLock => Ui("NoLock"),
                    Ultima1SettlementUnlockOutcome.NoKey => Ui("NeedKey"),
                    Ultima1SettlementUnlockOutcome.WrongLock => Ui("WrongKey"),
                    _ => Ui("Unlocked")
                });
                break;
            case 'x' when !indoors:
                Report(session.ExitTransport() switch
                {
                    Ultima1ExitTransportOutcome.OnFoot => Ui("AlreadyOnFoot"),
                    Ultima1ExitTransportOutcome.CannotExitHere => Ui("CannotDismount"),
                    _ => Ui("Dismounted")
                });
                break;
            case 'z':
                session.OpenZtats();
                break;
            default:
                var command = key switch
                {
                    'd' => Ultima1OutdoorCommand.Drop, 'g' => Ultima1OutdoorCommand.Get,
                    'h' => Ultima1OutdoorCommand.HyperJump, 'k' => Ultima1OutdoorCommand.Klimb,
                    'n' => Ultima1OutdoorCommand.Noise, 'o' => Ultima1OutdoorCommand.Open,
                    's' => Ultima1OutdoorCommand.Steal, 't' => Ultima1OutdoorCommand.Transact,
                    'u' => Ultima1OutdoorCommand.Unlock, 'v' => Ultima1OutdoorCommand.ViewChange,
                    '\x1b' => Ultima1OutdoorCommand.Escape, _ => Ultima1OutdoorCommand.Unrecognized
                };
                var response = session.TakeAction(command);
                if (Prompt is null)
                    ReportCommand(response);
                break;
        }
    }

    private void ReportCommand(Ultima1OutdoorResponse? response)
    {
        if (response is { PlayRejectionSound: true })
            playCue(Ultima1SoundCue.Rejection);
        if (response is { PlayTrapSound: true })
            playCue(Ultima1SoundCue.Trap);
        if (response is { PlayDonationSound: true })
            playCue(Ultima1SoundCue.Donation);
        if (response is { ContainerOpened: true } && SoundOn)
            playCue(Ultima1SoundCue.ContainerOpened);
        if (response is { CoffinLooted: true } && SoundOn)
            playCue(Ultima1SoundCue.CoffinOpened);
        Report(response?.Text);
    }

    private void Move(OverworldAction movement)
    {
        var result = session.TakeAction(movement);
        if (result is OverworldOutcome.ImpassableTerrain or OverworldOutcome.MapBoundary &&
            session.AreaEntry is null && session.Character.SoundEnabled)
            playCue(Ultima1SoundCue.BlockedMove);
        CueMove(movement, result);

        var label = Ui(DirectionLabel(movement));
        var message = result switch
        {
            OverworldOutcome.Waited => Ui("Pass"),
            OverworldOutcome.Occupied => Ui("Occupied", label),
            OverworldOutcome.ImpassableTerrain or OverworldOutcome.MapBoundary => Ui("Blocked", label),
            OverworldOutcome.Exited => Ui("LeftSettlement", label),
            _ => label
        };
        if (result == OverworldOutcome.Exited && session.LastSettlementRescue is { } rescue)
        {
            Report(message, Ui("PrincessRescued"),
                rescue.TimeMachineDisclosed ? Ui("TimeMachineDisclosed") : null);
        }
        else
            Report(message);
    }

    private void Report(params string?[] lines) => Report((IEnumerable<string?>)lines);

    private void Report(IEnumerable<string?> lines)
    {
        messages.AddRange(lines.OfType<string>().Where(line => !string.IsNullOrWhiteSpace(line)));
        PlayResultCues();
        if (reportedTurn == session.Turns)
            return;
        reportedTurn = session.Turns;
        AdvanceAnimation();
        CueTurnAttacks();
        CueLife();
        messages.AddRange(session.LastSettlementMessages);
        foreach (var attack in session.LastDungeonAttacks)
            messages.AddRange(attack.Lines);
        foreach (var attack in session.LastHostileAttacks)
            messages.Add(attack.ReachedPlayer ? Ui("MonsterDamage", attack.Damage) : Ui("MonsterMissed"));
    }

    private static char PromptKey(char key) => key == '\0' ? '\x1b' : key;

    internal string DirectionLabel(OverworldAction action) => session.AreaEntry is Ultima1DungeonEntry ? action switch
    {
        OverworldAction.North => "Forward", OverworldAction.South => "TurnAround",
        OverworldAction.West => "TurnLeft", OverworldAction.East => "TurnRight",
        _ => action.ToString()
    } : session.Space is { } space ? SpaceDirectionLabel(space, action) : action.ToString();

    private void ReportAttack(Ultima1AttackResult result, bool vehicle = false)
    {
        CueAttack(result, vehicle);
        if (result.Outcome == Ultima1AttackOutcome.Missed && session.Character.SoundEnabled)
            playCue(Ultima1SoundCue.AttackMissed);
        else if (result.Outcome is Ultima1AttackOutcome.Hit or Ultima1AttackOutcome.Killed && session.Character.SoundEnabled)
            playCue(Ultima1SoundCue.AttackHit);

        Report(result.Dungeon?.Text ?? (result.Outcome switch
        {
            Ultima1AttackOutcome.UnavailableWeapon => Ui("WeaponUnavailable"),
            Ultima1AttackOutcome.UnavailableVehicle => Ui("FireRefusal"),
            Ultima1AttackOutcome.InvalidDirection => Ui("AttackCancelled"),
            Ultima1AttackOutcome.NoTarget => Ui("NoTarget"),
            Ultima1AttackOutcome.Missed => Ui("AttackMissed"),
            Ultima1AttackOutcome.Hit => Ui("AttackHit", result.Damage),
            Ultima1AttackOutcome.Killed => Ui("AttackKilled", result.Damage),
            _ => throw new ArgumentOutOfRangeException(nameof(result))
        }));
    }

    private static Ultima1Choice[] QuantityChoices() =>
        [.. "1234567890".Select(digit => new Ultima1Choice(digit, digit.ToString())),
            new('\b', Ui("Erase")), new('\r', Ui("Confirm"))];
}
