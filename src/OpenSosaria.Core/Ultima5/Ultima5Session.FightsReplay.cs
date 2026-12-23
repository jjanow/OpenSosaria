namespace OpenSosaria.Core;

/// <summary>Routines of fights by name, for the comparison with the original. See tools/scripts/ultima5_fights_replay.py.</summary>
public sealed partial class Ultima5Session
{
    internal async Task<int?> RunFights(string name, int[] arguments)
    {
        static int Bit(bool value) => value ? 1 : 0;
        int Argument(int index) => arguments.Length > index ? arguments[index] : 0;
        var (first, second, third) = (Argument(0), Argument(1), Argument(2));
        switch (name)
        {
            // Whole fights and camps.
            case "fight" or "swarm" or "duel" or "foes" or "dead": return Bit(await Fight());
            case "begin": await BeginFight(first); break;
            case "run" or "night": await RunFight(first, (short)second, third); break;
            case "hole-up": await HoleUp(); break;
            case "camp" or "ambush": return Bit(await Camp(first, (short)second, third));
            case "apparition": await ShowApparition(); break;
            // Setting up.
            case "end": await EndFight(first); break;
            case "place-party": PlaceParty(); break;
            case "place-foes": PlaceFoes(first & 0xFF, first > 0xFF, (second & CampFight) != 0); break;
            case "place": return Fourth() switch
            {
                0 => PlaceFoe(Argument(4), third, second),
                1 => PlaceMember(Argument(4), third, second),
                _ => PlaceThing((byte)Argument(4), third, second)
            };
            case "protection": return ProtectionOf(first);
            // Turns of the player.
            case "turn": await TakeFightTurn(); break;
            case "leave": return Bit(LeaveFightField(first, second));
            case "move": return Bit(MoveInFight(first, second));
            case "klimb": return Bit(await KlimbInFight());
            case "mirror": EnterMirror(); break;
            case "active": return Bit(SetActiveInFight(first));
            case "escape": return Bit(!EscapeFight());
            case "pass-out": return FreeCharmed();
            case "take-off-all": return TakeOffAll(first);
            case "count": CountSides(); break;
            case "end-turn": EndFightTurn(); break;
            // Foes.
            case "foe-turn": TakeFoeTurn(); break;
            case "nearest": return FindNearest(first);
            case "step": return Bit(StepFoe(first));
            case "attack-nearest": return Bit(AttackNearest(first));
            case "power": return Bit(UsePower(first));
            case "wounds": JudgeWounds(first); break;
            case "regurgitate": Regurgitate(first); break;
            case "stand": return Bit(CanStandInFight((short)first, (short)second, (byte)third));
            case "barred": return Bit(IsBarred(first, (short)second, (short)third));
            case "held": return Bit(IsHeldInFight(first));
            case "plate": return Bit(PressPlate(first, second));
            case "cell": return Bit(PickCell());
            // Attacks.
            case "ability": return Ability((short)first switch { -1 => AbilityKind.Intelligence, -2 => AbilityKind.Evasion, _ => AbilityKind.Strength }, second);
            case "hits": return Bit(Hits((byte)first, third, Fourth()));
            case "resists": return Bit(Resists(first, second, third));
            case "damage": return Damage((short)first, second);
            case "poison": PoisonActor((short)first, second); break;
            case "strike": Strike(first, second); break;
            case "suffer": SufferField(first); break;
            case "wound": ShowWound(first == None ? -1 : first, second); break;
            case "distance": return DistanceBetween(first, second);
            case "aim": return await AimInFight(first, second);
            case "at": return ActorAt(first, second);
            case "shoot": return Shoot(first, second != 0, third, Fourth(), Argument(4));
            case "interferes": return Bit(IsInterferedWith(first));
            case "attack": await AttackInTurn(first, second); break;
            case "spell": await AttackWith((byte)first, second); break;
            case "fire-at": return Bit(FireAt(first, second, third, Fourth(), Argument(4)));
            default: throw new ArgumentException(name);
        }
        return null;

        int Fourth() => Argument(3);
    }

    /// <summary>Memory of fights that the shared comparison does not know.</summary>
    internal byte[] FlightRecord
    {
        get => [.. flightX, .. flightY];
        set
        {
            value.AsSpan(0, FlightLength).CopyTo(flightX);
            value.AsSpan(FlightLength).CopyTo(flightY);
        }
    }
}
