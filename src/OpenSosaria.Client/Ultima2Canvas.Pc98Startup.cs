namespace OpenSosaria.Client;

internal sealed partial class Ultima2Canvas
{
    internal void Pc98Reveal(int steps) => pc98?.Reveal(canvas, steps);
    internal void Pc98SelectionArrows(int left, int right, int row) => pc98?.SelectionArrows(canvas, left, right, row);
}
