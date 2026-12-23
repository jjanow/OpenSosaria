namespace OpenSosaria.Core;

/// <summary>Get (overlay SJOG). See docs/re/ultima5/searching.md.</summary>
public sealed partial class Ultima5Session
{
    private const byte CropsTile = 0x2D, PickedCropsTile = 0x2C, PlateNorthTile = 0x9A, PlateSouthTile = 0x9B, PlatesTile = 0x9C, TableTile = 0x95,
        TorchTile = 0xB0, OtherTorchTile = 0xB1;
    /// <summary>The place that the magic carpet and Lord British's crown lie in, for the people they are recorded as.</summary>
    private const byte CarpetLocation = 0x11, CarpetPerson = 0x16;

    /// <summary>One more of a thing, up to 99.</summary>
    private static void AddOne(ref byte owned)
    {
        owned++;
        if (owned == Ultima5State.MostOfAThing + 1)
            owned = Ultima5State.MostOfAThing;
    }

    private void PrintAmount(int amount, string name)
    {
        PrintNumber(amount, 1);
        PrintText(name);
    }

    private void TakeSome(ref byte owned, int amount, string name)
    {
        PrintAmount(amount, name);
        PrintText(amount == 1 ? $"{name}-one" : $"{name}-more");
        Raise(ref owned, amount, Ultima5State.MostOfAThing);
    }

    /// <summary>The party takes a thing (routine d3d8). Its object is gone then, unless the number is past the last one.</summary>
    private void Take(int index, int quality, int kind)
    {
        const int allScrolls = 0xFF, oddKeys = 0x80, boxPerson = 31, arrows = 0x1B, bolts = 0x1D;
        switch (kind)
        {
            case ChestThing:
                PrintText("take-chest");
                return;
            case GoldThing:
                PrintAmount(quality, "take-gold");
                State.Gold = Ultima5State.More(State.Gold, quality);
                break;
            case PotionThing:
                PrintText("take-potion");
                Print(text["potion-colour", quality]);
                PrintText("take-potion-end");
                AddOne(ref State.Potions(quality));
                break;
            case ScrollThing when quality == allScrolls:
                PrintText("take-plans");
                State.ShipPlans = 0xFF;
                break;
            case ScrollThing:
                PrintText("take-scroll");
                Font = Runes;
                Print(text["scroll-letters", quality & 7]);
                Font = Letters;
                PrintText("take-scroll-end");
                AddOne(ref State.Scrolls(quality));
                break;
            case WeaponThing or ShieldThing or HelmThing or RingThing or ArmourThing or AmuletThing:
                if (quality is arrows or bolts)
                    Raise(ref State.Arms(quality), 5, Ultima5State.MostOfAThing);
                else
                    AddOne(ref State.Arms(quality));
                Print(text["arms-name", quality]);
                PrintText("take-end");
                break;
            case KeysThing:
                var isOdd = quality >= oddKeys;
                quality &= 0x7F;
                PrintAmount(quality, isOdd ? "take-odd-key" : "take-key");
                Raise(ref isOdd ? ref State.SkullKeys : ref State.Keys, quality, Ultima5State.MostOfAThing);
                PrintText(quality == 1 ? "take-key-one" : "take-key-more");
                break;
            case GemThing:
                TakeSome(ref State.Gems, quality, "take-gem");
                break;
            case TorchesThing:
                TakeSome(ref State.Torches, quality, "take-torch");
                break;
            case BoxThing:
                PrintText("take-box");
                State.SandalwoodBox = 0xFF;
                State.LoseIn(LordBritishsCastle, State.LostIn(LordBritishsCastle) | 1u << boxPerson);
                break;
            case FoodThing:
                PrintAmount(quality, "take-food");
                State.Food = Ultima5State.More(State.Food, quality);
                break;
            case MoonstoneThing:
                PrintText("take-moonstone");
                StoneLocation(quality) = None;
                break;
            case CarpetThing:
                PrintText("take-carpet");
                AddOne(ref State.Carpets);
                if (State.Location == CarpetLocation)
                    RemovePerson(CarpetPerson);
                break;
            case ShardThing:
                var shard = quality & 3;
                State.Shard(shard) = 0xFF;
                PrintText("take-shard");
                PrintText($"take-shard-{Math.Min(shard, 2)}");
                break;
            case CrownThing:
                State.Crown = 0xFF;
                PrintText("take-crown");
                LosePerson(PersonAt(index));
                RemovePerson(PersonAt(index));
                break;
            case SceptreThing:
                State.Sceptre = 0xFF;
                PrintText("take-sceptre");
                break;
            case AmuletOfBritishThing:
                State.Amulet = 0xFF;
                PrintText("take-amulet");
                break;
            default:
                PrintText("take-nothing");
                return;
        }
        if (index < Ultima5Object.Count)
            SetObject(index, 0, 0, 0, 0, 0, 0);
        MarkSight();
        PartyChanged = true;
    }

    /// <summary>Get in a dungeon: all that lies in the open chest under the party (routine d71e).</summary>
    private void GetInDungeon()
    {
        const int gold = 1, potion = 5, scroll = 6;
        PrintText("get-below");
        var cell = OwnDungeonCell & 0xF0;
        if (cell != OpenChestCell)
        {
            PrintText(cell == ClosedChestCell ? "get-below-closed" : "get-below-nothing");
            return;
        }
        OwnDungeonCell &= CeilingLadder;
        PrintText("get-below-finds");
        for (var entry = 0; entry < rules.DungeonChestValues.Length; entry++)
        {
            if (Random.Next(State.Floor * 4 + 4, 1) < rules.DungeonChestValues[entry])
                continue;
            // On the first floor the program divides by zero here and ends. We leave the gold out.
            if (entry == gold && State.Floor == 0)
                continue;
            var (amount, kind) = entry switch
            {
                potion => (Random.Next(7), PotionThing),
                scroll => (Random.Next(7), ScrollThing),
                gold => (Random.Next(State.Floor * 8, 1), rules.DungeonChestKinds[entry]),
                _ => (Random.Next(rules.DungeonChestAmounts[entry], 1), rules.DungeonChestKinds[entry])
            };
            Take(Ultima5Object.Count, amount, kind);
        }
    }

    /// <summary>Get (routine d84e): a thing, else food from a table, a torch from a wall, or crops.</summary>
    internal async Task Get()
    {
        if (State.IsInDungeon)
        {
            GetInDungeon();
            return;
        }
        if (!await ChooseDirection())
            return;
        int stepX = State.StepX, stepY = State.StepY, x = State.X + stepX, y = State.Y + stepY;
        PrintText("get-line");
        for (var index = 1; index < Ultima5Object.Count; index++)
        {
            var thing = State.Object(index);
            if (!IsAt(thing, x, y, State.Floor) ||
                thing.Tile is not (<= FoodThing or MoonstoneThing or CarpetThing or ShardThing or CrownThing or SceptreThing or AmuletOfBritishThing))
                continue;
            Take(index, thing.Quality, thing.Tile);
            return;
        }
        switch (State.Cell(y, x))
        {
            case PlateNorthTile when stepY != 1:
                PrintText("get-far-0");
                break;
            case PlateNorthTile:
                Eat(TableTile, "get-eats-0");
                PartyChanged = true;
                break;
            case PlateSouthTile when stepY != -1:
                PrintText("get-far-1");
                break;
            case PlateSouthTile:
                Eat(TableTile, "get-eats-1");
                break;
            case PlatesTile when stepX != 0:
                PrintText("get-far-2");
                break;
            case PlatesTile:
                Eat(stepY == 1 ? PlateSouthTile : PlateNorthTile, "get-eats-2");
                break;
            case TorchTile or OtherTorchTile:
                const byte turns = 100;
                State.Cell(y, x) = FloorTile;
                SightChanged = 1;
                if (!State.IsInFight)
                    FindLight();
                State.TorchLight = turns;
                PrintText("get-torch");
                SoundCrack();
                Redraw();
                break;
            case CropsTile:
                Eat(PickedCropsTile, "get-crops");
                PartyChanged = true;
                break;
            default:
                PrintText("get-nothing");
                break;
        }

        // The food is not the party's own, which costs karma.
        void Eat(byte left, string message)
        {
            State.Cell(y, x) = left;
            MarkSight();
            PrintText(message);
            State.Food = Ultima5State.More(State.Food, 1);
            Lower(ref State.Karma, 1);
        }
    }
}
