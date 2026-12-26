using OpenSosaria.Core;
using SkiaSharp;

namespace OpenSosaria.Client;

/// <summary>Our own plan of a dungeon's level, the same in every game, and the mark of the party.</summary>
internal static class AutomapPlan
{
    private static readonly SKColor rock = new(92, 92, 104), floor = new(34, 34, 42), grid = new(52, 52, 62), wood = new(170, 110, 50), metal = new(210, 210, 220),
        gold = new(225, 185, 70), water = new(80, 160, 235), spark = new(225, 90, 210), mark = new(255, 230, 80);

    internal static void Draw(SKCanvas canvas, Automap map, AutomapPosition position, int size)
    {
        using var paint = new SKPaint { IsAntialias = true, StrokeWidth = 2 };
        for (var y = 0; y < position.Place.Height; y++)
            for (var x = 0; x < position.Place.Width; x++)
                if (map[position.Place, x, y] is { } seen)
                {
                    canvas.Save();
                    canvas.Translate(x * size, y * size);
                    canvas.Scale(size / 32f);
                    Cell(canvas, paint, (AutomapCell)seen);
                    canvas.Restore();
                }
        Arrow(canvas, position, size);
    }

    /// <summary>Everything in a cell of 32 by 32.</summary>
    private static void Cell(SKCanvas canvas, SKPaint paint, AutomapCell cell)
    {
        bool Has(AutomapCell part) => (cell & part) != 0;
        if (Has(AutomapCell.Wall))
        {
            Fill(0, 0, 32, 32, rock);
            return;
        }
        if (Has(AutomapCell.Door))
        {
            Fill(0, 0, 32, 32, rock);
            Fill(7, 7, 18, 18, wood);
            Dot(20, 16, 2, SKColors.Black);
        }
        else
        {
            Fill(0, 0, 32, 32, grid);
            Fill(1, 1, 30, 30, floor);
        }
        if (Has(AutomapCell.HoleAbove))
            Ring(16, 16, 13, metal);
        if (Has(AutomapCell.HoleBelow))
            Dot(16, 16, 11, SKColors.Black);
        if (Has(AutomapCell.Field))
            for (var line = 4; line < 32; line += 6)
                Line(3, line, 29, line, spark);
        if (Has(AutomapCell.LadderUp))
            Ladder(up: true, Has(AutomapCell.LadderDown) ? 3 : 10);
        if (Has(AutomapCell.LadderDown))
            Ladder(up: false, Has(AutomapCell.LadderUp) ? 17 : 10);
        if (Has(AutomapCell.Altar))
        {
            Fill(6, 13, 20, 4, metal);
            Fill(11, 17, 10, 9, metal);
        }
        if (Has(AutomapCell.Orb))
            Dot(16, 16, 7, spark);
        if (Has(AutomapCell.Fountain))
        {
            Dot(16, 18, 10, metal);
            Dot(16, 18, 7, water);
            Line(16, 18, 16, 6, water);
        }
        if (Has(AutomapCell.Chest))
        {
            Fill(7, 18, 18, 10, gold);
            Fill(7, 22, 18, 1, SKColors.Black);
            Fill(15, 21, 2, 4, SKColors.Black);
        }
        if (Has(AutomapCell.Coffin))
        {
            Fill(12, 4, 8, 24, wood);
            Line(16, 8, 16, 18, metal);
            Line(13, 11, 19, 11, metal);
        }

        void Ladder(bool up, int left)
        {
            Line(left, 9, left, 29, metal);
            Line(left + 11, 9, left + 11, 29, metal);
            for (var rung = 12; rung < 29; rung += 5)
                Line(left, rung, left + 11, rung, metal);
            // An arrow head tells which way it leads.
            using var head = new SKPath();
            head.AddPoly(up ? [new(left + 0.5f, 8), new(left + 10.5f, 8), new(left + 5.5f, 1)] : [new(left + 0.5f, 1), new(left + 10.5f, 1), new(left + 5.5f, 8)]);
            (paint.Color, paint.IsStroke) = (up ? water : gold, false);
            canvas.DrawPath(head, paint);
        }
        void Fill(float x, float y, float width, float height, SKColor color)
        {
            (paint.Color, paint.IsStroke) = (color, false);
            canvas.DrawRect(x, y, width, height, paint);
        }
        void Dot(float x, float y, float radius, SKColor color)
        {
            (paint.Color, paint.IsStroke) = (color, false);
            canvas.DrawCircle(x, y, radius, paint);
        }
        void Ring(float x, float y, float radius, SKColor color)
        {
            (paint.Color, paint.IsStroke) = (color, true);
            canvas.DrawCircle(x, y, radius, paint);
        }
        void Line(float x, float y, float toX, float toY, SKColor color)
        {
            (paint.Color, paint.IsStroke) = (color, true);
            canvas.DrawLine(x, y, toX, toY, paint);
        }
    }

    /// <summary>The party in a dungeon: an arrow the way it looks, small enough to leave what is in the cell in sight.</summary>
    private static void Arrow(SKCanvas canvas, AutomapPosition position, int size)
    {
        Frame(canvas, position, size);
        if (position.Facing is not { } facing)
            return;
        canvas.Save();
        canvas.Translate((position.X + 0.5f) * size, (position.Y + 0.5f) * size);
        canvas.RotateDegrees(90 * facing);
        canvas.Scale(size / 32f);
        using var arrow = new SKPath();
        arrow.AddPoly([new(0, -11), new(8, 7), new(0, 3), new(-8, 7)]);
        using var paint = new SKPaint { IsAntialias = true, Color = mark };
        canvas.DrawPath(arrow, paint);
        (paint.Color, paint.IsStroke, paint.StrokeWidth) = (SKColors.Black, true, 1.5f);
        canvas.DrawPath(arrow, paint);
        canvas.Restore();
    }

    /// <summary>A frame round the party's cell.</summary>
    internal static void Frame(SKCanvas canvas, AutomapPosition position, int size)
    {
        using var paint = new SKPaint { IsStroke = true, Color = SKColors.Black, StrokeWidth = 5 };
        var cell = new SKRect(position.X * size, position.Y * size, (position.X + 1) * size, (position.Y + 1) * size);
        canvas.DrawRect(cell, paint);
        (paint.Color, paint.StrokeWidth) = (mark, 2);
        canvas.DrawRect(cell, paint);
    }
}
