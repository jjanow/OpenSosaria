namespace OpenSosaria.Core;

/// <summary>Camping and being ambushed. See docs/re/ultima4/battle.md, "Camp".</summary>
public sealed partial class Ultima4Session
{
    // Routine 8ab0
    private async Task HoleUp()
    {
        const int hours = 10, movesBetween = 100, allMagic = 99, healing = 0x77, moreHealing = 99;
        await Print(text["camp"]);
        if (Scene != Ultima4Scene.Dungeon && Party.Location != 0)
        {
            await Decline("not-here");
            return;
        }
        if (Party.Transport != Ultima4Places.OnFoot)
        {
            await Decline("only-on-foot");
            return;
        }
        LoadBattlefield(text[Scene == Ultima4Scene.Dungeon ? "dungeon-camp-battlefield" : "camp-battlefield"]);
        Array.Clear(Battlefield.Tile);
        Array.Clear(Battlefield.Shown);
        for (var i = Party.Size - 1; i >= 0; i--)
            ShowMemberAs(i, Party.Members[i].IsAlive ? Ultima4Tiles.Body : (byte)0);
        ShowParty();
        await Print(text["camp-resting"]);
        SceneBefore = Scene;
        Scene = Ultima4Scene.Camp;
        Play(Ultima4Music.Silence);
        await Delay(hours);
        if ((Random.Next() & 7) == 0)
            await AmbushCamp();
        else if (Party.Moves / movesBetween == Party.LastCamp)
            await Print(text["camp-no-effect"]);
        else
        {
            Party.LastCamp = (ushort)(Party.Moves / movesBetween);
            for (var i = Party.Size - 1; i >= 0; i--)
            {
                var member = Party.Members[i];
                if (!member.IsAlive)
                    continue;
                if (member.Status == Ultima4Character.Asleep)
                    member.Status = Ultima4Character.Good;
                Heal(i, Random.Next() & healing);
                Heal(i, moreHealing);
                member.MagicPoints = allMagic;
            }
            // This brings the magic points down to what each can have.
            RegainMagic();
            await Print(text["camp-healed"]);
        }
        ShowParty();
        Scene = SceneBefore;
        Play(Ultima4Music.Resume);
        if (Scene == Ultima4Scene.Dungeon)
            redrawsDungeon = true;
    }

    /// <summary>A fight that begins with everybody asleep (routine 8a5a).</summary>
    private async Task AmbushCamp()
    {
        await Print(text["camp-ambushed"]);
        FightPlace = (Party.X, Party.Y);
        Attacker = Enemy = rules.Ambusher(Random.Next() & 7);
        for (var i = Party.Size - 1; i >= 0; i--)
            if (Party.Members[i].Status == Ultima4Character.Good)
                Party.Members[i].Status = Ultima4Character.Asleep;
        ShowParty();
        await FightOnField();
    }

    /// <summary>Robbers meet the party at night in an inn (routine d7a8).</summary>
    internal async Task FightAtInn()
    {
        await Print(text["inn-night-attack"]);
        var before = Scene;
        Scene = Ultima4Scene.Camp;
        Attacker = Enemy = Ultima4Creatures.Rogue;
        // Routine 7d92
        LoadBattlefield(text["inn-battlefield"]);
        await FightOnField();
        Scene = before;
    }
}
