using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Importer.Tests;

public sealed class Ultima1DosSpeakerTests
{
    [Fact]
    public void ConvertsEachRoutineShapeToXtClockIntervals()
    {
        var cues = Ultima1DosSpeaker.Library(TestLibrary(), Ultima1DosSpeakerTiming.IbmXt);

        // Word delays cost 24 clocks per count and byte delays 27.69, rounded half away from zero; each routine ends
        // with the restore interval of the cycle-exact XT model (58 for the sweeps and cue 6, 94 for the pulse pairs).
        Assert.Equal([280, 280, 287], cues[Ultima1DosSpeakerCue.Bump]);
        Assert.Equal([334, 341], cues[Ultima1DosSpeakerCue.Refusal]);
        Assert.Equal([175, 313, 58], cues[Ultima1DosSpeakerCue.Hit]);
        Assert.Equal([175, 58], cues[Ultima1DosSpeakerCue.Attacked]);
        Assert.Equal([175, 58], cues[Ultima1DosSpeakerCue.Step]);
        Assert.Equal([7083, 7185, 7111, 94], cues[Ultima1DosSpeakerCue.Magic]);
        Assert.Equal([96, 72, 58], cues[Ultima1DosSpeakerCue.Fizzle]);
        Assert.Equal([7083, 124, 7111, 94], cues[Ultima1DosSpeakerCue.Swing]);
        Assert.Equal([7056, 7083, 7114], cues[Ultima1DosSpeakerCue.Gunfire]);
        Assert.Equal([341, 479, 58], cues[Ultima1DosSpeakerCue.Frame]);
    }

    [Fact]
    public void ConvertsEachRoutineShapeTo86BoxXtClockIntervals()
    {
        var cues = Ultima1DosSpeaker.Library(TestLibrary(), Ultima1DosSpeakerTiming.IbmXt86Box);

        // Word delays keep the 8086 table's pace; byte delays cost 25.5 clocks per count, rounded half away from zero.
        Assert.Equal([203, 203, 199], cues[Ultima1DosSpeakerCue.Bump]);
        Assert.Equal([223, 219], cues[Ultima1DosSpeakerCue.Refusal]);
        Assert.Equal([165, 293, 29], cues[Ultima1DosSpeakerCue.Hit]);
        Assert.Equal([165, 29], cues[Ultima1DosSpeakerCue.Attacked]);
        Assert.Equal([165, 29], cues[Ultima1DosSpeakerCue.Step]);
        Assert.Equal([6524, 6616, 6549, 43], cues[Ultima1DosSpeakerCue.Magic]);
        Assert.Equal([59, 41, 29], cues[Ultima1DosSpeakerCue.Fizzle]);
        Assert.Equal([6524, 114, 6549, 43], cues[Ultima1DosSpeakerCue.Swing]);
        Assert.Equal([6496, 6521, 6543], cues[Ultima1DosSpeakerCue.Gunfire]);
        Assert.Equal([318, 446, 29], cues[Ultima1DosSpeakerCue.Frame]);
    }

    [Fact]
    public void ConvertsEachRoutineShapeTo8086ClockIntervals()
    {
        var cues = Ultima1DosSpeaker.Library(TestLibrary(), Ultima1DosSpeakerTiming.Intel8086);

        Assert.Equal([203, 203, 199], cues[Ultima1DosSpeakerCue.Bump]);
        Assert.Equal([223, 219], cues[Ultima1DosSpeakerCue.Refusal]);
        Assert.Equal([103, 198, 29], cues[Ultima1DosSpeakerCue.Hit]);
        Assert.Equal([103, 29], cues[Ultima1DosSpeakerCue.Attacked]);
        Assert.Equal([103, 29], cues[Ultima1DosSpeakerCue.Step]);
        Assert.Equal([4849, 4903, 4868, 43], cues[Ultima1DosSpeakerCue.Magic]);
        Assert.Equal([59, 41, 29], cues[Ultima1DosSpeakerCue.Fizzle]);
        Assert.Equal([4849, 58, 4868, 43], cues[Ultima1DosSpeakerCue.Swing]);
        Assert.Equal([4830, 4849, 4864], cues[Ultima1DosSpeakerCue.Gunfire]);
        Assert.Equal([217, 312, 29], cues[Ultima1DosSpeakerCue.Frame]);
    }

    [Theory]
    [InlineData("1.10.0", "xt")]
    [InlineData("1.9.0", "xt")]
    [InlineData("1.8.0", "xt-86box")]
    [InlineData("1.7.0", "xt-86box")]
    [InlineData("1.6.0", "8086")]
    [InlineData("1.5.0", "8086")]
    [InlineData("1.4.0", "8086")]
    [InlineData("1.3.0", null)]
    public void VerifiesEachModuleAgainstTheTimingItWasImportedWith(string version, string? machine)
    {
        var expected = machine switch
        {
            "xt" => Ultima1DosSpeakerTiming.IbmXt,
            "xt-86box" => Ultima1DosSpeakerTiming.IbmXt86Box,
            "8086" => Ultima1DosSpeakerTiming.Intel8086,
            _ => null
        };
        Assert.Same(expected, Ultima1DosImporter.SpeakerTiming(version));
    }

    [Fact]
    public void RequiresTheSameLibraryInEveryProgram()
    {
        var generator = Program(Ultima1DosSpeaker.GeneratorLibrary);
        var surface = Program(Ultima1DosSpeaker.SurfaceLibrary);
        var space = Program(Ultima1DosSpeaker.SpaceLibrary);
        var chamber = Program(Ultima1DosSpeaker.ChamberLibrary);

        var cues = Ultima1DosSpeaker.Decode(generator, surface, space, chamber, Ultima1DosSpeakerTiming.IbmXt);
        Assert.Equal([96, 72, 58], cues[Ultima1DosSpeakerCue.Fizzle]);

        chamber[Ultima1DosSpeaker.ChamberLibrary + 0x71] = 4;
        Assert.Throws<InvalidDataException>(() =>
            Ultima1DosSpeaker.Decode(generator, surface, space, chamber, Ultima1DosSpeakerTiming.IbmXt));
    }

    [Fact]
    public void RejectsOutOfRangeCounts()
    {
        var library = TestLibrary();
        SetWord(library, 0x06, 513);
        Assert.Throws<InvalidDataException>(() => Ultima1DosSpeaker.Library(library, Ultima1DosSpeakerTiming.IbmXt));
    }

    private static byte[] Program(int libraryStart)
    {
        var image = new byte[libraryStart + Ultima1DosSpeaker.LibraryLength];
        TestLibrary().CopyTo(image, libraryStart);
        return image;
    }

    private static byte[] TestLibrary()
    {
        var library = new byte[Ultima1DosSpeaker.LibraryLength];
        SetWord(library, 0x06, 3);
        SetWord(library, 0x0d, 10);
        SetWord(library, 0x1e, 2);
        SetWord(library, 0x25, 2);
        SetWord(library, 0x28, 5);
        (library[0x39], library[0x40], library[0x47]) = (3, 2, 2);
        (library[0x4e], library[0x51]) = (250, 5);
        (library[0x65], library[0x67]) = (1, 1);
        library[0x71] = 3;
        (library[0x86], library[0x88]) = (2, 1);
        (library[0x91], library[0xb2]) = (255, 1);
        library[0xbf] = 3;
        (library[0xd5], library[0xdf]) = (3, 5);
        return library;
    }

    private static void SetWord(byte[] image, int offset, ushort value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(offset), value);
}
