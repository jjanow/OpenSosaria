namespace OpenSosaria.Importer;

internal sealed class ApplesoftProgram
{
    internal const byte Plus = 0xc8;
    internal const byte Times = 0xca;
    internal const byte GreaterThan = 0xcf;
    internal const byte Equal = 0xd0;
    internal const byte LessThan = 0xd1;
    private const byte DataToken = 0x83;
    private const byte Remark = 0xb2;

    private readonly byte[] bytes;
    private readonly Dictionary<int, ByteRange> lines = [];

    public ApplesoftProgram(byte[] bytes)
    {
        this.bytes = bytes;
        var previousLine = -1;
        for (var offset = 0; offset <= bytes.Length - 2;)
        {
            var link = AkalabethRetailDisk.Word(bytes, offset);
            if (link == 0 && offset == bytes.Length - 3)
                return;

            var next = link - 0x0801;
            if (next < offset + 5 || next > bytes.Length - 3 || bytes[next - 1] != 0)
                break;
            var line = AkalabethRetailDisk.Word(bytes, offset + 2);
            if (line <= previousLine || bytes.AsSpan(offset + 4, next - offset - 5).Contains((byte)0))
                break;
            lines.Add(line, new(offset + 4, next - offset - 5));
            previousLine = line;
            offset = next;
        }

        throw new InvalidDataException("Invalid retail Applesoft line chain.");
    }

    public ReadOnlySpan<byte> Read(ByteRange range) => bytes.AsSpan(range.Offset, range.Length);

    public List<ByteRange> Literals(int number)
    {
        var line = Line(number);
        var body = Read(line);
        var literals = new List<ByteRange>();
        for (var i = 0; i < body.Length && body[i] != Remark; i++)
        {
            if (body[i] != '"')
                continue;
            var close = body[(i + 1)..].IndexOf((byte)'"');
            if (close < 0)
                throw new InvalidDataException($"Unclosed Applesoft string at line {number}.");
            literals.Add(new(line.Offset + i + 1, close));
            i += close + 1;
        }
        return literals;
    }

    public List<ByteRange> Data(int number, int count)
    {
        var line = Line(number);
        var body = Read(line);
        var start = body.IndexOf(DataToken);
        if (start >= 0)
        {
            var fields = Literals(number);
            if (fields.Count == count)
            {
                var cursor = start + 1;
                for (var index = 0; index < fields.Count; index++)
                {
                    var field = fields[index];
                    var quote = field.Offset - line.Offset - 1;
                    if (quote < cursor || body[cursor..quote].Trim((byte)' ').Length != 0)
                        throw new InvalidDataException($"Invalid Applesoft DATA field at line {number}.");
                    cursor = quote + field.Length + 2;
                    while (cursor < body.Length && body[cursor] == ' ')
                        cursor++;
                    if (index < fields.Count - 1 && cursor < body.Length && body[cursor] == ',')
                        cursor++;
                    else if (index < fields.Count - 1 || (cursor < body.Length && body[cursor] != ':'))
                        throw new InvalidDataException($"Invalid Applesoft DATA separator at line {number}.");
                }
                return fields;
            }
        }
        throw new InvalidDataException($"Expected {count} Applesoft DATA fields at line {number}.");
    }

    public (int Value, ByteRange Range) IntegerAfter(int number, ReadOnlySpan<byte> prefix)
    {
        var line = Line(number);
        var body = Read(line);
        var at = body.IndexOf(prefix);
        if (at >= 0)
        {
            var start = at + prefix.Length;
            var end = start;
            var value = 0;
            while (end < body.Length && body[end] is >= (byte)'0' and <= (byte)'9')
                value = checked(value * 10 + body[end++] - '0');
            if (end > start)
                return (value, new(line.Offset + start, end - start));
        }
        throw new InvalidDataException($"Expected an Applesoft integer operand at line {number}.");
    }

    internal IEnumerable<int> LineNumbers => lines.Keys;

    internal ByteRange Line(int number) => lines.TryGetValue(number, out var line)
        ? line
        : throw new InvalidDataException($"Missing Applesoft line {number}.");

    internal readonly record struct ByteRange(int Offset, int Length);
}
