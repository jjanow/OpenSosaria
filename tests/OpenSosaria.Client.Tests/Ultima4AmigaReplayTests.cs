using System.IO.Compression;
using System.Text.Json;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// Compares the Amiga presentation with the player's own program. The cases come from tools/scripts/ultima4_amiga_replay.py
/// and ultima4_amiga_title_replay.py.
/// </summary>
public sealed class Ultima4AmigaReplayTests
{
    private const int Width = Ultima4AmigaScreen.Width;

    /// <summary>What a case of the game is as events of the session.</summary>
    private static IEnumerable<Ultima4Event> Events(string name, byte[] data, JsonElement item, Pages pages)
    {
        const char newMoon = '\u0014';
        switch (name)
        {
            case "page":
                foreach (var value in pages.Show(data[0], item))
                    yield return value;
                break;
            case "moons": yield return new Ultima4TextEvent(0, 11, $"{Moon(data[0])}{Moon(data[1])}"); break;
            case "wind": yield return new Ultima4TextEvent(23, 7, pages.Text["wind"] + pages.Text["frame-direction", data[0]]); break;
            case "heading":
                // The Amiga counts directions from north, the session from west.
                yield return new Ultima4TextEvent(23, 7, pages.Text["dungeon-direction"] + pages.Text["frame-direction", data[0] + 1 & 3]);
                yield return new Ultima4TextEvent(0, 11, $"L{data[1] + 1}");
                break;
            case "status": yield return new Ultima4TextEvent(10, 24, System.Text.Encoding.Latin1.GetString(data)); break;
            case "frame":
                yield return new Ultima4TextEvent(0, 11, "\u001b\u001b");
                break;
            case "party":
                yield return new Ultima4ClearPartyEvent();
                for (var line = 24; line < 39; line++)
                    yield return new Ultima4TextEvent(0, line, "\r");
                yield return new Ultima4AnkhEvent(item.GetProperty("won").GetByte());
                foreach (var (i, member) in item.GetProperty("party").EnumerateArray().Index())
                {
                    yield return new Ultima4TextEvent(i + 1, 24, $"{i + 1}-{member[0].GetString()}");
                    yield return new Ultima4TextEvent(i + 1, 35, $"{member[1].GetInt32(),3}{member[2].GetString()}");
                }
                yield return new Ultima4TextEvent(10, 24, item.GetProperty("status").GetString()!);
                if (item.TryGetProperty("turn", out var turn) && turn.ValueKind == JsonValueKind.Number)
                    yield return new Ultima4InvertMemberEvent(turn.GetInt32()) { IsTurn = true };
                break;
            case "turn": yield return new Ultima4InvertMemberEvent(data[0]) { IsTurn = true }; break;
            case "hurt": yield return new Ultima4InvertMemberEvent(data[0]); break;
            case "hurt-all":
                for (var member = 0; member < data[0]; member++)
                    yield return new Ultima4InvertMemberEvent(member);
                break;
            case "text":
                var column = 24;
                foreach (var letter in data)
                {
                    if (column == 40)
                    {
                        yield return new Ultima4ScrollEvent();
                        column = 24;
                    }
                    yield return new Ultima4TextEvent(23, column++, ((char)letter).ToString());
                }
                break;
            case "view": yield return new Ultima4ViewEvent(data); break;
            case "invert": yield return new Ultima4InvertViewEvent(); break;
            case "dungeon": yield return new Ultima4DungeonViewEvent([]) { Sight = Look(data) }; break;
            case "level":
                yield return new Ultima4ClearViewEvent();
                foreach (var sign in Level(data))
                    yield return sign;
                break;
            case "codex":
                if (data[0] is 0 or 11)
                    yield return new Ultima4ClearViewEvent();
                yield return new Ultima4PictureEvent(new[] { "honesty", "compassn", "valor", "justice", "sacrific", "honor", "spirit", "humility",
                    "truth", "love", "courage", "key7" }[data[0]]);
                break;
            case "vision":
                yield return new Ultima4ClearViewEvent();
                yield return new Ultima4PictureEvent(new[] { "rune-1", "rune-2", "rune-0", "rune-1", "rune-2", "rune-1", "rune-3", "rune-4" }[data[0]]);
                break;
            case "gem":
                yield return new Ultima4ClearViewEvent();
                yield return new Ultima4PeerEvent(data, null);
                break;
            case "ending":
                if (data[0] == 1)
                    yield return new Ultima4PictureEvent("stoncrcl");
                yield return new Ultima4EndingPageEvent(data[0], 0);
                break;
        }

        static char Moon(byte phase) => (char)(newMoon + (phase + 7) % 8);
    }

    /// <summary>
    /// The session turns the pages about the party itself, with what the case has. The words are put in capitals, as the Amiga
    /// edition has them all; the rest is as the session reports it.
    /// </summary>
    private sealed class Pages : IUltima4Files
    {
        private const ushort ztats = 0x2C7A, first = 0x0231, things = 0x0B30, next = 0x5000;
        private const int memberPages = 8;
        private readonly Ultima4DosModule module;
        private readonly Dictionary<string, byte[]> written = [];
        private readonly Ultima4Session session;
        internal Ultima4Text Text { get; }

        internal Pages(Ultima4DosModule module)
        {
            (this.module, Text) = (module, module.GameText());
            var party = new Ultima4Party(new byte[Ultima4Party.Length]) { X = 86, Y = 108, Transport = 0x1F, Size = 8, Food = 10000 };
            foreach (var member in party.Members)
                (member.Name, member.Status, member.HitPoints) = ("A", Ultima4Character.Good, 100);
            written["PARTY.SAV"] = party.ToFile();
            written["MONSTERS.SAV"] = written["OUTMONST.SAV"] = new byte[Ultima4Objects.Length];
            session = module.CreateSession(this, new byte[16]);
            session.Play();
            session.Press(ztats);
            session.Press(first);
        }

        public byte[] Read(string name) => written.TryGetValue(name, out var bytes) ? [.. bytes] : module.OriginalFile(name)!;
        public void Write(string name, ReadOnlySpan<byte> content) => written[name] = content.ToArray();

        internal IEnumerable<Ultima4Event> Show(int page, JsonElement item)
        {
            Fill(session.Party, item);
            session.Press(page < memberPages ? (ushort)(first + page * 0x101) : things);
            for (var i = memberPages; i < page; i++)
                session.Press(next);
            Ultima4Page? shown = null;
            var events = session.TakeEvents();
            // The last page only.
            foreach (var value in events.Skip(events.Index().Last(value => value.Item is Ultima4ClearPartyEvent).Index))
                switch (value)
                {
                    case Ultima4PageEvent begun:
                        shown = begun.Page;
                        yield return begun with { Profession = begun.Profession.ToUpperInvariant() };
                        if (shown == Ultima4Page.Armour)
                            // The words of this line differ.
                            yield return new Ultima4TextEvent(1, 24, "A-NO ARMOUR");
                        break;
                    case Ultima4ClearPartyEvent: yield return value; break;
                    case Ultima4TextEvent { Row: 1 } when shown == Ultima4Page.Armour: break;
                    case Ultima4TextEvent { Row: <= 8, Column: >= 24 } text: yield return text with { Text = text.Text.ToUpperInvariant() }; break;
                }
        }

        private static void Fill(Ultima4Party party, JsonElement item)
        {
            foreach (var (i, values) in item.GetProperty("members").EnumerateArray().Index())
            {
                var member = party.Members[i];
                member.Name = values[0].GetString()!;
                member.Status = (byte)values[2].GetString()![0];
                member.Sex = (byte)(0x0B + Number(3));
                member.Profession = (Ultima4Profession)i;
                (member.HitPoints, member.MaximumHitPoints, member.Experience) = (Number(1), Number(8), Number(9));
                (member.Strength, member.Dexterity, member.Intelligence, member.MagicPoints) = (Number(4), Number(5), Number(6), Number(7));
                (member.Weapon, member.Armour) = (Number(10), Number(11));

                ushort Number(int at) => values[at].GetUInt16();
            }
            foreach (var (name, words) in new[] { ("armours", party.Armours), ("weapons", party.Weapons), ("reagents", party.Reagents), ("mixtures", party.Mixtures) })
                foreach (var (i, count) in Counts(name).Index())
                    Set(words, i, count);
            var tools = Counts("tools");
            (party.Torches, party.Gems, party.Keys, party.Sextants) = (tools[0], tools[1], tools[2], tools[3]);
            (party.Stones, party.Runes) = (item.GetProperty("stones").GetByte(), item.GetProperty("runes").GetByte());
            party.Items = 0;
            Add("abyss", Ultima4Items.Candle, Ultima4Items.Book, Ultima4Items.Bell);
            Add("keys", Ultima4Items.CourageKey, Ultima4Items.LoveKey, Ultima4Items.TruthKey);
            Add("others", Ultima4Items.Horn, Ultima4Items.Wheel, Ultima4Items.Skull);

            static void Set(Ultima4Words words, int at, ushort count) => words[at] = count;

            ushort[] Counts(string name) => [.. item.GetProperty(name).EnumerateArray().Select(count => count.GetUInt16())];

            void Add(string name, params ushort[] items)
            {
                for (var i = 0; i < items.Length; i++)
                    if ((item.GetProperty(name).GetInt32() >> i & 1) != 0)
                        party.Items |= items[i];
            }
        }
    }

    private static readonly (int X, int Y)[] steps = [(-1, 0), (0, -1), (1, 0), (0, 1)];

    private static byte Cell(byte[] data, int x, int y) => data[3 + (y & 7) * 8 + (x & 7)];

    /// <summary>The Amiga counts directions from north, the session from west.</summary>
    private static Ultima4DungeonSight Look(byte[] data)
    {
        var facing = data[2] + 1 & 3;
        var (x, y) = steps[facing];
        return new(true, facing, Column(0), Column(-1), Column(1));

        byte[] Column(int side) => [.. Enumerable.Range(0, 4).Select(depth =>
            Cell(data, data[0] + x * depth - y * side, data[1] + y * depth + x * side))];
    }

    private static IEnumerable<Ultima4TextEvent> Level(byte[] data)
    {
        const int side = 22, middle = 11;
        yield return new(middle, middle, " ") { MapCell = Ultima4TextEvent.PartyCell };
        var seen = new HashSet<(int, int)> { (middle, middle) };
        var waiting = new Stack<(int Row, int Column)>([(middle, middle)]);
        while (waiting.TryPop(out var from))
            for (var place = 0; place < 9; place++)
            {
                var (row, column) = (from.Row + place / 3 - 1, from.Column + place % 3 - 1);
                if (row is < 1 or > side || column is < 1 or > side || !seen.Add((row, column)))
                    continue;
                var kind = Cell(data, data[0] + column - middle, data[1] + row - middle) >> 4;
                yield return new(row, column, " ") { MapCell = kind };
                if (kind != 15)
                    waiting.Push((row, column));
            }
    }

    [Fact]
    public void TheGameLooksLikeTheOriginalProgram()
    {
        if (Read("OPENSOSARIA_U4_AMIGA_REPLAY") is not var (art, cases))
            return;
        var randoms = new Queue<byte>();
        var display = new Ultima4AmigaDisplay(art, () => randoms.TryDequeue(out var value) ? value : (byte)0);
        display.BeginGame();
        var check = new Check();
        var pages = new Pages(Ultima4DosModule.Load(Environment.GetEnvironmentVariable("OPENSOSARIA_U4_AMIGA_MODULE")!));
        foreach (var item in cases)
        {
            var (name, data) = (item.GetProperty("name").GetString()!, item.GetProperty("data").GetBytesFromBase64());
            randoms.Clear();
            if (item.TryGetProperty("random", out var drawn))
                foreach (var value in drawn.EnumerateArray())
                    randoms.Enqueue(value.GetByte());
            display.Advance(1);
            if (name == "shake")
                display.Shake(data[0]);
            else if (name == "reveal")
                display.Reveal("rune-5", data[0]);
            else
                foreach (var value in Events(name, data, item, pages))
                    display.Show(value);
            if (!item.TryGetProperty("ignore", out _))
                check.Compare(item, display.Pixels, display.Palette);
            Assert.True(randoms.Count == 0 || check.HasFailed, $"{name}: {randoms.Count} random numbers are left.");
        }
        check.Finish();
    }

    /// <summary>
    /// The title and the story are played by the session itself, as far as they are the same in both editions. The view, the
    /// figures and the cards show what the original had there.
    /// </summary>
    [Fact]
    public void TheTitleLooksLikeTheOriginalProgram()
    {
        if (Read("OPENSOSARIA_U4_AMIGA_TITLE_REPLAY") is not var (art, cases))
            return;
        var randoms = new Queue<byte>();
        var display = new Ultima4AmigaDisplay(art, () => randoms.TryDequeue(out var value) ? value : (byte)0);
        var check = new Check();
        var rest = new Queue<JsonElement>(cases);
        display.BeginTitle();
        var module = Ultima4DosModule.Load(Environment.GetEnvironmentVariable("OPENSOSARIA_U4_AMIGA_MODULE")!);
        var folder = Directory.CreateTempSubdirectory("opensosaria-tests-");
        try
        {
            var files = new Ultima4PlayerFiles(module, folder.FullName);
            PlayIntroduction(module.CreateTitle(files, new byte[16]));
            PlayStory(module.CreateTitle(files, new byte[16]));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
        Assert.Empty(rest);
        check.Finish();

        void Compare(string name)
        {
            Assert.Equal(name, rest.Peek().GetProperty("name").GetString());
            check.Compare(rest.Dequeue(), display.Pixels, display.Palette);
        }

        byte[] Data() => rest.Peek().GetProperty("data").GetBytesFromBase64();

        void PlayIntroduction(Ultima4TitleSession title)
        {
            title.Play();
            var isLine = false;
            while (true)
            {
                foreach (var value in title.TakeEvents())
                {
                    if (value is Ultima4TitleViewEvent)
                    {
                        Compare("box");
                        ShowView();
                        return;
                    }
                    switch (value)
                    {
                        case Ultima4TitleCopyEvent { FromRow: 0x11 }: Compare("signature"); break;
                        case Ultima4TitlePointEvent { Colour: 2 } when !isLine:
                            Compare("caption");
                            isLine = true;
                            break;
                        case Ultima4TitleCopyEvent { FromRow: 0x15, Rows: 1 }: Compare("line"); break;
                        case Ultima4TitleDissolveEvent { Step: 0 } when rest.Peek().GetProperty("name").GetString() == "presents": Compare("presents"); break;
                    }
                    if (value is not Ultima4FlowTileEvent)
                        display.ShowInTitle(value);
                    if (value is Ultima4TitleDissolveEvent { Step: var step } && rest.Peek().GetProperty("name").GetString() == "dissolve" && Data()[0] == step)
                        Compare("dissolve");
                }
                title.Continue();
            }
        }

        void ShowView()
        {
            const string sheet = "TITLE.EGA", figures = "ANIMATE.EGA";
            Pass();
            display.ShowInTitle(new Ultima4TitleViewEvent(Data(), sheet));
            display.ShowInTitle(new Ultima4TitleCopyEvent(sheet, 40, 0x60, 0, 0x60, 0, 0x60));
            Compare("unrolled");
            while (rest.Peek().GetProperty("name").GetString() == "figures")
            {
                var data = Data();
                Pass();
                int Word(int at) => data[1 + 2 * at] << 8 | data[2 + 2 * at];
                display.ShowInTitle(new Ultima4TitleCopyEvent(figures, 6, data[0], Word(0) / 48 * 7, Word(1), 0, 0));
                display.ShowInTitle(new Ultima4TitleCopyEvent(figures, 6, data[0], 0x22 - (Word(8) - 0xB0) / 48 * 6, Word(9), 0x22, 0));
                display.ShowInTitle(new Ultima4TitleViewEvent(data[33..]));
                Compare("figures");
            }
            display.ShowInTitle(new Ultima4TitleClearEvent(0x68, 0xB8, InsideFrame: true));
            display.ShowInTitle(new Ultima4TextEvent(14, 2, " "));
            Compare("menu");
        }

        void Pass()
        {
            randoms.Clear();
            foreach (var value in rest.Peek().GetProperty("random").EnumerateArray())
                randoms.Enqueue(value.GetByte());
            for (var i = rest.Peek().GetProperty("passes").GetInt32(); i > 0; i--)
                display.ShowInTitle(new Ultima4FlowTileEvent(0));
            Assert.True(randoms.Count == 0, $"{randoms.Count} random numbers are left.");
        }

        void PlayStory(Ultima4TitleSession title)
        {
            const ushort letter = 0x1E61, enter = 0x1C0D, male = 0x326D, space = 0x3920;
            title.Start(() => title.RunRoutine("new-game"));
            var typed = new Queue<ushort>([letter, enter, male]);
            var tellsStory = false;
            while (rest.Peek().GetProperty("name").GetString() == "page")
            {
                foreach (var value in title.TakeEvents())
                {
                    tellsStory |= value is Ultima4TitleCopyEvent { File: "TREE.EGA" };
                    display.ShowInTitle(value);
                }
                if (title.Waiting == Ultima4TitleWait.Key && title.KeysWaiting == 0)
                {
                    if (tellsStory)
                        Compare("page");
                    title.Press(typed.TryDequeue(out var key) ? key : space);
                }
                title.Continue();
            }
            ShowCards();
        }

        void ShowCards()
        {
            const string beads = "ABACUS.EGA";
            string[] sheets = ["HONCOM.EGA", "VALJUS.EGA", "SACHONOR.EGA", "SPIRHUM.EGA"];
            byte[] rows = [24, 40, 54, 70, 84, 98, 112];
            byte[]? last = null;
            while (rest.Count > 0)
            {
                var data = Data();
                if (last is null || last[0] != data[0])
                {
                    if (last is not null)
                    {
                        // The answer was always A.
                        display.ShowInTitle(new Ultima4TitleCopyEvent(beads, 1, 12, 1, 0xBB, last[1] + 16, rows[last[0]]));
                        display.ShowInTitle(new Ultima4TitleCopyEvent(beads, 1, 12, 3, 0xBB, last[2] + 16, rows[last[0]]));
                    }
                    if (data[0] < rows.Length)
                        foreach (var isRight in new[] { false, true })
                        {
                            var virtue = data[isRight ? 2 : 1];
                            display.ShowInTitle(new Ultima4TitleCopyEvent(sheets[virtue / 2], 12, 0x7C, virtue % 2 == 0 ? 1 : 0x1B, 12, isRight ? 0x1B : 1, 12));
                        }
                    last = data;
                }
                Compare("cards");
            }
        }
    }

    /// <summary>Compares screens and keeps what differs.</summary>
    private sealed class Check
    {
        private readonly List<string> failures = [];
        private int number;

        internal bool HasFailed => failures.Count > 0;

        internal void Compare(JsonElement item, ReadOnlySpan<byte> shown, IReadOnlyList<(byte Red, byte Green, byte Blue)> palette)
        {
            var name = item.GetProperty("name").GetString();
            byte[] pixels = [.. shown];
            using var packed = new ZLibStream(new MemoryStream(item.GetProperty("screen").GetBytesFromBase64()), CompressionMode.Decompress);
            var expected = new byte[pixels.Length];
            packed.ReadExactly(expected);
            var wrong = new List<int>();
            for (var at = 0; at < expected.Length; at++)
                // The original's list of cells is shorter, so it leaves some of a level out.
                // The menu is without its line for a disk to play from, and the story has the words of the DOS edition.
                if (expected[at] != pixels[at] && (name != "level" || expected[at] != 0 || at % Width >= 184) &&
                    (name != "menu" || at / Width is < 176 or >= 184) && (name is not ("page" or "cards") || at / Width < Ultima4AmigaArt.StoryRows))
                    wrong.Add(at);
            if (wrong.Count > 0)
                failures.Add($"{number} {name}: {string.Join(' ', wrong.Take(6).Select(at => $"{at % Width},{at / Width}:{expected[at]}-{pixels[at]}"))} {wrong.Count} pixels in {wrong.Min(at => at % Width)},{wrong[0] / Width} to " +
                    $"{wrong.Max(at => at % Width)},{wrong[^1] / Width}, at {wrong[0] % Width} {expected[wrong[0]]} not {pixels[wrong[0]]}");
            if (item.GetProperty("palette") is { ValueKind: JsonValueKind.Array } colours && !colours.EnumerateArray()
                .Select(colour => colour.GetInt32()).SequenceEqual(palette.Select(colour => (colour.Red & 15) << 8 | (colour.Green & 15) << 4 | colour.Blue & 15)))
                failures.Add($"{number} {name}: other colours");
            number++;
        }

        internal void Finish()
        {
            Assert.True(failures.Count == 0, string.Join('\n', failures));
            Assert.True(number > 0);
        }
    }

    private static (Ultima4AmigaArt Art, JsonElement[] Cases)? Read(string variable)
    {
        if (Environment.GetEnvironmentVariable(variable) is not { Length: > 0 } path ||
            Environment.GetEnvironmentVariable("OPENSOSARIA_U4_AMIGA_MODULE") is not { Length: > 0 } module)
            return null;
        var art = Ultima4AmigaPresentation.Load(module);
        Assert.NotNull(art);
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        return (art.Value.Art, [.. document.RootElement.GetProperty("cases").Clone().EnumerateArray()]);
    }
}
