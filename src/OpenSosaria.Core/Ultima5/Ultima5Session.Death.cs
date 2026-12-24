namespace OpenSosaria.Core;

/// <summary>Death, and the way back to Lord British's castle (overlay BLCKTHRN). See docs/re/ultima5/arrest-and-death.md.</summary>
public sealed partial class Ultima5Session
{
    private const string KarmaTexts = "KARMA.DAT";

    /// <summary>All are dead. In the dark a call reaches the Avatar, and the party lives again (routine aba0).</summary>
    internal async Task LoseParty()
    {
        const byte dead = 0x1E, avatar = 0x1C, spirit = 0x74;
        const int middle = 5, middleCell = middle * 32 + middle;
        PlayMusic(Ultima5Music.Silence);
        LightView(State.SpellLight);
        State.Vehicle = dead;
        if (State.Location < FirstDungeon)
            Redraw();
        Pause(10);
        var location = State.Location;
        State.Location = State.Acting = Nowhere;
        PrintText("death-darkness");
        DissolveInto(() => { });
        for (var row = 0; row < 11; row++)
            State.Field.Slice(row * Ultima5State.MapSide, 11).Fill(None);
        for (var index = 0; index < Ultima5Object.Count; index++)
            SetObject(index, 0, 0, 0, 0, 0, 0);
        Redraw();
        PrintText("death-refuge");
        Pause(14);
        PrintText("death-peace");
        Pause(28);
        PrintText("death-disturbed");
        State.Field[middleCell] = 0;
        var self = State.Object(0);
        (self.Tile, self.Shown, self.X, self.Y) = (avatar, avatar, middle, middle);
        Redraw();
        for (var number = 0; number < 6; number++)
        {
            var (step, start, count, added) = rules.DeathChord(number);
            Sweep(step, start, count, 1, added);
        }
        PrintText("death-shouts");
        Pause(6);
        LightCandle(2, 0x5E);
        LightCandle(8, 0x5F);
        PrintText("death-thunder");
        ShakeView();
        ShakeView();
        var visitor = Appear(row: 2, column: middle, 0x100 + spirit);
        visitor.Tile = visitor.Shown = spirit;
        Redraw();
        PrintText("death-quote");
        Print(TextAt(files.Read(KarmaTexts), rules.KarmaText(State.Karma / 20)));
        Put(Quote);
        await ReadCommandKey(Ultima5Input.AnyKey);
        PrintText("death-words");
        Pause(4);
        for (var member = 0; member < State.PartyCount; member++)
        {
            Sweep(2, 2000, 30000, 1, 36400 / (member + 7));
            Revive(Reviver.Other, member);
            State.Character(member).HitPoints = State.Character(member).MaximumHitPoints;
            ShowParty();
        }
        PrintText("death-vertigo");
        Pause(4);
        DissolveInto(() => DrawTile(middle, middle, 0x100 + avatar));
        WakeInCastle(location);
        PlayMusic(Ultima5Music.BritishsCastle);
    }

    /// <summary>Early in the morning the party is in Lord British's castle, with some karma and something to eat.</summary>
    private void WakeInCastle(byte location)
    {
        const byte castle = 0x11, onFoot = 0x1C, bed = 10, wakes = 6, leastKarma = 75;
        const short rations = 63;
        State.Karma = Math.Max(State.Karma, leastKarma);
        (State.Location, State.Floor, State.Vehicle, State.X, State.Y) = (castle, 1, onFoot, bed, bed);
        (State.AuraTurns, State.Aura) = (0, 0);
        while (State.Hour != wakes)
            PassTime(9);
        (State.SpellLight, State.TorchLight) = (0, 0);
        if (State.Food == 0)
            State.Food = rations;
        if (location is > 0 and < FirstDungeon)
            EnterPlace(1);
    }

    private void DissolveInto(Action draw)
    {
        SelectPage(1);
        SetColour(Black);
        Fill(ViewLeft, ViewTop, ViewRight, ViewBottom);
        draw();
        SelectPage(0);
        DissolveView();
    }

    /// <summary>A picture comes out of the dark. The object only keeps its place free meanwhile.</summary>
    private Ultima5Object Appear(int row, int column, int tile)
    {
        const byte magic = 0x16;
        var thing = State.Object(CompanionObject);
        (thing.Tile, thing.Shown, thing.X, thing.Y) = (magic, magic, (byte)column, (byte)row);
        State.Field[row * Ultima5State.MapSide + column] = 0;
        DissolveTile(row, column, tile);
        return thing;
    }

    private void LightCandle(int column, byte tile)
    {
        const int row = 7;
        var thing = Appear(row, column, tile);
        State.Field[row * Ultima5State.MapSide + column] = tile;
        thing.Tile = 0;
        Redraw();
        Pause(4);
    }
}
