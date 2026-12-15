using OpenSosaria.Data;
using static OpenSosaria.Data.Ultima2DosMonsterArt;

namespace OpenSosaria.Importer;

internal static class Ultima2DosEncoding
{
    internal const int ActorSlots = 32;
    internal const int ActorBytes = ActorSlots * 8;
    internal const int DialogueBytes = 256;
    internal const int MapBytes = 4096;
    internal const int PictureBankBytes = 8192;
    internal const int PictureBankUsed = Ultima2DosModule.PictureWidth * Ultima2DosModule.PictureHeight / 8;
    internal const int PictureBankGap = PictureBankBytes - PictureBankUsed;

    internal static Ultima2DosMap DecodeMap(Ultima2DosMapId id, byte[] payload) =>
        id.IsInterior ? new(16, 16, 16, payload) : new(64, 64, 1, payload);

    internal static Ultima2DosActor[] DecodeActors(ReadOnlySpan<byte> payload)
    {
        var slots = new Ultima2DosActor[ActorSlots];
        for (var slot = 0; slot < slots.Length; slot++)
        {
            slots[slot] = new(payload[slot], payload[ActorSlots + slot], payload[2 * ActorSlots + slot],
                payload[3 * ActorSlots + slot], payload[4 * ActorSlots + slot], payload[5 * ActorSlots + slot],
                payload[6 * ActorSlots + slot], payload[7 * ActorSlots + slot]);
        }
        return slots;
    }

    internal static void EncodeActors(IReadOnlyList<Ultima2DosActor> slots, Span<byte> destination)
    {
        for (var slot = 0; slot < slots.Count; slot++)
        {
            var actor = slots[slot];
            destination[slot] = actor.X;
            destination[ActorSlots + slot] = actor.Y;
            destination[2 * ActorSlots + slot] = actor.HitPoints;
            destination[3 * ActorSlots + slot] = actor.TileOrMonster;
            destination[4 * ActorSlots + slot] = actor.GroundOrFloor;
            destination[5 * ActorSlots + slot] = actor.Selector;
            destination[6 * ActorSlots + slot] = actor.DeltaOrCandidateX;
            destination[7 * ActorSlots + slot] = actor.DeltaOrCandidateY;
        }
    }

    internal static Ultima2DosDialogue DecodeDialogue(ReadOnlySpan<byte> payload)
    {
        if (payload[0] != 0)
            throw new InvalidDataException("The DOS dialogue table must start with a zero delimiter.");
        var remaining = payload[1..];
        var entries = new List<byte[]>();
        for (var end = remaining.IndexOf((byte)0); end >= 0; end = remaining.IndexOf((byte)0))
        {
            entries.Add(remaining[..end].ToArray());
            remaining = remaining[(end + 1)..];
        }
        return new(entries.ToArray(), remaining.ToArray());
    }

    internal static void EncodeDialogue(Ultima2DosDialogue dialogue, Span<byte> destination)
    {
        destination[0] = 0;
        var offset = 1;
        foreach (var entry in dialogue.Entries)
        {
            if (entry is null || entry.Length >= destination.Length - offset || entry.Contains((byte)0))
                throw new InvalidDataException("Invalid DOS dialogue entry.");
            entry.CopyTo(destination[offset..]);
            offset += entry.Length;
            destination[offset++] = 0;
        }

        if (dialogue.UnterminatedTail.Length != destination.Length - offset ||
            dialogue.UnterminatedTail.Contains((byte)0))
            throw new InvalidDataException("Invalid DOS dialogue tail.");
        dialogue.UnterminatedTail.CopyTo(destination[offset..]);
    }

    internal static MonsterGraphics DecodeMonsters(ReadOnlySpan<byte> payload)
    {
        var shared = new MonsterShape[Distances.Length - 1];
        for (var i = 0; i < shared.Length; i++)
            shared[i] = DecodeShape(payload[Distances[i]..Distances[i + 1]]);
        var near = new MonsterShape[PageCount - 1];
        for (var i = 0; i < near.Length; i++)
            near[i] = DecodeShape(payload[((i + 1) * PageSize)..((i + 2) * PageSize)]);
        return new(payload[..Distances[0]].ToArray(), shared, near);
    }

    private static MonsterShape DecodeShape(ReadOnlySpan<byte> segment)
    {
        var points = new List<Ultima2DosMonsterPoint>();
        for (var offset = 0; offset < segment.Length; offset += 2)
        {
            if (segment[offset] == 0)
                return new(points.ToArray(), segment[(offset + 1)..].ToArray());
            points.Add(new(segment[offset], (byte)(segment[offset + 1] & 0x1F), (byte)(segment[offset + 1] >> 5)));
        }
        throw new InvalidDataException("Unterminated DOS monster point list.");
    }

    internal static void EncodeMonsters(MonsterGraphics graphics, Span<byte> destination)
    {
        graphics.Prefix.CopyTo(destination);
        for (var i = 0; i < graphics.Shared.Length; i++)
            EncodeShape(graphics.Shared[i], destination[Distances[i]..Distances[i + 1]]);
        for (var i = 0; i < graphics.Near.Length; i++)
            EncodeShape(graphics.Near[i], destination[((i + 1) * PageSize)..((i + 2) * PageSize)]);
    }

    private static void EncodeShape(MonsterShape shape, Span<byte> range)
    {
        var offset = 0;
        foreach (var point in shape.Points)
        {
            range[offset++] = point.X;
            range[offset++] = (byte)(point.Y | point.ColorPattern << 5);
        }
        range[offset++] = 0;
        shape.Gap.CopyTo(range[offset..]);
    }
}
