namespace OpenSosaria.Core;

/// <summary>Mixing reagents for spells. See docs/re/ultima5/commands.md.</summary>
public sealed partial class Ultima5Session
{
    private const int ReagentKinds = 8, NoReagents = -1;

    /// <summary>
    /// Mix (CMDS_da58): a spell, a set of reagents and a number of mixtures. The right set gives that many spells, up to 99. A wrong one goes off as a
    /// trap for the first who can act.
    /// </summary>
    internal async Task MixReagents()
    {
        const int most = 99;
        var hasAny = false;
        for (var reagent = 0; reagent < ReagentKinds; reagent++)
            hasAny |= State.Reagents(reagent) != 0;
        if (!hasAny)
        {
            PrintText("mix-no-reagents");
            return;
        }
        PrintText("mix-spell");
        var spell = await ChooseSpell();
        if (spell == -1)
            PrintText("mix-none");
        else
        {
            Put((byte)'\n');
            foreach (var code in "\u001b,\u001a,\u0018,\u0019")
                Put((byte)code);
            PrintText("mix-help");
            var reagents = await ChooseReagents();
            if (reagents != NoReagents && await ReadMixtures(reagents) is > 0 and var amount)
                Mix(spell, reagents, amount);
        }
        ClearTitle();
        DrawMiddleEdge();
        ShowParty();

        void Mix(int spell, int reagents, int amount)
        {
            if (reagents == 0)
            {
                PrintText("mix-nothing");
                return;
            }
            PrintText("mix-mixing");
            if (State.Location < FirstDungeon)
                Watch(10);
            else
                Pause(10);
            for (var reagent = 0; reagent < ReagentKinds; reagent++)
                if (IsIn(reagents, reagent))
                    State.Reagents(reagent) -= (byte)amount;
            if (spell >= 0 && rules.Recipe(spell) == reagents)
            {
                PrintText("mix-done");
                Raise(ref State.Spells(spell), amount, most);
                return;
            }
            Put((byte)'\n');
            FindFirstAble();
            SpringTrap(State.StepX);
        }
    }

    /// <summary>Whether a set of reagents, as recipes have it, holds one.</summary>
    private static bool IsIn(int reagents, int reagent) => (reagents & 0x80 >> reagent) != 0;

    /// <summary>The reagents owned, as a list where Space or Enter marks and M ends (CMDS_d83e).</summary>
    /// <returns>A set, or <see cref="NoReagents"/> after Escape.</returns>
    private async Task<int> ChooseReagents()
    {
        const int left = 24, top = 1, right = 39, bottom = 9, markColumn = 3;
        const byte mark = 0x0F;
        var owned = Enumerable.Range(0, ReagentKinds).Where(reagent => State.Reagents(reagent) != 0).ToArray();
        SelectWindow(PartyWindow);
        DefineWindow(PartyWindow, left, top, right - 1, bottom);
        Put(ClearWindow);
        DefineWindow(PartyWindow, left, top, right, bottom);
        OpenMiddleEdge();
        ShowTitle(text["mix-title"]);
        foreach (var reagent in owned)
        {
            Put((byte)'\n');
            Put((byte)' ');
            PrintNumber(State.Reagents(reagent), 2, '0');
            Put((byte)' ');
            PrintText($"reagent-{reagent}");
        }
        int line = 0, chosen = 0;
        TurnMemberOver(line + 1);
        for (var isDone = false; !isDone;)
        {
            SelectWindow(MessageWindow);
            var key = await ReadCommandKey(Ultima5Input.List, "M");
            switch (key)
            {
                case West or North when line > 0:
                case East or South when line < owned.Length - 1:
                    TurnMemberOver(line + 1);
                    line += key is West or North ? -1 : 1;
                    TurnMemberOver(line + 1);
                    break;
                case Ultima5Keys.Enter or Ultima5Keys.Space:
                    chosen ^= 0x80 >> owned[line];
                    SelectWindow(PartyWindow);
                    MoveCursor(line + 1, markColumn);
                    Put(Invert);
                    Put(IsIn(chosen, owned[line]) ? mark : (byte)' ');
                    Put(Invert);
                    break;
                case 'M':
                    PrintText("mix-chosen");
                    isDone = true;
                    break;
                case Ultima5Keys.Escape:
                    Put((byte)'\n');
                    (chosen, isDone) = (NoReagents, true);
                    break;
            }
        }
        TurnMemberOver(line + 1);
        SelectWindow(MessageWindow);
        return chosen;
    }

    /// <summary>How many mixtures to make (CMDS_d9f0), asked again while a reagent does not suffice.</summary>
    private async Task<int> ReadMixtures(int reagents)
    {
        while (true)
        {
            PrintText("mix-how-many");
            var amount = await ReadNumber(2);
            var suffices = true;
            for (var reagent = 0; reagent < ReagentKinds; reagent++)
                suffices &= !IsIn(reagents, reagent) || State.Reagents(reagent) >= (ushort)amount;
            if (suffices)
                return amount;
            PrintText("mix-too-few");
        }
    }
}
