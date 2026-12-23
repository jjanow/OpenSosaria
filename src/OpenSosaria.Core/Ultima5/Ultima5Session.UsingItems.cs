using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>Use (overlay CAST). See docs/re/ultima5/items.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Lord British's three things while they are worn or held, which is a spell in force. The Crown's is <see cref="CrownAura"/>.</summary>
    private const byte AmuletAura = 0x0E, BadgeAura = 0x1D;

    /// <summary>The list of items: eight scrolls, eight potions, and then these (b9ee).</summary>
    private const int FirstPotion = 8, CarpetItem = 16, SkullKeyItem = 17, AmuletItem = 18, CrownItem = 19, SceptreItem = 20, FirstStone = 21, FirstShard = 29, SpyglassItem = 32,
        PlansItem = 33, SextantItem = 34, WatchItem = 35, BadgeItem = 36, BoxItem = 37;

    /// <summary>Use (CAST_d712).</summary>
    internal async Task UseItem()
    {
        const int listHeight = 8;
        CountItems();
        var first = FindOwned(AnyMember, Ultima5ThingList.Items, -1);
        if (first == -1)
        {
            PrintText("use-nothing");
            return;
        }
        PrintText("use-item");
        OpenMiddleEdge();
        SelectWindow(PartyWindow);
        ShowTitle(text["use-title"]);
        ShowItemWindow(listHeight);
        var item = await ChooseFromList(Ultima5ThingList.Items, AnyMember, first);
        LeaveList();
        if (item < 0)
            return;
        var result = item switch
        {
            < FirstPotion => await ReadScroll(item),
            < CarpetItem => await DrinkPotion(item - FirstPotion),
            _ => MagicResult.Succeeded
        };
        switch (item)
        {
            case CarpetItem: BoardCarpet(); break;
            case SkullKeyItem: result = await UseSkullKey(); break;
            case AmuletItem: Wear("use-amulet", "use-amulet-worn", AmuletAura); break;
            case CrownItem: Wear("use-crown", "use-crown-worn", CrownAura); break;
            case SceptreItem: await WieldSceptre(); break;
            case >= FirstStone and < FirstShard: BuryMoonstone(item - FirstStone); break;
            case >= FirstShard and < SpyglassItem: CastShard(item - FirstShard); break;
            case SpyglassItem: await UseSpyglass(); break;
            case PlansItem: UsePlans(); break;
            case SextantItem: UseSextant(); break;
            case WatchItem: ReadWatch(); break;
            case BadgeItem: WearBadge(); break;
            case BoxItem: PrintText("use-box"); break;
        }
        if (result != MagicResult.Failed)
            return;
        PrintText("use-failed");
        SoundFailure();
    }

    private bool IsNight => State.Hour is < 6 or > 18;

    /// <summary>A magic carpet is laid out and boarded.</summary>
    private void BoardCarpet()
    {
        const byte carpet = 0x14, ships = 0x20;
        PrintText("use-carpet");
        if (!State.IsOnMap || State.Cell(State.Y, State.X) == Mountains)
            PrintText("use-carpet-not-here");
        else if (State.Vehicle != OnFoot)
            PrintText((State.Vehicle & 0xF8) == ships ? "use-carpet-ship" : "use-carpet-on-foot");
        else
        {
            PrintText("use-carpet-boarded");
            State.Vehicle = (byte)(carpet + Random.Next(1));
            State.Carpets--;
        }
    }

    /// <summary>A skull key opens a magic lock. It is used up wherever it is tried.</summary>
    private async Task<MagicResult> UseSkullKey()
    {
        State.SkullKeys--;
        PrintText("use-key");
        if (State.IsInDungeon)
        {
            PrintText("use-key-not-here");
            return MagicResult.Succeeded;
        }
        var result = await UnlockByMagic();
        if (result != MagicResult.Failed && !State.IsInFight)
            FlashCell(State.StepY, State.StepX);
        return result;
    }

    /// <summary>Puts on what is in force until another spell is, or takes it off.</summary>
    private void Wear(string name, string worn, byte aura)
    {
        PrintText(name);
        if (TakeOffAura(aura))
            return;
        PrintText(worn);
        PrintText("use-of-british");
        Enchant(aura, turns: None, sound: 9);
    }

    /// <summary>CAST_d6e4.</summary>
    private bool TakeOffAura(byte aura)
    {
        if (State.Aura != aura)
            return false;
        PrintText("use-removed");
        State.Aura = State.AuraTurns = 0;
        PartyChanged = true;
        return true;
    }

    private void WearBadge()
    {
        PrintText("use-badge");
        if (TakeOffAura(BadgeAura))
            return;
        PrintText("use-badge-worn");
        (State.Aura, State.AuraTurns, PartyChanged) = (BadgeAura, None, true);
    }

    /// <summary>
    /// The Sceptre clears all walls of force around the party. Where there is none, or in a dungeon or fight, it does what the spell against fields does.
    /// </summary>
    private async Task WieldSceptre()
    {
        const byte wallOfForce = 0x70;
        PrintText("use-sceptre");
        PrintText("use-sceptre-held");
        PrintText("use-of-british");
        Sweep(1, 5000, 50000, 1, 0x1450);
        var hasCleared = false;
        if (!State.IsInDungeon)
            for (var column = -1; column <= 1; column++)
                for (var row = -1; row <= 1; row++)
                {
                    ref var cell = ref State.Cell(State.Y + row, State.X + column);
                    if ((cell & 0xF0) != wallOfForce)
                        continue;
                    cell = Grass;
                    Redraw();
                    Noise(2000, 3000, 10);
                    hasCleared = true;
                }
        if (hasCleared)
            return;
        switch (await DispelField(isSpell: false))
        {
            case MagicResult.Succeeded: PrintText("use-sceptre-field"); break;
            case MagicResult.Failed: PrintText("use-sceptre-nothing"); break;
        }
    }

    /// <summary>Buries a moonstone in open country, where its gate rises from then on (CAST_d4bc).</summary>
    private void BuryMoonstone(int stone)
    {
        PrintText("bury-moonstone");
        if (!State.IsOnMap || State.Cell(State.Y, State.X) is not (0x2C or 0x2D or >= Swamp and <= 0x0A))
        {
            PrintText("bury-not-here");
            return;
        }
        PrintText("bury-done");
        (StoneX(stone), StoneY(stone), StoneLocation(stone), StoneFloor(stone)) = (State.X, State.Y, State.Location, State.Floor);
    }

    /// <summary>
    /// A shard is thrown into the flame of the principle that it denies (CAST_d534). If its Shadowlord was called there and stands in the flame, that is
    /// its end. The party must stand right below the flame. Without the Shadowlord nothing is lost.
    /// </summary>
    private void CastShard(int shard)
    {
        const int lowest = 2000, highest = 25000, step = 50, flashes = 7;
        PrintText("shard");
        Print(text["shard", shard]);
        for (var pitch = lowest; pitch < highest; pitch += step)
            Sweep(0, pitch, 200, 1, 0xA50);
        for (var pitch = highest; pitch > lowest; pitch -= step)
            Sweep(0, pitch, 200, 1, 0xA50);
        if (rules.Flame(shard) != (State.X, State.Y, State.Location, State.Floor))
        {
            PrintText("shard-no-effect");
            SoundFailure();
            return;
        }
        Watch(7);
        PrintText("shard-cast");
        Print(text["shard-flame", shard]);
        ShakeView();
        ShakeView();
        ShakeView();
        Watch(3);
        if (FindObject(State.X, State.Y - 1, State.Floor) != Shadowlord || State.CalledShadowlord != shard)
            return;
        if (PersonAt(State.StepX) is >= 0 and var person)
            RemovePerson(person);
        for (var i = 0; i < flashes; i++)
            FlashCell(State.Y - 1, State.X);
        ShadowlordPlace(shard) = None;
        State.Shard(shard) = 0;
        State.LoseIn(Stonegate, State.LostIn(Stonegate) | rules.ShadowlordBit(shard));
        PrintText("shard-doom");
        Print(text["shard-lord", shard]);
        PrintText("shard-doom-end");
        SoundFanfare();
    }

    /// <summary>The sky through a spyglass, by night and above ground, as through a telescope.</summary>
    private async Task UseSpyglass()
    {
        PrintText("use-spyglass");
        if (!State.IsOnMap || State.Floor >= 0x80)
            PrintText("use-spyglass-not-here");
        else if (!IsNight)
            PrintText("use-spyglass-day");
        else
        {
            PrintText("use-spyglass-looks");
            await LookAtSky();
        }
    }

    /// <summary>The plans of HMS Cape make every ship faster from now on.</summary>
    private void UsePlans()
    {
        const byte ships = 0x20, rigged = 0x80;
        PrintText("use-plans");
        if ((State.Vehicle & 0xF8) == ships)
        {
            State.ShipPlans |= rigged;
            PrintText("use-plans-rigged");
        }
        else
            PrintText("use-plans-not-here");
    }

    /// <summary>The place by the stars, by night in Britannia.</summary>
    private void UseSextant()
    {
        PrintText("use-sextant");
        if (State.Floor >= 0x80 || !State.IsOutdoors)
            PrintText("use-sextant-not-here");
        else if (!IsNight)
            PrintText("use-sextant-day");
        else
        {
            PrintText("use-sextant-position");
            ShowPosition();
        }
    }

    private void ReadWatch()
    {
        const int noon = 12;
        PrintText("use-watch");
        PrintNumber(State.Hour % noon is 0 ? noon : State.Hour % noon, 1);
        Put((byte)':');
        PrintNumber(State.Minute, 2, '0');
        PrintText(State.Hour < noon ? "use-watch-early" : "use-watch-late");
    }
}
