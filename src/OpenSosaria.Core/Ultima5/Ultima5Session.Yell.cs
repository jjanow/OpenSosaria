using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>Yell: sails, words of power and the names of the Shadowlords. See docs/re/ultima5/commands.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>
    /// Yell (CMDS_d398). On a ship it sets or furls the sails. Else words are asked for: outdoors words of power work, in the keeps of the three flames the
    /// names of the Shadowlords.
    /// </summary>
    /// <returns>Whether it takes a turn. For the program nothing does that ends with a line of text.</returns>
    internal async Task<int> Yell()
    {
        const int longest = 30;
        if (IsShip(State.Vehicle) && State.Location < FirstFight)
        {
            var isSailing = Kind(State.Vehicle) == ShipUnderSail;
            PrintText(isSailing ? "yell-furl" : "yell-hoist");
            State.Vehicle = (byte)(State.Vehicle ^ ShipUnderSail ^ Ship);
            return Refused;
        }
        PrintText("yell-what");
        var words = await ReadLine(longest);
        if (words.Length == 0)
        {
            PrintText("yell-nothing");
            return Refused;
        }
        Put((byte)'\n');
        if (State.IsInPlace)
        {
            CallShadowlord(words);
            return Refused;
        }
        if (State.IsOutdoors)
            await SpeakPower(words);
        else
            PrintText("no-effect");
        return TurnTaken;
    }

    /// <summary>
    /// A Shadowlord comes when its name is called in a keep with a flame (CMDS_cfb0), two rows north of the party, if it lives and none is here.
    /// </summary>
    private void CallShadowlord(string words)
    {
        const int distance = 2;
        var shadowlord = 0;
        if (State.Location is >= FirstFlame and <= LastFlame)
            while (shadowlord < Shadowlords && FindText(words, text["shadowlord", shadowlord]) < 0)
                shadowlord++;
        else
            shadowlord = Shadowlords;
        if (shadowlord == Shadowlords || State.Y < distance || ShadowlordPlace(shadowlord) == None || IsShadowlordSeen())
        {
            PrintText("no-effect");
            return;
        }
        State.CalledShadowlord = (byte)shadowlord;
        var index = FindFreeObject();
        AddShadowlord(index, State.X, (byte)(State.Y - distance), State.Floor);
        PrintText("yell-shadowlord");
        Sweep(2, 2000, 30000, 1, 0x28A0);
        var thing = State.Object(index);
        thing.Tile = thing.Shown = Blank;
        DissolveTile(ViewMiddle - distance, ViewMiddle, ObjectTiles + Shadowlord);
        thing.Tile = thing.Shown = Shadowlord;
    }

    /// <summary>
    /// A word of power shakes the ground (CMDS_d248). It opens the entrance of its own dungeon next to the party, or closes it again. Next to a shrine in
    /// ruins it lets the party restore the shrine.
    /// </summary>
    private async Task SpeakPower(string words)
    {
        var word = 0;
        while (word < Dungeons && FindText(words, text["word-of-power", word]) < 0)
            word++;
        if (word == Dungeons)
        {
            PrintText("no-effect");
            return;
        }
        PrintText("yell-power");
        ShakeView();
        var entrance = rules.DungeonEntrances[word];
        foreach (var direction in (int[])[West, South, East, North])
        {
            var (rows, columns) = StepOf(direction);
            var ground = ViewCell(rows, columns);
            if (ground != entrance && ground is not (ClosedDungeon or RuinedShrine))
                continue;
            byte x = (byte)(State.X + columns), y = (byte)(State.Y + rows);
            if (ground == RuinedShrine)
            {
                await RestoreShrine(y, x, word);
                return;
            }
            var place = FirstDungeonPlace + word;
            if (State.X + columns != rules.PlaceColumns[place] || State.Y + rows != rules.PlaceRows[place])
                return;
            State.DungeonOpen(word) ^= 0x80;
            State.Cell(y, x) ^= (byte)(entrance ^ ClosedDungeon);
            SightChanged |= 2;
            return;
        }
        PrintText("no-effect");
    }

    /// <summary>A shrine is restored by its virtue and three times its mantra (CMDS_d182). They are asked for whatever the answers are.</summary>
    private async Task RestoreShrine(int y, int x, int shrine)
    {
        const int longest = 15, times = 3;
        PrintText("shrine-virtue");
        var isRight = FindText(await ReadLine(longest), text["virtue", shrine]) >= 0;
        for (var time = 0; time < times; time++)
        {
            PrintText("shrine-mantra");
            isRight &= FindText(await ReadLine(longest), text["mantra", shrine]) >= 0;
        }
        if (!isRight || rules.ShrineColumns[shrine] != x || rules.ShrineRows[shrine] != y)
        {
            Put((byte)'\n');
            return;
        }
        State.ShrineRuined(shrine) &= 0x7F;
        PrintText("shrine-restored");
        ShakeView();
        State.Cell(y, x) = Shrine;
        SightChanged |= 2;
    }
}
