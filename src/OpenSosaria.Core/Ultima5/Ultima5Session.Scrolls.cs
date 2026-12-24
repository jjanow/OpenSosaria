namespace OpenSosaria.Core;

/// <summary>Scrolls and potions (overlay CAST). See docs/re/ultima5/items.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Reads a scroll (CAST_d15e). It is used up in any case, and needs no magic points. Magic that is negated does not matter.</summary>
    private async Task<MagicResult> ReadScroll(int kind)
    {
        const int light = 0, wind = 1, protection = 2, negateMagic = 3, view = 4, summonDaemon = 5, resurrection = 6;
        const byte lightTurns = 0xF0;
        State.Scrolls(kind)--;
        PrintText("scroll");
        switch (kind)
        {
            case light:
                LightView(lightTurns);
                PrintText("scroll-light");
                SoundSpell(0);
                break;
            case wind:
                PrintText("scroll-wind");
                var direction = await ChooseSpellCell();
                if (!State.IsOnMap)
                    return MagicResult.Failed;
                CallWind(isScroll: true, direction);
                break;
            case protection:
                PrintText("scroll-protection");
                Enchant(ProtectionAura, turns: 100, sound: 2);
                break;
            case negateMagic:
                PrintText("scroll-negate-magic");
                Enchant(NegationAura, turns: 20, sound: 3);
                break;
            case view:
                PrintText("scroll-view");
                if (State.IsInFight)
                {
                    PrintText("scroll-view-not-here");
                    break;
                }
                SoundSpell(4);
                await ViewAround();
                break;
            case summonDaemon:
                PrintText("scroll-daemon");
                if (State.IsInFight)
                    return SummonDaemon(isScroll: true);
                PrintText("scroll-daemon-not-here");
                break;
            case resurrection:
                PrintText("scroll-resurrection");
                if (State.IsInFight)
                {
                    PrintText("scroll-resurrection-not-here");
                    break;
                }
                var result = Revive(Reviver.Scroll, await ChooseSpellMember());
                ShowParty();
                return result;
            // Time does not stand still where the Shadowlords are at home, nor in Doom.
            default:
                if (State.Location is Stonegate or Doom)
                {
                    PrintText("scroll-no-effect");
                    SoundFailure();
                    break;
                }
                PrintText("scroll-negate-time");
                Enchant(TimeStop, turns: 20, sound: 7);
                break;
        }
        return MagicResult.Succeeded;
    }

    /// <summary>
    /// Drinks a potion (CAST_d2da): in a fight the one who acts, else a chosen member. One in sixteen poisons no matter its colour but puts to sleep, and
    /// one in sixteen does what any potion does.
    /// </summary>
    private async Task<MagicResult> DrinkPotion(int colour)
    {
        const int asleep = 0, healing = 1, cure = 2, poison = 3, sleep = 4, polymorph = 5, invisibility = 6;
        const byte rat = 0x90;
        State.Potions(colour)--;
        PrintText("potion");
        var actor = Actor(State.Acting & Ultima5Actor.Count - 1);
        var member = State.IsInFight ? actor.Number : await ChooseSpellMember();
        if (member < 0)
            return MagicResult.Told;
        SoundSpell(colour);
        var effect = Random.Next(15) switch { 0 => sleep, 1 => Random.Next(7), _ => colour };
        var character = State.Character(member);
        switch (effect)
        {
            case asleep when character.Status != Ultima5Character.Asleep:
            case cure when character.Status != Ultima5Character.Poisoned:
            case poison or sleep when character.Status != Ultima5Character.Good:
                return MagicResult.Failed;
            case asleep:
                character.Status = Ultima5Character.Good;
                if (!State.IsInFight)
                    break;
                if (!IsMemberAsleep(State.Acting))
                    return MagicResult.Failed;
                Wake(State.Acting);
                return MagicResult.Succeeded;
            case healing:
                if (!Heal(member))
                    return MagicResult.Failed;
                PrintText("potion-healed");
                break;
            case cure:
                character.Status = Ultima5Character.Good;
                PrintText("potion-cured");
                break;
            case poison:
                character.Status = Ultima5Character.Poisoned;
                PrintText("potion-poisoned");
                break;
            case sleep:
                // The program takes the member's number for its place among those who fight.
                if (State.IsInFight)
                    PutToSleep(rules.PlaysAsProgram ? member : State.Acting);
                else
                    character.Status = Ultima5Character.Asleep;
                PrintText("potion-slept");
                break;
            case polymorph when State.IsInFight:
                PrintText("potion-poof");
                LookLike(rat);
                return MagicResult.Succeeded;
            case invisibility when State.IsInFight:
                actor.Set(Ultima5ActorFlags.Unseen);
                PrintText("potion-invisible");
                LookLike(UnseenPicture);
                return MagicResult.Succeeded;
            case > invisibility when State.IsOnMap:
                ShowThroughWalls();
                return MagicResult.Succeeded;
            default:
                PrintText("potion-nothing");
                return MagicResult.Succeeded;
        }
        ShowParty();
        return MagicResult.Succeeded;

        void LookLike(byte tile)
        {
            var thing = State.Object(actor.Thing);
            thing.Tile = thing.Shown = tile;
        }
    }
}
