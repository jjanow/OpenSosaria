using OpenSosaria.Core;

namespace OpenSosaria.Client;

/// <summary>Which song goes with what happens in the game. See docs/re/ultima3/amiga-audio.md.</summary>
internal sealed class Ultima3AmigaSongs
{
    internal const int Sosaria = 1, Town = 2, Castle = 3, Dungeon = 4, Combat = 5, Shop = 6, ExodusCastle = 7, Audience = 8,
        Plan = 10, Ambrosia = 11;
    /// <summary>The column of Sosaria where Exodus's castle stands.</summary>
    private const int ExodusColumn = 10;
    private bool shopping, audience;
    private (int Song, int Next)? last;

    internal void Notice(Ultima3Occasion occasion)
    {
        switch (occasion)
        {
            case Ultima3Occasion.ShopEntered: shopping = true; break;
            case Ultima3Occasion.ShopLeft: shopping = false; break;
            case Ultima3Occasion.AudienceBegun: audience = true; break;
        }
    }

    /// <summary>A song to ask for and the one after it, or null when the music goes on as it is.</summary>
    internal (int Song, int Next)? Next(Ultima3Journey journey)
    {
        // The session is ahead of what the player sees and hears.
        if (!journey.CaughtUp)
            return null;
        var place = PlaceSong(journey.Session);
        if (audience)
        {
            // It plays once and is not asked for again. The place's song follows of its own accord.
            audience = false;
            last = (place, place);
            return (Audience, place);
        }
        var wish = journey.PlanShown || journey.PictureShown ? (Plan, place) : shopping ? (Shop, Shop) : (place, place);
        if (wish == last)
            return null;
        last = wish;
        return wish;
    }

    private static int PlaceSong(Ultima3Session session) => session.Place switch
    {
        Ultima3Place.Towne => Town,
        Ultima3Place.Castle => session.Party.SosariaX == ExodusColumn ? ExodusCastle : Castle,
        Ultima3Place.Dungeon => Dungeon,
        Ultima3Place.Combat => Combat,
        Ultima3Place.Ambrosia => Ambrosia,
        Ultima3Place.Shrine => Plan,
        _ => Sosaria
    };
}
