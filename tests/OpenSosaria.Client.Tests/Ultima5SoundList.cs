using OpenSosaria.Core;

namespace OpenSosaria.Client.Tests;

/// <summary>One call of the program's speaker routines, with its numbers in the order of <see cref="Ultima5Session.RunSound"/>.</summary>
internal sealed record Ultima5SoundCall(string Routine, params int[] Numbers);

/// <summary>A sound of the game under a plain name.</summary>
internal sealed record Ultima5NamedSound(string Name, params Ultima5SoundCall[] Calls);

/// <summary>
/// Every sound of Ultima V that has numbers of its own, by what it is heard for. The sounds that random numbers and drawing make (clouds, quakes, and
/// what appears dot by dot) are not here: <see cref="Ultima5SoundTests"/> plays them from the routines themselves.
/// </summary>
internal static class Ultima5SoundList
{
    internal static IEnumerable<Ultima5NamedSound> All(Ultima5Rules rules)
    {
        yield return new("steps", Noise(1000, 25, 1), new("count", 20), Noise(1500, 25, 1));
        yield return new("way-blocked", Tone(200, 165));
        yield return new("fight-command-refused", Tone(150, 220), Tone(150, 150));
        // Around the party.
        yield return new("clock-tick", Tone(3, 3000));
        yield return new("clock-tock", Tone(3, 2000));
        yield return new("clock-strikes", Sweep(-10, 20000, 2000, 0xC2C));
        yield return new("waterfall", Noise(10000, 60, 20));
        yield return new("fountain", Noise(25000, 30, 10));
        foreach (var note in rules.TuneNotes.ToArray().Where(note => note != 0).Distinct().Order())
            yield return new($"harpsichord-tune-note-{note:00}", Sweep(-10, 20000, 2000, rules.TunePitch(note)));
        for (var note = 0; note < 10; note++)
            yield return new($"harpsichord-key-{note}", Sweep(-4, 20000, 4000, rules.HarpsichordPitch(note)));
        // Dungeons.
        foreach (var loudness in new[] { 15, 11, 7, 3 })
            yield return new($"dungeon-step-{loudness:00}", Noise(20000, loudness, 1));
        for (var distance = 0; distance < 3; distance++)
            yield return new($"dungeon-drop-{distance}-cells-away", Slide(3200, 3500, 1, 20 - distance * 8));
        yield return new("dungeon-sleep-or-poison-field", Noise(3500, 50, 1));
        yield return new("dungeon-electric-field", Noise(20000, 500, 1));
        // Fights and harm.
        yield return new("hit-on-a-foe", Noise(2000, 3000, 10));
        yield return new("hit-on-a-member-or-trap", Noise(500, 3000, 40));
        yield return new("member-loses-hit-points", Noise(2000, 1600, 10));
        yield return new("missile", Slide(1300, 300, 5, 100));
        yield return new("blow-of-a-member", Slide(400, 750, 5, 150));
        yield return new("attack-of-a-foe", Slide(750, 400, 5, 150));
        yield return new("someone-leaves", Slide(1200, 2000, 1, 40));
        yield return new("failure-or-crack", Slide(800, 2000, 1, 50));
        yield return new("foe-possesses", Sweep(2, 1000, 30000, 0xC1C));
        yield return new("foe-gates-a-daemon", Sweep(15, 1000, 5000, 0xAC8));
        yield return new("foe-regurgitates", Noise(600, 7000, 1));
        yield return new("magic-absorbed", Sweep(2, 1000, 28000, 0x2648));
        // Travel.
        yield return new("cannon", Slide(1000, 200, 5, 300));
        yield return new("ship-collides", Noise(300, 2000, 100));
        yield return new("whirlpool-or-drowning", Slide(660, 150, 40, 7800));
        yield return new("falls-of-a-river", Slide(2500, 800, 1, 300));
        yield return new("moongate", Sweep(2, 2000, 30000, 0x170C));
        yield return new("mirror-breaks", [.. Enumerable.Range(2, 18).Select(high => Noise(high * 1000, 120, 40))]);
        yield return new("fall-into-lava", Slide(1000, 250, 40, 30000));
        // Magic and things in use.
        for (var circle = 0; circle <= 8; circle++)
        {
            var (step, start, fall, added) = rules.SpellSound(circle);
            var length = circle * 4000 + 10000;
            yield return new($"spell-of-circle-{circle}", Noise(700, circle * 1600 + 8000, 800), Sweep(step, start, length, added), Sweep(-step, fall, length, added));
        }
        foreach (var (name, length) in new[] { ("sleep", 16000), ("poison", 19200), ("fire", 20800) })
            yield return new($"cloud-of-{name}-begins", Noise(700, length, 800));
        yield return new("regalia", Sweep(1, 300, 65000, 0x1180));
        yield return new("sceptre", Sweep(1, 5000, 50000, 0x1450));
        yield return new("sceptre-reclaimed", Sweep(1, 1, 65000, 0xFD2));
        yield return new("daemon-summoned", Sweep(5, 500, 12000, 0xAC8));
        yield return new("word-of-power", Sweep(2, 2000, 30000, 0x28A0));
        yield return new("place-changes", Sweep(1, 2000, 60000, 0x19C8));
        yield return new("fanfare", [.. Enumerable.Repeat(Sweep(6, 300, 0x2A30, 0x11F8), 3), Sweep(3, 300, 0x5460, 0x17D4)]);
        yield return new("shard-or-blade", Glide(200, 0xA50));
        // Healers, shrines, camp, arrest, death and the ending.
        yield return new("healer", Sweep(1, 5000, 0x57E4, 0x100E), Sweep(-1, 0x6B6C, 0x57E4, 0x100E), Sweep(1, 1, 40000, 0x11B2), Sweep(-1, 40000, 40000, 0x11B2),
            Sweep(2, 1, 18000, 0x8FC), Sweep(-2, 36000, 18000, 0x8FC));
        yield return new("shrine-gift", Glide(200, 0xA8C));
        yield return new("shrine-task-fulfilled", Glide(150, 0xC1C));
        yield return new("shrine-task-given", [.. Enumerable.Range(0, Ultima5Rules.ShrineTones).Select(rules.ShrineTone).Select(tone => Sweep((short)tone.Step, tone.Start, tone.Count, tone.Added))]);
        yield return new("apparition-in-camp", [Sweep(6, 2500, 10000, 0xA3C), .. Enumerable.Range(0, Ultima5Rules.ApparitionNotes).Select(note => Sweep(13, 200, 5000, rules.ApparitionPitch(note)))]);
        yield return new("apparition-raises-a-level", Sweep(13, 200, 5000, 0x157C), Sweep(1, 2500, 60000, 0x157C));
        yield return new("blackthorn-appears", Sweep(5, 100, 13000, 0xAF0));
        yield return new("death-chords", [.. Enumerable.Range(0, 6).Select(rules.DeathChord).Select(chord => Sweep((short)chord.Step, chord.Start, chord.Count, chord.Added))]);
        yield return new("death-members-return", [.. Enumerable.Range(0, 6).Select(member => Sweep(2, 2000, 30000, 36400 / (member + 7)))]);
        yield return new("ending-member-lives", Sweep(1, 5000, 40000, 0x2260));
        yield return new("ending-orb", Sweep(1, 10000, 50000, 0x1450));
        // The show of the title. Its thunder and its march sound like the waterfall and the clock.
        yield return new("title-show-shot", Noise(4000, 1200, 1));
    }

    private static Ultima5SoundCall Noise(int highest, int length, int step) => new("noise", highest, length, step);
    private static Ultima5SoundCall Sweep(int step, int start, int count, int added) => new("sweep", step, start, count, 1, added);
    private static Ultima5SoundCall Tone(int time, int frequency) => new("tone", time, frequency);
    private static Ultima5SoundCall Slide(int from, int to, int step, int length) => new("slide", from, to, step, length);

    /// <summary>A pitch that widens and narrows again in short sweeps.</summary>
    private static Ultima5SoundCall[] Glide(int length, int added)
    {
        const int lowest = 2000, highest = 25000, change = 50, times = (highest - lowest) / change;
        return [.. Enumerable.Range(0, times).Select(i => Sweep(0, lowest + i * change, length, added)),
            .. Enumerable.Range(0, times).Select(i => Sweep(0, highest - i * change, length, added))];
    }
}
