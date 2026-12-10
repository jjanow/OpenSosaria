using System.Buffers.Binary;
using OpenSosaria.Core;
using static OpenSosaria.Data.Ultima1ModuleRules;

namespace OpenSosaria.Data;

/// <summary>Decodes the tables in the player's DOS space executable at import.</summary>
internal static class Ultima1DosSpaceLayout
{
    private const int DataOffset = 0x72d0;
    private const int BerthColumns = 0x0aee;
    private const int BerthRows = 0x0b06;
    private const int ShotRight = 0x01f6;
    private const int ShotBottom = 0x0204;
    private const int ShotLeft = 0x0212;
    private const int ShotTop = 0x0220;
    private const int StarPixels = 0x022e;
    private const int StationPixels = 0x04da;
    private const int PlanetPixels = 0x07fa;
    // Text printed by the countdown (3a4e) and by the three shield-drain deaths (16d3, 31d7, 350a).
    private const int ShieldDrainedText = 0x0c0f;
    private const int CountdownSeparator = 0x0f5a;
    private const int LiftedOffText = 0x0f5d;
    // Pointer tables of the arrow command names (16d3, 1919) and the port names (36ff), indexed from arrow code 1.
    private const int TopViewArrowNames = 0x01c6;
    private const int FrontViewArrowNames = 0x01e6;
    private const int PortNames = 0x0e18;
    private const int ZtatsText = 0x25d3;
    private const int TextEnd = 0x25d9;

    // The other pieces of the command and event lines (docs/re/ultima1/space-flight.md, "Command and event lines").
    private static readonly (Ultima1DosFlightLine Line, int Offset)[] FlightLines =
    [
        (Ultima1DosFlightLine.Unrecognized, 0x0b31), (Ultima1DosFlightLine.View, 0x0b36),
        (Ultima1DosFlightLine.QuestionMark, 0x0b3b), (Ultima1DosFlightLine.ViewDocked, 0x0b3d),
        (Ultima1DosFlightLine.ViewDockedSecond, 0x0b53), (Ultima1DosFlightLine.NotEnoughFuel, 0x0b69),
        (Ultima1DosFlightLine.EnemiesRemain, 0x0b7a), (Ultima1DosFlightLine.EnemiesRemainSecond, 0x0b92),
        (Ultima1DosFlightLine.InformAndSearch, 0x0ba5), (Ultima1DosFlightLine.FireRefused, 0x0bc4),
        (Ultima1DosFlightLine.Speed, 0x0bca), (Ultima1DosFlightLine.NoFuel, 0x0be2),
        (Ultima1DosFlightLine.DriftForever, 0x0bec), (Ultima1DosFlightLine.Crunch, 0x0c07),
        (Ultima1DosFlightLine.Attack, 0x0c26), (Ultima1DosFlightLine.Board, 0x0c2e),
        (Ultima1DosFlightLine.Cast, 0x0c35), (Ultima1DosFlightLine.Drop, 0x0c3b),
        (Ultima1DosFlightLine.Enter, 0x0c41), (Ultima1DosFlightLine.Get, 0x0c48),
        (Ultima1DosFlightLine.Klimb, 0x0c4d), (Ultima1DosFlightLine.Open, 0x0c54),
        (Ultima1DosFlightLine.Quit, 0x0c5a), (Ultima1DosFlightLine.Ready, 0x0c60),
        (Ultima1DosFlightLine.Steal, 0x0c67), (Ultima1DosFlightLine.Transact, 0x0c6e),
        (Ultima1DosFlightLine.Unlock, 0x0c78), (Ultima1DosFlightLine.Exit, 0x0c80),
        (Ultima1DosFlightLine.Pass, 0x0c86), (Ultima1DosFlightLine.Center, 0x0c8b),
        (Ultima1DosFlightLine.HyperJump, 0x0cb0), (Ultima1DosFlightLine.HyperJumpFrontOnly, 0x0cba),
        (Ultima1DosFlightLine.HyperJumpFrontOnlySecond, 0x0cd5), (Ultima1DosFlightLine.HyperJumpUnderway, 0x0ce6),
        (Ultima1DosFlightLine.Lightspeed, 0x0cea), (Ultima1DosFlightLine.HyperJumpCompleted, 0x0cf6),
        (Ultima1DosFlightLine.SpaceAceFirst, 0x0d07), (Ultima1DosFlightLine.SpaceAceSecond, 0x0d1a),
        (Ultima1DosFlightLine.SpaceAceThird, 0x0d26), (Ultima1DosFlightLine.Fire, 0x0d31),
        (Ultima1DosFlightLine.FireNotEnoughFuel, 0x0d37), (Ultima1DosFlightLine.Hit, 0x0d52),
        (Ultima1DosFlightLine.StillSpaceAce, 0x0d59), (Ultima1DosFlightLine.StarMelt, 0x0d75),
        (Ultima1DosFlightLine.Landed, 0x0d93), (Ultima1DosFlightLine.HeatShield, 0x0dac),
        (Ultima1DosFlightLine.HeatShieldSecond, 0x0dc9), (Ultima1DosFlightLine.AlienFires, 0x0de4),
        (Ultima1DosFlightLine.PlayerHit, 0x0df1), (Ultima1DosFlightLine.Docked, 0x0e20),
        (Ultima1DosFlightLine.Vacuum, 0x0e3a), (Ultima1DosFlightLine.VacuumSecond, 0x0e58),
        (Ultima1DosFlightLine.DockingFee, 0x0e73), (Ultima1DosFlightLine.DockingFeeSecond, 0x0e8d),
        (Ultima1DosFlightLine.DockingFeeThird, 0x0ea5), (Ultima1DosFlightLine.ChooseShip, 0x0ebb),
        (Ultima1DosFlightLine.PortUnavailable, 0x0ecd), (Ultima1DosFlightLine.ShipPrefix, 0x0ee9),
        (Ultima1DosFlightLine.ShipSuffix, 0x0efa), (Ultima1DosFlightLine.Noise, 0x0f01),
        (Ultima1DosFlightLine.NoiseOn, 0x0f08), (Ultima1DosFlightLine.NoiseOff, 0x0f0b),
        (Ultima1DosFlightLine.Ztats, ZtatsText)
    ];

    internal static SpaceTables Decode(ReadOnlySpan<byte> loadImage)
    {
        var data = loadImage.Slice(DataOffset, TextEnd).ToArray();

        var berths = new Point[4][];
        for (var port = 0; port < berths.Length; port++)
        {
            berths[port] = new Point[3];
            for (var ship = 0; ship < berths[port].Length; ship++)
            {
                var offset = (port * 3 + ship) * sizeof(short);
                berths[port][ship] = new(ReadWord(BerthColumns + offset), ReadWord(BerthRows + offset));
            }
        }

        var aims = new Ultima1SpaceAimBounds[7];
        for (var stage = 0; stage < aims.Length; stage++)
        {
            var offset = stage * sizeof(short);
            aims[stage] = new(ReadWord(ShotLeft + offset), ReadWord(ShotRight + offset),
                ReadWord(ShotTop + offset), ReadWord(ShotBottom + offset));
        }

        return new(berths, aims,
            ReadShape(PlanetPixels, 21, 18, [0, 1, 1, 2, 3]),
            ReadShape(StarPixels, 19, 18, [0, 3, 2]),
            ReadShape(StationPixels, 20, 20, [0, 3]))
        {
            Text = new(ReadString(LiftedOffText), ReadString(CountdownSeparator), ReadString(ShieldDrainedText))
            {
                Lines = ReadFlightLines()
            }
        };

        Dictionary<Ultima1DosFlightLine, string> ReadFlightLines()
        {
            var lines = FlightLines.ToDictionary(entry => entry.Line, entry => ReadString(entry.Offset));
            for (var arrow = 0; arrow < 4; arrow++)
            {
                var offset = arrow * sizeof(short);
                lines[Ultima1DosFlightLine.CounterClockwise + arrow] = ReadString(ReadWord(TopViewArrowNames + offset));
                lines[Ultima1DosFlightLine.Left + arrow] = ReadString(ReadWord(FrontViewArrowNames + offset));
                lines[Ultima1DosFlightLine.PortLeft + arrow] = ReadString(ReadWord(PortNames + offset));
            }
            return lines;
        }

        string ReadString(int offset)
        {
            var length = data.AsSpan(offset).IndexOf((byte)0);
            if (length < 0)
                throw new InvalidDataException("An Ultima I space string has no terminator.");
            return Ultima1CharacterCreation.NameEncoding.GetString(data.AsSpan(offset, length));
        }

        short ReadWord(int offset) => BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(offset));

        Ultima1SpaceShape ReadShape(int offset, int width, int height, byte[] palette)
        {
            var colors = new byte[width * height];
            for (var i = 0; i < colors.Length; i++)
            {
                var index = ReadWord(offset + i * sizeof(short));
                if (index < 0 || index >= palette.Length)
                    throw new InvalidDataException("Invalid Ultima I space obstacle pixel.");
                colors[i] = palette[index];
            }
            return new(width, height, colors);
        }
    }
}
