namespace OpenSosaria.Data;

/// <summary>Runs a bounded 16-bit routine in private memory, with caller-supplied interrupt handling.</summary>
internal sealed class RealModeRoutine
{
    private const int Ax = 0, Cx = 1, Dx = 2, Bx = 3, Sp = 4, Bp = 5, Si = 6, Di = 7;
    private const int Es = 0, Cs = 1, Ss = 2, Ds = 3;
    private const ushort ReturnAddress = 0xffff;
    private const int InstructionLimit = 500_000;

    private readonly byte[] memory = new byte[1 << 20];
    private readonly ushort[] words = new ushort[8];
    private readonly ushort[] segments = new ushort[4];
    private ushort ip;
    private bool carry;
    private bool zero;
    private bool sign;
    private bool overflow;

    internal RealModeRoutine(ReadOnlySpan<byte> image, ushort dataSegment)
    {
        image.CopyTo(memory);
        segments[Ds] = segments[Es] = dataSegment;
        segments[Ss] = 0x3000;
        words[Sp] = 0xfffe;
    }

    internal ushort ReadData(int offset) => ReadWord(Address(Ds, offset));

    internal void WriteData(int offset, ushort value) => WriteWord(Address(Ds, offset), value);

    internal void Run(ushort entry, ushort displayRoutine, Func<DateTimeOffset> readLocalClock)
    {
        var initialStack = words[Sp];
        Push(ReturnAddress);
        ip = entry;
        for (var instructions = 0; instructions < InstructionLimit; instructions++)
        {
            if (ip == ReturnAddress && words[Sp] == initialStack)
                return;

            if (ip == displayRoutine)
                ip = Pop();
            else
                Step(readLocalClock);
        }
        throw new InvalidDataException("The real-mode routine did not return within its instruction budget.");
    }

    private void Step(Func<DateTimeOffset> readLocalClock)
    {
        var instruction = ip;
        var opcode = FetchByte();
        if (opcode is >= 0x40 and <= 0x4f)
        {
            Increment(new(opcode & 7, true), opcode < 0x48 ? 1 : -1);
            return;
        }
        if (opcode is >= 0x50 and <= 0x57)
        {
            Push(words[opcode & 7]);
            return;
        }
        if (opcode is >= 0x58 and <= 0x5f)
        {
            words[opcode & 7] = Pop();
            return;
        }
        if (opcode is >= 0xb0 and <= 0xbf)
        {
            var wide = opcode >= 0xb8;
            Write(new(opcode & 7, true), wide ? FetchWord() : FetchByte(), wide);
            return;
        }
        if (opcode is 0x72 or 0x74 or 0x75 or 0x76 or 0x7c or 0x7d or 0x7e or 0x7f)
        {
            var delta = (sbyte)FetchByte();
            var less = sign != overflow;
            if (opcode switch
                {
                    0x72 => carry, 0x74 => zero, 0x75 => !zero, 0x76 => carry || zero,
                    0x7c => less, 0x7d => !less, 0x7e => zero || less, _ => !zero && !less
                })
                Jump(delta);
            return;
        }

        switch (opcode)
        {
            case 0x06: case 0x1e:
                Push(segments[opcode >> 3]);
                break;
            case 0x07: case 0x1f:
                segments[opcode >> 3] = Pop();
                break;
            case 0x02: case 0x03: case 0x2b: case 0x33: case 0x3b:
            {
                var operand = Decode(FetchByte(), out var register);
                var registerFirst = (opcode & 2) != 0;
                var operation = opcode >> 3;
                var wide = (opcode & 1) != 0;
                var destination = registerFirst ? register : operand;
                Apply(operation, destination, Read(registerFirst ? operand : register, wide), wide);
                break;
            }
            case 0x05: case 0x25: case 0x35: case 0x3d:
                Apply(opcode >> 3, new(Ax, true), FetchWord(), true);
                break;
            case 0x81: case 0x82: case 0x83:
            {
                var operand = Decode(FetchByte(), out var extension);
                var value = opcode == 0x81 ? FetchWord() : FetchByte();
                if (opcode == 0x83)
                    value = (sbyte)value;
                Apply(extension.Index, operand, value, opcode != 0x82);
                break;
            }
            case 0x89: case 0x8b:
            {
                var operand = Decode(FetchByte(), out var register);
                if ((opcode & 2) != 0)
                    Write(register, Read(operand, true), true);
                else
                    Write(operand, Read(register, true), true);
                break;
            }
            case 0x99:
                words[Dx] = (short)words[Ax] < 0 ? ushort.MaxValue : (ushort)0;
                break;
            case 0xa1:
                words[Ax] = ReadData(FetchWord());
                break;
            case 0xa3:
                WriteData(FetchWord(), words[Ax]);
                break;
            case 0xc2:
            {
                var arguments = FetchWord();
                ip = Pop();
                words[Sp] = (ushort)(words[Sp] + arguments);
                break;
            }
            case 0xc3:
                ip = Pop();
                break;
            case 0xc6: case 0xc7:
            {
                var operand = Decode(FetchByte(), out var extension);
                if (extension.Index != 0)
                    throw Unsupported();
                Write(operand, opcode == 0xc7 ? FetchWord() : FetchByte(), opcode == 0xc7);
                break;
            }
            case 0xcd:
            {
                if (FetchByte() != 0x21 || words[Ax] >> 8 != 0x2c)
                    throw Unsupported();
                var time = readLocalClock();
                words[Cx] = (ushort)((time.Hour << 8) | time.Minute);
                words[Dx] = (ushort)((time.Second << 8) | (time.Millisecond / 10));
                break;
            }
            case 0xd0: case 0xd1: case 0xd3:
            {
                var operand = Decode(FetchByte(), out var extension);
                var wide = opcode != 0xd0;
                var count = opcode == 0xd3 ? words[Cx] & 31 : 1;
                Shift(operand, extension.Index, count, wide);
                break;
            }
            case 0xe8:
            {
                var delta = (short)FetchWord();
                Push(ip);
                Jump(delta);
                break;
            }
            case 0xe9:
                Jump((short)FetchWord());
                break;
            case 0xeb:
                Jump((sbyte)FetchByte());
                break;
            case 0xf7:
            {
                var operand = Decode(FetchByte(), out var extension);
                var value = (short)Read(operand, true);
                switch (extension.Index)
                {
                    case 0:
                        SetLogicFlags(value & FetchWord(), true);
                        break;
                    case 5:
                        var product = (short)words[Ax] * value;
                        words[Ax] = (ushort)product;
                        words[Dx] = (ushort)(product >> 16);
                        carry = overflow = product != (short)words[Ax];
                        break;
                    case 7:
                        var dividend = ((long)(short)words[Dx] << 16) | words[Ax];
                        if (value == 0 || dividend / value is < short.MinValue or > short.MaxValue)
                            throw new InvalidDataException("Invalid signed division in the real-mode routine.");
                        words[Ax] = (ushort)(dividend / value);
                        words[Dx] = (ushort)(dividend % value);
                        break;
                    default:
                        throw Unsupported();
                }
                break;
            }
            case 0xff:
            {
                var operand = Decode(FetchByte(), out var extension);
                if (extension.Index > 1)
                    throw Unsupported();
                Increment(operand, extension.Index == 0 ? 1 : -1);
                break;
            }
            default:
                throw Unsupported();
        }

        InvalidDataException Unsupported() =>
            new($"Unsupported real-mode instruction {opcode:x2} at {instruction:x4}.");
    }

    private void Apply(int operation, Operand destination, int right, bool wide)
    {
        var left = Read(destination, wide);
        var mask = wide ? 0xffff : 0xff;
        var highBit = (mask + 1) >> 1;
        right &= mask;
        var result = operation switch
        {
            0 => left + right,
            4 => left & right,
            5 or 7 => left - right,
            6 => left ^ right,
            _ => throw new InvalidDataException("Unsupported real-mode arithmetic operation.")
        };
        SetLogicFlags(result, wide);
        if (operation == 0)
        {
            carry = result > mask;
            overflow = ((left ^ result) & (right ^ result) & highBit) != 0;
        }
        else if (operation is 5 or 7)
        {
            carry = left < right;
            overflow = ((left ^ right) & (left ^ result) & highBit) != 0;
        }
        if (operation != 7)
            Write(destination, result, wide);
    }

    private void Increment(Operand operand, int change)
    {
        var savedCarry = carry;
        Apply(0, operand, change, true);
        carry = savedCarry;
    }

    private void SetLogicFlags(int result, bool wide)
    {
        carry = overflow = false;
        zero = (result & (wide ? 0xffff : 0xff)) == 0;
        sign = (result & (wide ? 0x8000 : 0x80)) != 0;
    }

    private void Shift(Operand operand, int operation, int count, bool wide)
    {
        if (count == 0)
            return;
        var value = Read(operand, wide);
        var highBit = wide ? 0x8000 : 0x80;
        switch (operation)
        {
            case 1 when count == 1:
                carry = (value & 1) != 0;
                value = (value >> 1) | (carry ? highBit : 0);
                overflow = ((value ^ (value << 1)) & highBit) != 0;
                break;
            case 4:
                var shifted = (long)value << count;
                SetLogicFlags((int)shifted, wide);
                carry = (shifted & (highBit << 1)) != 0;
                overflow = count == 1 && sign != carry;
                value = (int)shifted;
                break;
            default:
                throw new InvalidDataException("Unsupported real-mode shift operation.");
        }
        Write(operand, value, wide);
    }

    private Operand Decode(int modRm, out Operand register)
    {
        var mode = modRm >> 6;
        var index = modRm & 7;
        register = new((modRm >> 3) & 7, true);
        if (mode == 3)
            return new(index, true);
        if (mode == 0 && index == 6)
            return new(Address(Ds, FetchWord()), false);

        var offset = index switch
        {
            0 => words[Bx] + words[Si], 1 => words[Bx] + words[Di],
            2 => words[Bp] + words[Si], 3 => words[Bp] + words[Di],
            4 => words[Si], 5 => words[Di], 6 => words[Bp], _ => words[Bx]
        };
        offset += mode switch { 1 => (sbyte)FetchByte(), 2 => FetchWord(), _ => 0 };
        return new(Address(index is 2 or 3 or 6 ? Ss : Ds, offset), false);
    }

    private int Read(Operand operand, bool wide) => operand.IsRegister
        ? wide ? words[operand.Index] : (byte)(words[operand.Index & 3] >> (operand.Index >= 4 ? 8 : 0))
        : wide ? ReadWord(operand.Index) : memory[operand.Index];

    private void Write(Operand operand, int value, bool wide)
    {
        if (operand.IsRegister)
        {
            if (wide)
                words[operand.Index] = (ushort)value;
            else if (operand.Index < 4)
                words[operand.Index] = (ushort)((words[operand.Index] & 0xff00) | (byte)value);
            else
                words[operand.Index & 3] = (ushort)((words[operand.Index & 3] & 0xff) | ((byte)value << 8));
        }
        else if (wide)
            WriteWord(operand.Index, (ushort)value);
        else
            memory[operand.Index] = (byte)value;
    }

    private int Address(int segment, int offset) =>
        ((segments[segment] << 4) + (ushort)offset) & (memory.Length - 1);

    private int FetchByte() => memory[Address(Cs, ip++)];

    private int FetchWord() => FetchByte() | (FetchByte() << 8);

    private void Jump(int delta) => ip = (ushort)(ip + delta);

    private ushort ReadWord(int address) =>
        (ushort)(memory[address] | (memory[(address + 1) & (memory.Length - 1)] << 8));

    private void WriteWord(int address, ushort value)
    {
        memory[address] = (byte)value;
        memory[(address + 1) & (memory.Length - 1)] = (byte)(value >> 8);
    }

    private void Push(ushort value)
    {
        words[Sp] -= 2;
        WriteWord(Address(Ss, words[Sp]), value);
    }

    private ushort Pop()
    {
        var value = ReadWord(Address(Ss, words[Sp]));
        words[Sp] += 2;
        return value;
    }

    private readonly record struct Operand(int Index, bool IsRegister);
}
