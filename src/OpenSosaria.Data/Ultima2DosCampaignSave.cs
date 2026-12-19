using System.Text.Json;

namespace OpenSosaria.Data;

internal sealed record Ultima2DosSavedMap(int World, byte[] Cells, Ultima2DosActor[] Actors);

/// <summary>Engine save carrying the original-format Player Disk state and changed Earth surface maps.</summary>
public sealed class Ultima2DosCampaignSave
{
    private const int Version = 1;
    private readonly SaveData data;

    private Ultima2DosCampaignSave(SaveData data)
    {
        this.data = data;
        if (data.Version != Version || data.Player is null || data.Maps is null ||
            data.Maps.Any(map => map is null || map.World < 0 || map.World >= Ultima2DosModule.EarthEraCount ||
                map.Cells is null || map.Cells.Length != 64 * 64 || map.Actors is null || map.Actors.Length != 32 ||
                map.Actors.Any(actor => actor is null ||
                    actor.IsOccupied && (actor.X >= 64 || actor.Y >= 64))) ||
            data.Maps.Select(map => map.World).Distinct().Count() != data.Maps.Length)
            throw new InvalidDataException("Invalid Ultima II campaign save.");
        var player = Player;
        if (player.IsEmpty || player.Planet != 0 || player.Area != 0 ||
            player.World >= Ultima2DosModule.EarthEraCount || player.X >= 64 || player.Y >= 64)
            throw new InvalidDataException("Invalid Ultima II campaign player state.");
    }

    public Ultima2DosSave Player => new(data.Player);

    public static Ultima2DosCampaignSave FromPlayer(Ultima2DosSave player) => FromPlayer(player, []);

    internal static Ultima2DosCampaignSave FromPlayer(Ultima2DosSave player, Ultima2DosSavedMap[] maps)
    {
        using var stream = new MemoryStream();
        player.Write(stream);
        return new(new SaveData(Version, stream.ToArray(), maps));
    }

    public static Ultima2DosCampaignSave Read(Stream stream)
    {
        return new(JsonSerializer.Deserialize<SaveData>(stream) ??
            throw new InvalidDataException("Missing Ultima II campaign save."));
    }

    public void Write(Stream stream) => JsonSerializer.Serialize(stream, data);

    public Ultima2DosStart Open(Ultima2DosModule module)
    {
        var start = new Ultima2DosStartup(module, Player).Play();
        var saved = data.Maps.FirstOrDefault(map => map.World == start.MapId.World);
        if (saved is not null)
            start = start with
            {
                Map = new Ultima2DosMap(64, 64, 1, (byte[])saved.Cells.Clone()),
                Actors = (Ultima2DosActor[])saved.Actors.Clone()
            };
        return start with { SavedMaps = data.Maps };
    }

    private sealed record SaveData(int Version, byte[] Player, Ultima2DosSavedMap[] Maps);
}
