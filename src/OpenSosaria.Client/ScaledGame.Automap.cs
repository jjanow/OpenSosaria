using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>The automap, for games that offer one. Without the option there is none, and nothing here does anything.</summary>
internal abstract partial class ScaledGame
{
    private readonly AutomapBox map = new();
    private Func<Automap>? newAutomap;

    /// <summary>What was seen, or null while the option is off.</summary>
    internal Automap? Automap { get; private set; }

    /// <summary>Has a map if the settings say so.</summary>
    /// <param name="folder">The folder of the saved games, or null to keep the map for the session.</param>
    private protected void OfferAutomap(string game, string? folder)
    {
        newAutomap = () => new(game, folder is null ? null : new AutomapFolder(folder));
        if (ClientSettings.Current.IsOn(game, GameCatalog.Automap))
            SwitchAutomap();
    }

    /// <summary>Switches the option for this session.</summary>
    private protected void SwitchAutomap()
    {
        Automap = Automap is null ? newAutomap!() : null;
        controls.HasMap = Automap is not null;
    }

    /// <summary>The files of an autosave with the map of the same moment, if there is one.</summary>
    internal static Dictionary<string, byte[]> WithMap(Dictionary<string, byte[]> files, byte[]? map)
    {
        if (map is not null)
            files[AutomapFolder.FileName] = map;
        return files;
    }

    /// <summary>Records what the game has just shown. A game whose rules record by themselves has nothing to do here.</summary>
    private protected virtual void Record() { }

    /// <summary>Makes the tiles of the art the game is shown with.</summary>
    private protected virtual AutomapArt CreateMapArt() => throw new NotSupportedException();
    private AutomapArt? mapArt;
    internal AutomapArt MapArt => mapArt ??= CreateMapArt();

    /// <summary>Whether the map is open, or takes this moment's input. The game stands still meanwhile.</summary>
    private bool UpdateMap(double seconds)
    {
        if (Automap is null || !map.Update(this, seconds))
            return false;
        // Notes what is down, so that it does nothing in the game.
        controls.Poll(false, _ => false, (_, _) => { }, _ => { });
        return true;
    }
}
