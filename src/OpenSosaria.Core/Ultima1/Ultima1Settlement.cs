using static OpenSosaria.Core.Ultima1Text;

namespace OpenSosaria.Core;

public sealed record Ultima1SettlementState((int X, int Y) Position, OverworldMap<byte> Layout,
    IReadOnlyList<Ultima1SettlementActor> Actors, bool GuardsAlerted, bool HasCastleKey)
{
    public int CachePermissions { get; init; }
}

public sealed record Ultima1SettlementRescue(bool TimeMachineDisclosed, (int X, int Y)? TimeMachinePlaced);

/// <summary>Sounds of one settlement turn, in the order the DOS town pass makes them.</summary>
/// <remarks>Each moved person steps (cue 4); a guard's attack swings (cue 7) and a landed blow hurts (cue 2).
/// See docs/re/ultima1/dos-speaker.md.</remarks>
public enum Ultima1SettlementSound { PersonStep, GuardSwing, PlayerHurt }

public enum Ultima1SettlementUnlockOutcome
{
    NoLock,
    NoKey,
    WrongLock,
    Unlocked
}

internal sealed class Ultima1Settlement(Ultima1SettlementEntry entry, Ultima1Random random, Ultima1TextCatalogue? text)
{
    private const short Open = -1;
    private const short Wall = 0;
    private const short Guard = 17;
    private const short Player = 18;
    private const short BardOrJester = 19;
    private const short King = 20;
    private const short Merchant = 21;
    private const short Princess = 22;
    private const short Patron = 50;
    private const byte OpenMarker = Ultima1SettlementTile.Open;

    private readonly Ultima1SettlementActor[] actors = entry.Actors.ToArray();
    private readonly List<string> messages = [];
    private readonly List<Ultima1SettlementActor> guardAttacks = [];
    private readonly List<Ultima1SettlementSound> sounds = [];
    private OverworldMap<byte> layout = entry.Layout;
    private bool alerted;
    private bool hasKey;

    internal int LayoutIndex => entry.LayoutIndex;
    internal bool IsTown => entry.CastleNumber is null;
    internal int? CastleNumber => entry.CastleNumber;
    internal bool GuardsAlerted => alerted;
    internal int CachePermissions { get; set; }
    internal Ultima1NearbyTerrain TransportSites { get; set; } = entry.NearbyTerrain;
    internal int TavernDrinks { get; set; }
    internal IReadOnlyList<string> Messages => messages;
    internal IReadOnlyList<Ultima1SettlementActor> GuardAttacks => guardAttacks;
    internal IReadOnlyList<Ultima1SettlementSound> Sounds => sounds;

    internal byte CounterAt((int X, int Y) position) => layout.TryGetTerrain(position, out var tile) ? tile : (byte)0;

    internal byte CacheAtOrNextTo((int X, int Y) position)
    {
        ReadOnlySpan<(int X, int Y)> pickupOffsets = [(0, 0), (0, -1), (1, 0), (0, 1), (-1, 0)];
        foreach (var (dx, dy) in pickupOffsets)
        {
            var tile = CounterAt((position.X + dx, position.Y + dy));
            if (tile is Ultima1SettlementTile.ArmourCache or Ultima1SettlementTile.FoodCache or Ultima1SettlementTile.WeaponCache)
                return tile;
        }

        return 0;
    }

    internal bool IsCaughtStealing(ushort classIndex)
    {
        var roll = random.Roll(1, 255);
        alerted = alerted || roll < 38 || (classIndex != Ultima1Class.Thief && roll <= 77);
        return alerted;
    }

    internal bool HasPatronNear((int X, int Y) player)
    {
        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                if (Probe((player.X + dx, player.Y + dy), player) == Patron)
                    return true;
            }
        }
        return false;
    }

    internal Ultima1SettlementState Capture((int X, int Y) position) =>
        new(position, layout, Array.AsReadOnly((Ultima1SettlementActor[])actors.Clone()), alerted, hasKey)
        {
            CachePermissions = CachePermissions
        };

    internal OverworldMap<ushort> CaptureViewport((int X, int Y) player)
    {
        var frames = new ushort[layout.Width * layout.Height];
        for (var i = 0; i < frames.Length; i++)
        {
            frames[i] = LooksLike(layout.Tiles[i]);
        }

        for (var slot = actors.Length - 1; slot >= 0; slot--)
        {
            var actor = actors[slot];
            if (actor.Frame > 0 && layout.TryGetTerrain((actor.X, actor.Y), out _))
                frames[actor.Y * layout.Width + actor.X] = (ushort)actor.Frame;
        }
        frames[player.Y * layout.Width + player.X] = (ushort)Player;
        return new(layout.Width, layout.Height, frames);
    }

    /// <summary>A cell without who stands there. Counters, caches and locks are marked in the layout only and look like floor.</summary>
    internal static byte LooksLike(byte tile) => tile >= Ultima1SettlementTile.FirstWalkableMarker ? Ultima1SettlementTile.Floor : tile;

    internal void BeginCommand()
    {
        messages.Clear();
        guardAttacks.Clear();
        sounds.Clear();
    }

    internal OverworldOutcome? MovementBlocker((int X, int Y) destination, (int X, int Y) player) =>
        Probe(destination, player) switch
        {
            Open or OpenMarker => null,
            Wall => OverworldOutcome.ImpassableTerrain,
            _ => OverworldOutcome.Occupied
        };

    internal Ultima1DosSave Advance((int X, int Y) player, Ultima1DosSave character)
    {
        Span<int> waitingGuards = stackalloc int[actors.Length];
        var guardCount = 0;
        for (var slot = 0; slot < actors.Length; slot++)
        {
            switch (actors[slot].Frame)
            {
                case BardOrJester when !alerted:
                    character = MoveBardOrJester(slot, player, character);
                    break;
                case Patron or Princess when !alerted:
                    Wander(slot, player);
                    break;
                case Princess:
                    Follow(slot, player, random.Roll(1, 100) < 50);
                    break;
                case Guard when alerted:
                    var dx = Math.Abs(actors[slot].X - player.X);
                    var dy = Math.Abs(actors[slot].Y - player.Y);
                    if (Math.Max(dx, dy) <= 1 || dx + dy >= 13 || !Follow(slot, player, verticalFirst: false))
                        waitingGuards[guardCount++] = slot;
                    break;
            }
        }

        foreach (var slot in waitingGuards[..guardCount])
        {
            var guard = actors[slot];
            if (Math.Max(Math.Abs(guard.X - player.X), Math.Abs(guard.Y - player.Y)) > 1)
                continue;

            Say(Ultima1Text.GuardAttacks);
            guardAttacks.Add(guard);
            sounds.Add(Ultima1SettlementSound.GuardSwing);
            // The 1981 Apple II town check gives a second chance to evade.
            var defence = random.RollFraction() * character.Agility + 4 * character.ArmourIndex;
            if (defence > (IsTown ? 30 : 40) || (IsTown && random.RollFraction() > 0.75))
            {
                Say(AttackMissed);
                continue;
            }

            var damage = random.Roll(2, 15 + character.HitPoints / 128);
            if (text is not null)
                messages.Add(FormattableString.Invariant($"{text.Read(GuardHitPrefix)}{damage}{text.Read(DamageSuffix)}"));
            sounds.Add(Ultima1SettlementSound.PlayerHurt);
            character = character.WithHitPoints((ushort)Math.Clamp(character.HitPoints - damage, 0, Ultima1World.CounterCap));
            if (character.HitPoints == 0)
                break;
        }
        return character;
    }

    internal (Ultima1AttackResult Outcome, int Experience) Attack((int X, int Y) player, (int X, int Y) step,
        int range, int accuracy, int damage, ushort sex)
    {
        var cell = player;
        short frame;
        do
        {
            cell = (cell.X + step.X, cell.Y + step.Y);
            frame = Probe(cell, player);
        } while (--range > 0 && frame is Open or OpenMarker);

        var slot = Array.FindIndex(actors, actor => (actor.X, actor.Y) == cell);
        if (slot < 0 || actors[slot].Frame == Open)
        {
            Say(AttackMissed);
            return (new(Ultima1AttackOutcome.NoTarget), 0);
        }
        if (random.Roll(1, 100) > accuracy)
        {
            Say(AttackMissed);
            return (new(Ultima1AttackOutcome.Missed, unchecked((ushort)frame)), 0);
        }

        Say(AttackHitPrefix);
        Say(frame switch
        {
            King => TargetKing,
            Guard => TargetGuard,
            Merchant => TargetMerchant,
            Princess => TargetPrincess,
            BardOrJester => entry.CastleNumber is null ? TargetBard : TargetJester,
            Patron => sex == 0 ? TargetPatronForMale : TargetPatronForFemale,
            _ => (Ultima1Text?)null
        });
        alerted = true;
        var actor = actors[slot];
        if (damage >= (short)actor.HitPoints)
        {
            Say(TargetKilled);
            actors[slot] = actor with { Frame = Open, X = 127 };
            if (frame == BardOrJester && entry.CastleNumber is not null)
            {
                hasKey = true;
                Say(CastleKeyFound);
            }
            var experience = frame switch
            {
                Princess => 0,
                Guard => 15,
                _ => 1
            };
            return (new(Ultima1AttackOutcome.Killed, unchecked((ushort)frame), damage), experience);
        }

        if (frame != King || !entry.KingIsProtected)
            actors[slot] = actor with { HitPoints = unchecked((ushort)(actor.HitPoints - damage)) };
        return (new(Ultima1AttackOutcome.Hit, unchecked((ushort)frame), damage), 0);
    }

    internal Ultima1SettlementUnlockOutcome Unlock((int X, int Y) position)
    {
        if (entry.CastleKeyId is null || position.Y == 0 ||
            !layout.TryGetTerrain(position, out var lockId) ||
            lockId is not (Ultima1SettlementTile.FirstCastleLock or Ultima1SettlementTile.SecondCastleLock))
            return Ultima1SettlementUnlockOutcome.NoLock;
        if (!hasKey)
            return Ultima1SettlementUnlockOutcome.NoKey;
        if (lockId != entry.CastleKeyId)
            return Ultima1SettlementUnlockOutcome.WrongLock;

        var tiles = new byte[layout.Width * layout.Height];
        for (var y = 0; y < layout.Height; y++)
        {
            for (var x = 0; x < layout.Width; x++)
            {
                layout.TryGetTerrain((x, y), out var tile);
                tiles[y * layout.Width + x] = tile;
            }
        }
        tiles[(position.Y - 1) * layout.Width + position.X] = Ultima1SettlementTile.Floor;
        layout = new(layout.Width, layout.Height, tiles);
        return Ultima1SettlementUnlockOutcome.Unlocked;
    }

    internal bool CanRescue((int X, int Y) player)
    {
        if (entry.CastleNumber is null)
            return false;

        var (x, y) = player;
        return ActorFrame((x - 1, y + 1)) == Princess || ActorFrame((x - 1, y)) == Princess ||
            ActorFrame((x - 1, y - 1)) == Princess || ActorFrame((x, y + 1)) == Princess ||
            ActorFrame((x, y - 1)) == Princess || ActorFrame((x + 1, y + 1)) == Princess ||
            ActorFrame((x + 1, y)) == Princess;
    }

    private Ultima1DosSave MoveBardOrJester(int slot, (int X, int Y) player, Ultima1DosSave character)
    {
        if (Wander(slot, player) == Player)
        {
            var taken = false;
            for (var weapon = Ultima1DosSave.WeaponCount - 1; weapon >= 1; weapon--)
            {
                var quantity = character.GetWeaponQuantity(weapon);
                if (quantity == 0 || weapon == character.WeaponIndex)
                    continue;

                character = character.WithWeaponQuantity(weapon, (ushort)(quantity - 1));
                taken = true;
                break;
            }
            var roll = random.Roll(1, 255);
            if (taken)
            {
                if (roll < (short)character.Agility + 128)
                    Say(entry.CastleNumber is null ? BardStole : JesterStole);
                return character;
            }
        }

        if (random.Roll(1, 255) < 15)
        {
            Say(entry.CastleNumber is null ? BardSongLine1 : JesterSongLine1);
            Say(entry.CastleNumber is null ? BardSongLine2 : JesterSongLine2);
        }
        return character;
    }

    private short Wander(int slot, (int X, int Y) player)
    {
        var actor = actors[slot];
        var destination = (X: actor.X + WanderOffset(), Y: actor.Y + WanderOffset());
        var frame = Probe(destination, player);
        if (frame == Open)
        {
            actors[slot] = actor with { X = destination.X, Y = destination.Y };
            sounds.Add(Ultima1SettlementSound.PersonStep);
        }
        return frame;
    }

    private int WanderOffset()
    {
        var roll = random.Roll(1, 215) % 3;
        return roll == 2 ? -1 : roll;
    }

    private bool Follow(int slot, (int X, int Y) player, bool verticalFirst)
    {
        var actor = actors[slot];
        var x = Math.Sign(player.X - actor.X);
        var y = Math.Sign(player.Y - actor.Y);
        return verticalFirst ? TryStep(0, y) || TryStep(x, 0) : TryStep(x, 0) || TryStep(0, y);

        bool TryStep(int dx, int dy)
        {
            if ((dx, dy) == (0, 0))
                return false;

            var destination = (X: actor.X + dx, Y: actor.Y + dy);
            if (!layout.TryGetTerrain(destination, out _) || Probe(destination, player) is not (Open or OpenMarker))
                return false;

            actors[slot] = actor with { X = destination.X, Y = destination.Y };
            sounds.Add(Ultima1SettlementSound.PersonStep);
            return true;
        }
    }

    private short Probe((int X, int Y) cell, (int X, int Y) player)
    {
        if (!layout.TryGetTerrain(cell, out var tile))
            return OpenMarker;
        if (cell == player)
            return Player;

        var frame = ActorFrame(cell);
        if (frame != Open)
            return frame;
        return tile switch
        {
            OpenMarker => OpenMarker,
            Ultima1SettlementTile.Floor or >= Ultima1SettlementTile.FirstWalkableMarker => Open,
            _ => Wall
        };
    }

    private short ActorFrame((int X, int Y) cell)
    {
        foreach (var actor in actors)
        {
            if (actor.Frame != 0 && (actor.X, actor.Y) == cell)
                return actor.Frame;
        }
        return Open;
    }

    private void Say(Ultima1Text? id)
    {
        if (id is { } line && text is not null)
            messages.Add(text.Read(line));
    }
}
