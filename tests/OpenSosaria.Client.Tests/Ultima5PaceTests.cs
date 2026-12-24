using OpenSosaria.Client;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client.Tests;

/// <summary>
/// The host's counts against what the running original took on an AT of 10 MHz (docs/re/ultima5/sound.md, "Measured pace"). The turns of the
/// waiting loop need a module imported from the player's files, named in OPENSOSARIA_U5_MODULE.
/// </summary>
public sealed class Ultima5PaceTests
{
    private const double Tick = 65536 / 1193181.67;
    private const int Page = 1, Shown = 0;

    private static Ultima5Pace PaceOf(Ultima5Adapter adapter, int width = 8, int height = 8, bool isMasked = false) =>
        new(adapter, (_, _) => new(width, width, height, [], isMasked ? [] : null));

    private static void IsNear(double measured, double seconds, double tolerance = 0.03) =>
        Assert.InRange(seconds * 1000, measured * (1 - tolerance), measured * (1 + tolerance));

    [Theory]
    [InlineData(Ultima5Adapter.Ega, 66.9)]
    [InlineData(Ultima5Adapter.Cga, 76.8)]
    [InlineData(Ultima5Adapter.Tandy, 82.6)]
    public void A_redraw_outdoors_takes_as_long_as_the_programs(Ultima5Adapter adapter, double measured)
    {
        var pace = PaceOf(adapter);
        Ultima5Event[] redraw =
        [
            new Ultima5DrawEvent(Ultima5Drawing.Flow), new Ultima5WorkEvent(Ultima5Work.Objects), new Ultima5ViewEvent(new ushort[121]),
            new Ultima5WorkEvent(Ultima5Work.Surroundings)
        ];
        IsNear(measured, redraw.Sum(pace.SecondsOf));
    }

    [Theory]
    [InlineData(968, 120, 37.5)]
    [InlineData(968, 232, 44.9)]
    [InlineData(296, 68, 14.3)]
    [InlineData(616, 106, 26.2)]
    public void Finding_what_is_in_sight_takes_as_long_as_it_goes_far(int steps, int cells, double measured) =>
        IsNear(measured, PaceOf(Ultima5Adapter.Ega).SecondsOf(new Ultima5WorkEvent(Ultima5Work.Sight, steps, cells)));

    [Theory]
    [InlineData(0, 0, 0, 51.3)]
    [InlineData(744, 212, 1, 88.8)]
    [InlineData(1056, 271, 7, 102.4)]
    [InlineData(4024, 1029, 19, 260.4)]
    [InlineData(5176, 1375, 28, 326.2)]
    public void Finding_what_lamps_light_reads_the_whole_map(int steps, int cells, int lamps, double measured) =>
        IsNear(measured, PaceOf(Ultima5Adapter.Ega).SecondsOf(new Ultima5WorkEvent(Ultima5Work.Light, steps, cells, lamps)));

    [Theory]
    [InlineData(Ultima5Adapter.Ega, Page, 96, 25.9)]
    [InlineData(Ultima5Adapter.Ega, Page, 8, 38.5)]
    [InlineData(Ultima5Adapter.Cga, Shown, 96, 6.4)]
    public void Filling_takes_longer_on_the_hidden_page(Ultima5Adapter adapter, int page, int left, double measured)
    {
        var pace = PaceOf(adapter);
        Assert.Equal(0, pace.SecondsOf(new Ultima5DrawEvent(Ultima5Drawing.Page, page)), 0.0001);
        IsNear(measured, pace.SecondsOf(new Ultima5DrawEvent(Ultima5Drawing.Area, left, left == 8 ? 8 : 14, left == 8 ? 183 : 175, left == 8 ? 183 : 178, 0)), 0.06);
    }

    [Theory]
    [InlineData(Ultima5Drawing.Sprite, 24, 56, 7.76)]
    [InlineData(Ultima5Drawing.Sprite, 24, 32, 4.46)]
    [InlineData(Ultima5Drawing.Sprite, 16, 16, 1.68)]
    public void A_picture_with_holes_takes_as_long_as_it_is_large(Ultima5Drawing operation, int width, int height, double measured) =>
        IsNear(measured, PaceOf(Ultima5Adapter.Ega, width, height, true).SecondsOf(new Ultima5DrawEvent(operation, 0, 0, 0, 40, 40)));

    /// <summary>The program waits for whole ticks after its drawing. The loop's turns were as long as this in the running original.</summary>
    [Theory]
    [InlineData(Ultima5PresentationChoice.Dos, 0, 12, 2)]
    [InlineData(Ultima5PresentationChoice.Dos, 0, 0, 3)]
    [InlineData(Ultima5PresentationChoice.Dos, 0x21, 12, 3)]
    [InlineData(Ultima5PresentationChoice.Cga, 0, 12, 2)]
    [InlineData(Ultima5PresentationChoice.Cga, 0, 0, 3)]
    [InlineData(Ultima5PresentationChoice.Tandy, 0, 12, 2)]
    [InlineData(Ultima5PresentationChoice.Tandy, 0, 0, 3)]
    public void A_turn_of_the_waiting_loop_lasts_as_many_ticks_as_the_programs(object look, int place, int hour, int ticks) =>
        TurnsLast(ticks, (Ultima5PresentationChoice)look, module => Party(module, place, hour));

    /// <summary>In a dungeon of stone, a cave and a mine, in a hall without walls near by.</summary>
    [Theory]
    [InlineData(Ultima5PresentationChoice.Cga, 0x21, 1)]
    [InlineData(Ultima5PresentationChoice.Dos, 0x22, 4)]
    [InlineData(Ultima5PresentationChoice.Cga, 0x22, 2)]
    [InlineData(Ultima5PresentationChoice.Dos, 0x23, 4)]
    public void A_turn_in_an_open_hall_lasts_as_many_ticks_as_the_programs(object look, int place, int ticks) =>
        TurnsLast(ticks, (Ultima5PresentationChoice)look, module => Party(module, place, 12, hasWalls: false));

    /// <summary>
    /// The first letter switches the driver's noise for what appears dot by dot off. In play the view appeared in 2.212 s without a sound, and no key cuts it.
    /// </summary>
    [Theory]
    [InlineData(Ultima5PresentationChoice.Dos, 2.212, false)]
    [InlineData(Ultima5PresentationChoice.Dos, 2.212, true)]
    [InlineData(Ultima5PresentationChoice.Cga, 0.870, false)]
    [InlineData(Ultima5PresentationChoice.Tandy, 0.878, false)]
    public void The_view_appears_silently_in_play(object look, double measured, bool isKeyTyped)
    {
        const double step = 0.001;
        if (Ultima5HostTests.Start((Ultima5PresentationChoice)look) is not var (_, files, display, module))
            return;
        files.Written["SAVED.GAM"] = Party(module, 0, 12);
        files.Written["SAVED.OOL"] = new byte[0x200];
        var isHeard = false;
        var host = new Ultima5Host(module, files, display, sounds => isHeard |= sounds.Any(sound => sound.Clocks != Ultima5Sound.Off));
        host.LoadGame();
        Ultima5HostTests.Settle(host);
        isHeard = false;
        host.Perform(session => session.DissolveView());
        if (isKeyTyped)
            host.Type(' ');
        // The waiting loop goes on when the view is there, and takes the key. A turn of it, up to three ticks and what it draws, comes on top.
        var (time, shown) = (0.0, host.Session.CursorStep);
        for (; host.Session.CursorStep == shown && time < 10; time += step)
            host.Advance(step);
        Assert.False(isHeard);
        Assert.InRange(time, measured - 0.05, measured + 0.4);
    }

    /// <summary>Before the first letter, as in the title, it has its noise, a tone for every second dot, and a key ends it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void What_appears_before_the_first_letter_is_heard(bool isKeyTyped)
    {
        const double step = 0.001, dotPair = 0.000276, longest = 6;
        const int side = 176, pairs = side * side / 2;
        if (Ultima5HostTests.Start(Ultima5PresentationChoice.Dos) is not var (_, files, display, module))
            return;
        var tones = 0;
        var host = new Ultima5Host(module, files, display, sounds => tones += sounds.Count(sound => sound.Clocks != Ultima5Sound.Off && Math.Abs(sound.Seconds - dotPair) < 1e-9));
        host.Perform(session => session.DissolveView());
        for (var time = 0.0; time < longest; time += step)
        {
            if (isKeyTyped && tones > pairs / 2)
                host.Type(' ');
            host.Advance(step);
            if (tones >= pairs)
                break;
        }
        if (isKeyTyped)
            Assert.InRange(tones, pairs / 2, pairs * 3 / 4);
        else
            Assert.Equal(pairs, tones);
    }

    /// <summary>The logo turns, the signature is written, the name appears and the words are burnt in, as long as in the running original.</summary>
    [Theory]
    [InlineData(Ultima5PresentationChoice.Dos, 2.164, 4.783, 4.463, 21.184)]
    [InlineData(Ultima5PresentationChoice.Cga, 2.261, 4.783, 3.082, 15.276)]
    [InlineData(Ultima5PresentationChoice.Tandy, 1.558, 4.783, 3.093, 16.008)]
    public void The_title_lasts_as_long_as_the_programs(object look, double logo, double signature, double name, double words)
    {
        const double step = 0.001, longest = 60, tolerance = 0.02;
        if (Ultima5HostTests.Start((Ultima5PresentationChoice)look) is not var (_, files, display, module))
            return;
        var time = 0.0;
        var watched = new WatchedDisplay(display, () => time);
        var host = new Ultima5Host(module, files, watched, _ => { });
        for (; time < longest && !watched.Times.ContainsKey(Ultima5Drawing.Row); time += step)
            host.Advance(step);
        Assert.Null(host.Failure);
        Lasts(logo, Ultima5Drawing.Spin);
        Lasts(signature, Ultima5Drawing.Point);
        Lasts(name, Ultima5Drawing.Dissolve);
        Lasts(words, Ultima5Drawing.Flames);

        void Lasts(double measured, Ultima5Drawing part)
        {
            var (first, last) = watched.Times[part];
            Assert.InRange(last - first, measured * (1 - tolerance) - 0.03, measured * (1 + tolerance));
        }
    }

    /// <summary>Notes when each kind of drawing is first and last seen.</summary>
    private sealed class WatchedDisplay(IUltima5Display display, Func<double> now) : IUltima5Display
    {
        internal Dictionary<Ultima5Drawing, (double First, double Last)> Times { get; } = [];

        public int Width => display.Width;
        public int Height => display.Height;
        public Ultima5Adapter Adapter => display.Adapter;
        public void Paint(Span<uint> pixels) => display.Paint(pixels);
        public Ultima5Picture Picture(Ultima5PictureFile name, int part) => display.Picture(name, part);
        public void Reset() => display.Reset();
        public void Advance(double seconds) => display.Advance(seconds);

        public void Show(Ultima5Event value)
        {
            if (value is Ultima5DrawEvent { Operation: Ultima5Drawing.Spin or Ultima5Drawing.Point or Ultima5Drawing.Row } drawing)
                Note(drawing.Operation);
            display.Show(value);
        }

        public void Reveal(int left, int top, int width, int dot)
        {
            Note(Ultima5Drawing.Dissolve);
            display.Reveal(left, top, width, dot);
        }

        public IEnumerable<int> BurnIn(int file)
        {
            foreach (var crackle in display.BurnIn(file))
            {
                Note(Ultima5Drawing.Flames);
                yield return crackle;
            }
        }

        private void Note(Ultima5Drawing part) => Times[part] = (Times.TryGetValue(part, out var times) ? times.First : now(), now());
    }

    private static void TurnsLast(int ticks, Ultima5PresentationChoice look, Func<Ultima5DosModule, byte[]> party)
    {
        const double step = 0.001;
        const int turns = 6;
        if (Ultima5HostTests.Start(look) is not var (host, files, _, module))
            return;
        files.Written["SAVED.GAM"] = party(module);
        files.Written["SAVED.OOL"] = new byte[0x200];
        host.LoadGame();
        Ultima5HostTests.Settle(host);
        Ultima5HostTests.Pass(host, 2);
        double time = 0, first = 0, last = 0;
        var shown = host.Session.CursorStep;
        for (var turn = -1; turn < turns && time < 10; time += step)
        {
            host.Advance(step);
            if (host.Session.CursorStep == shown)
                continue;
            shown = host.Session.CursorStep;
            last = time;
            if (++turn == 0)
                first = time;
        }
        Assert.Null(host.Failure);
        Assert.Equal(ticks, (last - first) / turns / Tick, 0.1);
    }

    /// <summary>A party of one outdoors by its start, or in a passage of a dungeon with walls on both sides.</summary>
    internal static byte[] Party(Ultima5DosModule module, int place, int hour, bool hasWalls = true)
    {
        const int start = 0x55A6, torch = 0x58A7, cells = 0x595A, cellCount = 0x200, rowLength = 8;
        const byte wall = 0xB0, column = 1;
        var save = module.OriginalFile("INIT.GAM")!;
        void Put(int address, int value) => save[address - start] = (byte)value;
        "Ann\0"u8.CopyTo(save.AsSpan(2));
        Put(0x587C, 0x1C);
        Put(0x587F, hour);
        Put(0x5893, place);
        Put(0x5895, 0);
        if (place == 0)
        {
            // Near a moonstone the program looks for what is in sight in every turn. By day the turns were measured where it does not.
            const int stoneLocations = 0x5840, stones = 8, noon = 12;
            if (hour == noon)
                save.AsSpan(stoneLocations - start, stones).Fill(0xFF);
            var rules = module.Rules();
            Put(0x5896, rules.PlaceColumns[0]);
            Put(0x5897, rules.PlaceRows[0]);
            return save;
        }
        Put(0x5896, column);
        Put(0x5897, 3);
        Put(torch, 240);
        for (var cell = 0; cell < cellCount; cell++)
            Put(cells + cell, !hasWalls || cell % rowLength == column ? 0 : wall);
        return save;
    }
}
