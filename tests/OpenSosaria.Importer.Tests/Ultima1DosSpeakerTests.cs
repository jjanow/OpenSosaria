using System.Buffers.Binary;
using OpenSosaria.Data;

namespace OpenSosaria.Importer.Tests;

public sealed class Ultima1DosSpeakerTests
{
    [Fact]
    public void ConvertsEachRoutineShapeToClockIntervals()
    {
        var cues = Ultima1DosSpeaker.Library(TestLibrary());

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

    [Fact]
    public void RequiresTheSameLibraryInEveryProgram()
    {
        var generator = Program(Ultima1DosSpeaker.GeneratorLibrary);
        var surface = Program(Ultima1DosSpeaker.SurfaceLibrary);
        var space = Program(Ultima1DosSpeaker.SpaceLibrary);
        var chamber = Program(Ultima1DosSpeaker.ChamberLibrary);

        var cues = Ultima1DosSpeaker.Decode(generator, surface, space, chamber);
        Assert.Equal([59, 41, 29], cues[Ultima1DosSpeakerCue.Fizzle]);

        chamber[Ultima1DosSpeaker.ChamberLibrary + 0x71] = 4;
        Assert.Throws<InvalidDataException>(() => Ultima1DosSpeaker.Decode(generator, surface, space, chamber));
    }

    [Fact]
    public void RejectsOutOfRangeCounts()
    {
        var library = TestLibrary();
        SetWord(library, 0x06, 513);
        Assert.Throws<InvalidDataException>(() => Ultima1DosSpeaker.Library(library));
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
