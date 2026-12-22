using System.Reflection;
using System.Text;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Data.Tests;

/// <summary>
/// Plays an imported Ultima III module with keys, on files kept in memory. A test prepares the party and the surface
/// first, or moves the party, so that it reaches one part of the game at once.
/// </summary>
internal sealed class Ultima3Driver : IUltima3Files
{
    internal const string ModuleVariable = "OPENSOSARIA_U3_MODULE";
    internal const string Party = "PARTY.ULT", Roster = "ROSTER.ULT", Sosaria = "SOSARIA.ULT";
    internal const ushort Up = 0x4800, Down = 0x5000, Left = 0x4B00, Right = 0x4D00, Enter = 0x1C0D, Escape = 0x011B,
        Space = Ultima3Session.IdleKey;
    private static readonly (string Row, int FirstScan)[] rows =
        [("1234567890", 0x02), ("QWERTYUIOP", 0x10), ("ASDFGHJKL", 0x1E), ("ZXCVBNM", 0x2C)];
    private readonly Ultima3DosModule module;
    private readonly StringBuilder text = new();
    private Ultima3Session? session;

    internal Ultima3Driver(Ultima3DosModule module) => this.module = module;

    /// <summary>The player's module, or null when the variable does not name one.</summary>
    internal static Ultima3DosModule? LoadModule() =>
        Environment.GetEnvironmentVariable(ModuleVariable) is { Length: > 0 } directory ? Ultima3DosModule.Load(directory) : null;

    /// <summary>What the programs have written. Everything else comes from the module.</summary>
    internal Dictionary<string, byte[]> Written { get; } = [];
    internal List<Ultima3Event> Events { get; } = [];
    internal Ultima3Session Session => session ?? throw new InvalidOperationException("The game has not started.");
    internal Ultima3Character Member(int index) => Session.Party.Members[index];
    /// <summary>The text printed since it was last cleared.</summary>
    internal string Text => text.ToString();
    internal (int, int) At => (Session.X, Session.Y);

    public byte[] Read(string name) => Written.TryGetValue(name, out var file) ? [.. file] : module.OriginalFile(name)!;
    public void Write(string name, ReadOnlySpan<byte> content) => Written[name] = content.ToArray();

    internal static ushort Key(char letter)
    {
        foreach (var (row, firstScan) in rows)
            if (row.IndexOf(char.ToUpperInvariant(letter)) is >= 0 and var index)
                return (ushort)(firstScan + index << 8 | letter);
        return letter switch
        {
            ' ' => Space,
            '\r' => Enter,
            '\x1b' => Escape,
            '^' => Up,
            '_' => Down,
            '<' => Left,
            '>' => Right,
            _ => throw new ArgumentOutOfRangeException(nameof(letter))
        };
    }

    /// <summary>Forms a party of four strong characters who hold every mark and card and stand at a place in Sosaria.</summary>
    internal Ultima3Driver Prepare(int x, int y, string professions = "WCFT")
    {
        const byte everything = 0xFF, onFoot = 0x3F;
        var file = new byte[Ultima3Party.Length];
        (file[0], file[7], file[8], file[9]) = (onFoot, (byte)professions.Length, (byte)x, (byte)y);
        for (var i = 0; i < professions.Length; i++)
        {
            file[10 + i] = (byte)(i + 1);
            var member = new Ultima3Character(new byte[Ultima3Character.Length])
            {
                InParty = 0xFF, Status = Ultima3Character.Good, Race = (byte)'H', Sex = (byte)'M', Profession = (byte)professions[i],
                Strength = 0x75, Dexterity = 0x99, Intelligence = 0x75, Wisdom = 0x75, MagicPoints = 0x75,
                HitPoints = 0x2500, MaximumHitPoints = 0x2500, Experience = 0x5000, Food = 0x9000, Gold = 0x5000,
                Gems = 0x50, Keys = 0x50, Powders = 0x50, Torches = 0x50, MarksAndCards = everything
            };
            Encoding.ASCII.GetBytes($"HERO{i + 1}").CopyTo(member.Record);
            (member.Weapons[15], member.Weapons[0], member.Armour[7], member.Armour[0]) = (1, 15, 1, 7);
            member.ToRecord().CopyTo(file, Ultima3Party.HeaderLength + i * Ultima3Character.Length);
        }
        Written[Party] = file;
        return this;
    }

    /// <summary>Begins the game from the files, as Journey Onward does.</summary>
    internal Ultima3Driver Begin(int seed = 1)
    {
        var bytes = new byte[16];
        new Random(seed).NextBytes(bytes);
        session = module.CreateSession(this, bytes);
        session.StartWorld();
        Collect();
        return this;
    }

    /// <summary>Types letters and digits, with ^ _ &lt; &gt; for the arrows, a return for Enter and \x1b for Escape.</summary>
    internal Ultima3Driver Type(string keys)
    {
        foreach (var key in keys)
            Press(Key(key));
        return this;
    }

    internal void Press(ushort key)
    {
        Session.Press(key);
        Collect();
    }

    internal void Tick()
    {
        Session.Drift();
        Session.TurnWind();
        Collect();
    }

    internal void Forget()
    {
        text.Clear();
        Events.Clear();
    }

    /// <summary>Puts the party somewhere on the map or dungeon level it is on. The next turn shows the place.</summary>
    internal Ultima3Driver Jump(int x, int y, int level = 0, int facing = 1)
    {
        Set("X", (byte)x);
        Set("Y", (byte)y);
        Set("Level", (byte)level);
        Set("Facing", (byte)facing);
        return this;
    }

    /// <summary>Jumps, and lets a turn pass without any creature moving.</summary>
    internal Ultima3Driver Visit(int x, int y)
    {
        StopCreatures();
        return Jump(x, y).Type(" ");
    }

    /// <summary>Negate Time, without its powder.</summary>
    internal void StopCreatures() => Field("negatedTurns").SetValue(Session, (byte)0xFF);

    internal void Set(string property, object value) => typeof(Ultima3Session).GetProperty(property)!.SetValue(Session, value);

    private static FieldInfo Field(string name) =>
        typeof(Ultima3Session).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException(name);

    private void Collect()
    {
        foreach (var value in Session.TakeEvents())
        {
            Events.Add(value);
            if (value is Ultima3TextEvent print)
                text.Append(print.Text);
        }
    }
}
