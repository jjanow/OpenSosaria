using static OpenSosaria.Core.Ultima5Ground;
using static OpenSosaria.Core.Ultima5Things;

namespace OpenSosaria.Core;

/// <summary>What the people of a place do to the party and suffer from it. See docs/re/ultima5/people.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>Whether a person, or the sandalwood box, is gone from this place for good (TOWN_81d0).</summary>
    internal bool IsLost(int number)
    {
        const byte sandalwoodBox = 0x0E;
        return State.Person(number).Tile is sandalwoodBox or >= FirstPerson && (State.Lost & 1u << number) != 0;
    }

    /// <summary>A person will never be seen in this place again, unless it is a guard or a creature (TOWN_8222).</summary>
    internal void LosePerson(int number)
    {
        if (number is < 0 or >= Ultima5Person.Count)
            return;
        var kind = Kind(State.Person(number).Tile);
        if (kind is not Guard and < SeaHorse or Shard)
            State.Lost |= 1u << number;
    }

    /// <summary>Takes a person and its object out of the place for this visit (TOWN_8280).</summary>
    internal void RemovePerson(int number)
    {
        var person = State.Person(number);
        var thing = State.Object(person.Object);
        SetObject(person.Object, 0, 0, 0, 0, 0, thing.Quality);
        thing.Animation = thing.Extra = 0;
        (person.Doing, person.X, person.Y, person.Floor, person.Conversation) = (Ultima5Person.Nothing, 0, 0, 0, 0);
        person.Behaviour.Clear();
        person.Tile = 0;
        SightChanged |= 2;
    }

    /// <summary>The person that an object is, or -1 (TOWN_82ee).</summary>
    internal int PersonAt(int index)
    {
        for (var number = 0; number < Ultima5Person.Count; number++)
        {
            var person = State.Person(number);
            if (person.Object == index && person.Tile != 0 && person.Doing != Ultima5Person.Nothing)
                return number;
        }
        return -1;
    }

    /// <summary>
    /// A person attacks the party from now on (TOWN_8a2e): people wherever it is, things that only look like none when it is near.
    /// </summary>
    private void Anger(int number)
    {
        const byte firstRestless = 0x2F;
        var person = State.Person(number);
        person.Hour.Clear();
        person.Behaviour.Fill(person.Tile < firstRestless ? Ultima5Person.AttacksWhenNear : Ultima5Person.Attacks);
    }

    /// <summary>A person runs from the party from now on (TOWN_8aa4), if it keeps hours or has just sent the party away.</summary>
    private void Frighten(int number)
    {
        var person = State.Person(number);
        if (!IsCommoner(person.Tile) || person.Conversation != Ultima5Person.Hateful && !person.Hour.ContainsAnyExcept((byte)0))
            return;
        person.Conversation = Ultima5Person.Frightened;
        person.Behaviour.Fill(Ultima5Person.Flees);
    }

    /// <summary>All guards of the place come for the party, and half of the others flee (TOWN_8b28).</summary>
    internal void CallGuards()
    {
        for (var number = 0; number < Ultima5Person.Count; number++)
        {
            var person = State.Person(number);
            if (person.Doing == Ultima5Person.Nothing)
                continue;
            if (person.Tile is Guard or Daemon or Shadowlord)
                Anger(number);
            else if (Random.Next(255) < 0x80)
                Frighten(number);
        }
    }

    /// <summary>The party fights a person, who is gone afterwards (TOWN_8b8c), unless the party fled. The program takes it away then too.</summary>
    private async Task FightPerson(int number)
    {
        if (rules.PlaysAsProgram)
            LosePerson(number);
        await BeginFight(State.Person(number).Object);
        if (!rules.PlaysAsProgram && IsWon != 0)
            LosePerson(number);
        if (rules.PlaysAsProgram || IsWon != 0)
            RemovePerson(number);
        LoadFloor(false);
        BringShadowlord();
    }

    /// <summary>
    /// Attack in a place (TOWN_8bb6). It costs karma and brings the guards. One who sleeps or is held in stocks or manacles is murdered without a
    /// fight, but not Lord British. A mirror breaks.
    /// </summary>
    internal async Task<int> AttackInPlace()
    {
        const byte karma = 5;
        PrintText("attack");
        if (State.Cell(State.Y, State.X) < Swamp && State.Vehicle != OnFoot)
        {
            PrintText("on-foot");
            return Refused;
        }
        if (!await ChooseDirection())
            return TurnTaken;
        int x = State.X + State.StepX, y = State.Y + State.StepY;
        ref var ground = ref State.Cell(y, x);
        if (ground == Mirror)
        {
            ground = BrokenMirror;
            PrintText("attack-broken");
            Cue(Ultima5Cue.MirrorBreaks);
            for (var highest = 2000; highest < 20000; highest += 1000)
                Noise(highest, 120, 40);
            SightChanged |= 2;
            return TurnTaken;
        }
        var tile = FindObject(x, y, State.Floor);
        if (tile < FirstPerson || Kind(tile) is Field or Whirlpool or Shard)
        {
            PrintText("attack-nothing");
            return TurnTaken;
        }
        var number = PersonAt(State.StepX);
        if (tile < SeaHorse)
            Lower(ref State.Karma, karma);
        if (tile < SeaHorse || Kind(tile) == Daemon)
            CallGuards();
        if (ground is not (Stocks or Manacles or BrokenMirror or Bed))
        {
            if (number >= 0)
                await FightPerson(number);
        }
        else if (tile == LordBritish)
            PrintText("missed");
        else
        {
            PrintText("attack-murdered");
            Lower(ref State.Karma, karma);
            FlashCell(y, x);
            if (number >= 0)
            {
                LosePerson(number);
                RemovePerson(number);
            }
        }
        return TurnTaken;
    }

    /// <summary>A person under the Shadowlord of hatred strikes the party, and runs (TOWN_92aa).</summary>
    internal void SendAway(int number)
    {
        PrintText("begone");
        HurtAll();
        Frighten(number);
    }

    /// <summary>A person has come to the party to talk, arrest or attack, or has called the guard while it talked (TOWN_9522).</summary>
    private async Task MeetPerson(bool callsGuard)
    {
        var number = State.Approaching;
        var person = State.Person(number);
        var tile = State.Object(person.Object).Tile;
        var attacks = false;
        Redraw();
        if (State.Approach == 'a' && person.Conversation == Ultima5Person.Hateful)
        {
            Put((byte)'\n');
            SendAway(number);
        }
        else if (State.Approach == 'a' && tile != Guard)
            attacks = true;
        else if (State.Approach == 'a' || callsGuard || person.Conversation != 0 && await TalkTo(number) != 0)
            attacks = await Arrest();
        if (!attacks)
            return;
        number = State.Approaching;
        if (State.Object(State.Person(number).Object).Tile < FirstPerson)
            RemovePerson(number);
        else
        {
            PrintText("attacked");
            await FightPerson(number);
        }
    }

    /// <summary>
    /// A guard arrests the party (TOWN_947e). One who goes along wakes in Yew's jail at eight in the morning without keys. In Blackthorn's palace nobody
    /// is asked.
    /// </summary>
    /// <returns>Whether the party resists.</returns>
    private async Task<bool> Arrest()
    {
        const byte cellX = 25, cellY = 4, morning = 8;
        if (State.Location == BlackthornsPalace)
        {
            if (FindFirstAble() < 0)
                return false;
            await ArrestParty();
        }
        else
        {
            PrintText("arrest");
            PrintText("arrest-question");
            int key;
            do
                key = await ReadCommandKey(Ultima5Input.YesNo, "YN");
            while (key is not ('Y' or 'N'));
            if (key == 'N')
            {
                PrintText("arrest-no");
                CallGuards();
                return true;
            }
            PrintText("arrest-yes");
            SetColour(Black);
            PrintText("arrest-awake");
            PlayMusic(Ultima5Music.Towne);
            (State.Location, State.X, State.Y, SightChanged) = (Yew, cellX, cellY, 1);
            while (State.Hour != morning)
                PassTime(20);
            State.Keys = 0;
            State.Floor = 0;
        }
        EnterPlace(1);
        return false;
    }
}
