using System.Globalization;
using System.Text;
using static OpenSosaria.Importer.ApplesoftProgram;

namespace OpenSosaria.Importer;

// Evaluates the numeric operands of a drawing. No I/O, control flow, or game commands.
internal sealed class ApplesoftDrawingOperands(ApplesoftProgram program)
{
    private const byte Int = 0xd3;
    private const byte Atn = 0xe1;
    private const byte Minus = 0xc9;
    private const byte Divide = 0xcb;
    private const byte Then = 0xc4;
    private const byte PlotToken = 0x93;
    private const byte To = 0xc1;
    private readonly Dictionary<(string Name, int Row, int Column), double> values = [];

    internal void Set(string name, double value, int row = 0, int column = 0) => values[(name, row, column)] = value;

    internal void Read(int number, Apple2WhitePlotter? plotter = null, bool testEquality = false)
    {
        var body = program.Read(program.Line(number));
        foreach (var range in body.Split((byte)':'))
        {
            var statement = body[range].Trim((byte)' ');
            if (statement.IsEmpty)
                continue;

            var then = statement.IndexOf(Then);
            if (then >= 0)
            {
                if (testEquality)
                {
                    var condition = statement[1..then];
                    var left = Expression(ref condition);
                    Require(ref condition, Equal);
                    var right = Expression(ref condition);
                    End(condition);
                    if (left != right)
                        continue;
                }
                statement = statement[(then + 1)..].TrimStart((byte)' ');
            }

            if (statement.IsEmpty)
                continue;
            if (statement[0] == PlotToken && plotter is not null)
                Plot(statement[1..], plotter);
            else if (IsLetter(statement[0]))
            {
                var target = Variable(ref statement);
                Require(ref statement, Equal);
                var value = Expression(ref statement);
                End(statement);
                values[target] = target.Name.EndsWith('%') ? Math.Truncate(value) : value;
            }
        }
    }

    private void Plot(ReadOnlySpan<byte> source, Apple2WhitePlotter plotter)
    {
        source = source.TrimStart((byte)' ');
        if (source[0] != To)
        {
            var (x, y) = Point(ref source);
            plotter.Plot(x, y);
        }
        while (!source.IsEmpty)
        {
            Require(ref source, To);
            var (x, y) = Point(ref source);
            plotter.LineTo(x, y);
        }
    }

    private (int X, int Y) Point(ref ReadOnlySpan<byte> source)
    {
        var x = (int)Expression(ref source);
        Require(ref source, (byte)',');
        return (x, (int)Expression(ref source));
    }

    private double Expression(ref ReadOnlySpan<byte> source, int minimumPrecedence = 1)
    {
        source = source.TrimStart((byte)' ');
        var first = source[0];
        double result;
        if (first == Minus)
        {
            source = source[1..];
            result = -Expression(ref source, 3);
        }
        else if (first is (byte)'(' or Int or Atn)
        {
            if (first != '(')
                source = source[1..];
            Require(ref source, (byte)'(');
            result = Expression(ref source);
            Require(ref source, (byte)')');
            result = first switch { Int => Math.Floor(result), Atn => Math.Atan(result), _ => result };
        }
        else if (IsLetter(first))
        {
            var key = Variable(ref source);
            if (!values.TryGetValue(key, out result))
                throw new InvalidDataException($"Missing Applesoft drawing operand '{key.Name}'.");
        }
        else
        {
            var length = 0;
            while (length < source.Length && source[length] is (>= (byte)'0' and <= (byte)'9') or (byte)'.')
                length++;
            if (!double.TryParse(Encoding.ASCII.GetString(source[..length]), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out result))
                throw new InvalidDataException("Invalid Applesoft drawing number.");
            source = source[length..];
        }

        source = source.TrimStart((byte)' ');
        while (!source.IsEmpty && Precedence(source[0]) >= minimumPrecedence)
        {
            var operation = source[0];
            source = source[1..];
            var right = Expression(ref source, Precedence(operation) + 1);
            result = operation switch
            {
                Plus => result + right,
                Minus => result - right,
                Times => result * right,
                _ => result / right
            };
        }
        return result;
    }

    private (string Name, int Row, int Column) Variable(ref ReadOnlySpan<byte> source)
    {
        var length = 0;
        while (length < source.Length && (IsLetter(source[length]) || source[length] is >= (byte)'0' and <= (byte)'9'))
            length++;
        var name = Encoding.ASCII.GetString(source[..Math.Min(length, 2)]);
        source = source[length..].TrimStart((byte)' ');
        if (!source.IsEmpty && source[0] == '%')
        {
            name += '%';
            source = source[1..].TrimStart((byte)' ');
        }
        if (source.IsEmpty || source[0] != '(')
            return (name, 0, 0);

        source = source[1..];
        var row = (int)Expression(ref source);
        var column = 0;
        if (!source.IsEmpty && source[0] == ',')
        {
            source = source[1..];
            column = (int)Expression(ref source);
        }
        Require(ref source, (byte)')');
        return (name, row, column);
    }

    private static int Precedence(byte token) => token switch
    {
        Plus or Minus => 1,
        Times or Divide => 2,
        _ => 0
    };

    private static bool IsLetter(byte value) => value is >= (byte)'A' and <= (byte)'Z';

    private static void Require(ref ReadOnlySpan<byte> source, byte token)
    {
        source = source.TrimStart((byte)' ');
        if (source.IsEmpty || source[0] != token)
            throw new InvalidDataException($"Expected Applesoft drawing token 0x{token:x2}.");
        source = source[1..];
    }

    private static void End(ReadOnlySpan<byte> source)
    {
        if (!source.Trim((byte)' ').IsEmpty)
            throw new InvalidDataException("Unexpected Applesoft drawing operand.");
    }
}
