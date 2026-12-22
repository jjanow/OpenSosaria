namespace OpenSosaria.Core;

/// <summary>
/// The view shows a map from above, four points to a cell: a towne or Britannia's 32 by 32 cells around the party. It
/// stays until the next key. <paramref name="Marker"/> is the party's cell, which blinks, or null for the telescope.
/// </summary>
public sealed record Ultima4PeerEvent(byte[] Cells, (int X, int Y)? Marker) : Ultima4Event;
