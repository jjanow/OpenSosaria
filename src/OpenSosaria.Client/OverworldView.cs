using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal static class OverworldView
{
    internal static void Compose(Apple2OverworldArt art, ReadOnlySpan<AkalabethOverworldTile> tiles, Span<byte> rows)
    {
        art.Player.CopyTo(rows);
        for (var position = 0; position < tiles.Length; position++)
        {
            var tile = tiles[position];
            if (tile == AkalabethOverworldTile.OpenGround)
                continue;
            var mask = art.Terrain(position, (int)tile);
            for (var index = 0; index < mask.Length; index++)
                rows[index] |= mask[index];
        }
    }
}
