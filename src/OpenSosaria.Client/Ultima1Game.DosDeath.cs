using Microsoft.Xna.Framework;
using OpenSosaria.Core;
using OpenSosaria.Data;

namespace OpenSosaria.Client;

/// <summary>The DOS death screen: the outdoor view cleared to black with the imported skull.</summary>
internal sealed partial class Ultima1Game
{
    private bool DrawDosDeath(Ultima1Session session, Rectangle mapBox)
    {
        if (art.Iigs is not null || session.Resurrection is null || art.DeathSkull is not { } skull)
            return false;
        view.DosDeath(skull, mapBox);
        return true;
    }
}
