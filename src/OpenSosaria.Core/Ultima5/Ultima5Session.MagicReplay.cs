namespace OpenSosaria.Core;

/// <summary>Routines of magic and of things in use by name, for the comparison with the original. See tools/scripts/ultima5_magic_replay.py.</summary>
public sealed partial class Ultima5Session
{
    internal async Task<int?> RunMagic(string name, int[] arguments)
    {
        int Argument(int index) => arguments.Length > index ? arguments[index] : 0;
        var (first, second, third) = (Argument(0), Argument(1), Argument(2));
        switch (name.Split('-')[0])
        {
            case "cast": return await Cast();
            case "use": await UseItem(); break;
            case "command": return await RunCommand(first);
            case "choose": return await ChooseSpell();
            case "revive": return (int)Revive((Reviver)first, (short)second);
            case "light": LightView((byte)first); break;
            case "sound": SoundSpell(first); break;
            case "scroll": return (int)await ReadScroll(first);
            case "potion": return (int)await DrinkPotion(first);
            case "dispel": return (int)await DispelField(first != 0);
            case "stone": BuryMoonstone(first); break;
            case "shard": CastShard(first); break;
            case "cloud": await CastCloud((CloudKind)second, third); break;
            default: throw new ArgumentException(name);
        }
        return null;
    }
}
