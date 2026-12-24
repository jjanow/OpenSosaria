namespace OpenSosaria.Core;

/// <summary>Spells that spread from the caster to one side of a battlefield (overlay CAST). See docs/re/ultima5/magic.md.</summary>
public sealed partial class Ultima5Session
{
    /// <summary>The four clouds, by the program's numbers.</summary>
    internal enum CloudKind { Sleep = 1, Poison = 2, Fire = 3, Death = 4 }

    /// <summary>A cloud, and what it does to everyone in the cells that it reached, friends too (CAST_dee0).</summary>
    private async Task<MagicResult> CastCloud(CloudKind kind, int caster)
    {
        const byte reached = 0x80;
        var direction = await ChooseSpellCell();
        Noise(700, kind switch { CloudKind.Sleep => 16000, CloudKind.Poison => 19200, _ => 20800 }, 800);
        // The program's cloud has no way to go then, and never ends.
        if (direction == 0)
            return MagicResult.Told;
        var colour = kind switch { CloudKind.Sleep => Violet, CloudKind.Poison => Green, CloudKind.Fire => Red, _ => Blue };
        foreach (var (x, y) in SpreadCloud(direction, caster, colour + 8))
            for (var index = Ultima5Actor.Count - 1; index >= 0; index--)
            {
                var actor = Actor(index);
                if (actor.X != x || actor.Y != y || (actor.Wait & reached) != 0 || actor.IsFree || actor.Is(Ultima5ActorFlags.Gone))
                    continue;
                actor.Wait |= reached;
                if (SufferCloud(kind, index, caster))
                    ShowWound(caster, index);
                break;
            }
        for (var index = 0; index < Ultima5Actor.Count; index++)
            Actor(index).Wait &= unchecked((byte)~reached);
        return MagicResult.Told;
    }

    /// <returns>Whether it did anything.</returns>
    private bool SufferCloud(CloudKind kind, int index, int caster)
    {
        const int hottest = 30;
        switch (kind)
        {
            case CloudKind.Sleep or CloudKind.Death when Resists(0, index, caster) || IsBeyondMagic(index):
            case CloudKind.Poison when Roll30() < Ability(AbilityKind.Evasion, index):
                return false;
        }
        FlashObject(index);
        switch (kind)
        {
            case CloudKind.Sleep:
                PutToSleep(index);
                break;
            case CloudKind.Poison:
                PoisonActor(caster, index);
                break;
            case CloudKind.Fire:
                HurtBySpell(Random.Next(hottest), index, caster);
                break;
            case CloudKind.Death:
                HurtBySpell(Ultima5Attack.Kills, index, caster);
                break;
        }
        return true;
    }

    /// <summary>
    /// 21 rays spread from the caster's edge, each up to 15 points at a time, until something bars them or they leave the field (CAST_dbb6).
    /// The middle one goes straight on, the others aside, the outer ones most.
    /// </summary>
    /// <returns>The cells with somebody or something in them that a ray reached, in that order.</returns>
    internal List<(int X, int Y)> SpreadCloud(int direction, int caster, int colour)
    {
        const int atOnce = 15, middleRay = 10, unit = 10, most = 63;
        var cells = new List<(int X, int Y)>();
        var actor = Actor(caster);
        var (forwardX, forwardY) = direction switch { West => (-1, 0), East => (1, 0), North => (0, -1), _ => (0, 1) };
        // The later rays turn aside to the right of the way north and south, and up on the way west and down on the way east.
        var (asideX, asideY) = direction switch { West => (0, -1), East => (0, 1), North => (1, 0), _ => (-1, 0) };
        var rays = new (int X, int Y, int Left, bool IsOver)[Ultima5Rules.CloudRays];
        for (var ray = 0; ray < rays.Length; ray++)
            rays[ray] = (actor.X * CellPixels + CellPixels + forwardX * CellPixels / 2, actor.Y * CellPixels + CellPixels + forwardY * CellPixels / 2, rules.CloudSlope(ray), false);
        while (rays.Any(ray => !ray.IsOver))
            for (var number = 0; number < rays.Length; number++)
            {
                ref var ray = ref rays[number];
                if (ray.IsOver)
                    continue;
                for (var points = Random.Next(atOnce); points > 0 && !ray.IsOver; points--)
                {
                    if (!DrawCloudPoint(ray.X, ray.Y, colour))
                    {
                        ray.IsOver = true;
                        break;
                    }
                    NoteCell();
                    (ray.X, ray.Y, ray.Left) = (ray.X + forwardX, ray.Y + forwardY, ray.Left - unit);
                    if (ray.Left >= 1)
                        continue;
                    var side = number < middleRay ? -1 : 1;
                    (ray.X, ray.Y, ray.Left) = (ray.X + side * asideX, ray.Y + side * asideY, ray.Left + rules.CloudSlope(number));
                }
            }
        EndTone();
        return cells;

        // A cell with an object is 0 in the view. It counts once.
        void NoteCell()
        {
            if (cells.Count >= most || !IsOnField(State.StepY, State.StepX) || State.View[State.StepY * ViewStride + State.StepX] != 0)
                return;
            cells.Add((State.StepX, State.StepY));
            State.View[State.StepY * ViewStride + State.StepX] = Unseen;
        }
    }

    /// <summary>
    /// Two points of a cloud, with a crackle (CAST_db30). Only on every other line does the program find out which cell that is, in StepX and StepY.
    /// </summary>
    /// <returns>Whether the ray can go on.</returns>
    private bool DrawCloudPoint(int x, int y, int colour)
    {
        const int first = 8, last = 0xB6;
        if (x is < first or > last || y is < first or > last)
        {
            State.StepX = State.StepY = -1;
            return false;
        }
        SetColour(colour);
        Draw(Ultima5Drawing.Point, x, y);
        Draw(Ultima5Drawing.Point, x + 1, y);
        StartTone(Random.Next(10000, 100));
        if (y % 2 == 0)
            return true;
        LocatePixel(x, y);
        return LetsFly(State.StepY, State.StepX);
    }
}
