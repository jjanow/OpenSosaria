using OpenSosaria.Core;

namespace OpenSosaria.Importer;

public static partial class Ultima2DosImporter
{
    private const int XenoTable = 0x6E68 - ComLoadOffset;
    private const int YakoTable = 0x6E72 - ComLoadOffset;
    private const int ZaboTable = 0x6E7C - ComLoadOffset;
    private const int PlanetCount = 10;

    private static Ultima2SpaceRules DecodeSpaceRules(byte[] program)
    {
        var coordinates = Enumerable.Range(0, PlanetCount).Select(index =>
            new Ultima2SpaceCoordinates(program[XenoTable + index], program[YakoTable + index], program[ZaboTable + index])).ToArray();
        var planetNames = new[] { 0x6F4E, 0x6F5C, 0x6F6C, 0x6F7A, 0x6F87, 0x6F97, 0x6FA6, 0x6FB5, 0x6FC5, 0x6FD3 }
            .Select(address => ReadProgramText(program, address)).ToArray();
        var board = ReadProgramText(program, 0x2EB2) + ReadProgramText(program, 0x2FED);
        var launch = ReadProgramText(program, 0x3815);
        return new(coordinates, new(StringComparer.Ordinal)
        {
            ["BoardRocket"] = board,
            ["BoardRefused"] = board + ReadProgramText(program, 0x2FFF),
            ["LaunchRefused"] = launch + ReadProgramText(program, 0x382E),
            ["LaunchRocket"] = launch + ReadProgramText(program, 0x3866) + ReadProgramText(program, 0x6C7A),
            ["Exploded"] = ReadProgramText(program, 0x68DE),
            ["HyperWhat"] = ReadProgramText(program, 0x36C5),
            ["NoFuel"] = ReadProgramText(program, 0x6D37),
            ["Xeno"] = ReadProgramText(program, 0x6D5D),
            ["Yako"] = ReadProgramText(program, 0x6D7A),
            ["Zabo"] = ReadProgramText(program, 0x6D8A),
            ["Warp"] = ReadProgramText(program, 0x6D9A) + ReadProgramText(program, 0x6C7A),
            ["OffCourse"] = ReadProgramText(program, 0x6CFE),
            ["Sun"] = ReadProgramText(program, 0x6E9F),
            ["DeepSpace"] = ReadProgramText(program, 0x6EE7),
            ["Orbit"] = ReadProgramText(program, 0x6F0F),
            ["LandingRequested"] = ReadProgramText(program, 0x6FEB),
            ["LandingDenied"] = ReadProgramText(program, 0x700C),
            ["LandingApproach"] = ReadProgramText(program, 0x38C4),
            ["Left"] = ReadProgramText(program, 0x6955),
            ["Right"] = ReadProgramText(program, 0x696D),
            ["Climb"] = ReadProgramText(program, 0x6987),
            ["Dive"] = ReadProgramText(program, 0x69A1)
        }, planetNames);
    }
}
