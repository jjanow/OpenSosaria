using OpenSosaria.Data;

namespace OpenSosaria.Client;

internal sealed partial class Ultima2Canvas
{
    internal void Pc98Text(string text, int column, int row, byte color = Ultima2CommandWindow.White) =>
        pc98?.Text(canvas, text, column, row, color);
    internal void Pc98Arrow(int column, int row) => pc98?.Arrow(canvas, column, row);
    internal void Pc98Cursor(int column, int row, int frame) => pc98?.Cursor(canvas, column, row, frame);
    internal void Pc98BarTitle(bool top, int leftArrow, int rightArrow, string text) =>
        pc98?.BarTitle(canvas, top, leftArrow, rightArrow, text);
    internal void Pc98MapView(Ultima2DosMap map, IEnumerable<(int X, int Y)> occupied) => pc98?.MapView(canvas, map, occupied);
    internal void Pc98DialogueBox(string text) => pc98?.DialogueBox(canvas, text);
    internal void Pc98Space(Ultima2Pc98Starfield stars) => pc98?.Space(canvas, stars);
}
