namespace OpenSosaria.Core;

/// <summary>Tables of the shared layer.</summary>
public sealed partial class Ultima5Rules
{
    /// <summary>A bit for each of the first 256 tiles that stops a walker (54d4).</summary>
    internal ReadOnlySpan<byte> SolidTiles => Table("solid-tiles");
    /// <summary>How each kind of object moves, by a quarter of its tile (54f4).</summary>
    internal ReadOnlySpan<byte> MovementKinds => Table("movement-kinds");
    /// <summary>The sides a ship may enter coast tiles from: 34 to 37 (5544) and 60 to 6F (5534).</summary>
    internal ReadOnlySpan<byte> CoastSides => Table("coast-sides");
    internal ReadOnlySpan<byte> ShoreSides => Table("shore-sides");
    /// <summary>The steps of each kind of animation, 16 a kind (1b18), and the kind of each creature (1bc8).</summary>
    internal ReadOnlySpan<byte> AnimationSteps => Table("animation-steps");
    internal ReadOnlySpan<byte> AnimationKinds => Table("animation-kinds");
    /// <summary>The phases of both moons on each day, as digits (1ed8).</summary>
    internal ReadOnlySpan<byte> MoonPhases => Table("moon-phases");
    /// <summary>The square of the distance from the middle of the view, for a quarter of it (6aa8).</summary>
    internal ReadOnlySpan<byte> Distances => Table("distances");
    /// <summary>Tiles one cannot see past (6a86) and tiles that give light (6a9a).</summary>
    internal ReadOnlySpan<byte> OpaqueTiles => Table("opaque-tiles");
    internal ReadOnlySpan<byte> LightTiles => Table("light-tiles");
    /// <summary>The light in each ten minutes of dusk and dawn (6a80).</summary>
    internal ReadOnlySpan<byte> TwilightRanges => Table("twilight-ranges");
    /// <summary>The cells of a lighthouse's beam, as steps from the lamp, for 16 directions (1f7e).</summary>
    internal ReadOnlySpan<byte> BeamCells => Table("beam-cells");
    /// <summary>The harpsichord's tune (6a48) and the words its notes take (6a34).</summary>
    internal ReadOnlySpan<byte> TuneNotes => Table("tune-notes");
    internal ushort TunePitch(int note) => Word("tune-pitches", note);
    /// <summary>A bit for each tile that an arrow or a spell can fly over (6a14).</summary>
    internal ReadOnlySpan<byte> FlyOverTiles => Table("fly-over-tiles");
    /// <summary>The kinds of trap (559e).</summary>
    internal ReadOnlySpan<byte> TrapKinds => Table("trap-kinds");
}
