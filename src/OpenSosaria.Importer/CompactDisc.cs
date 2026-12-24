using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using OpenSosaria.Data;

namespace OpenSosaria.Importer;

/// <summary>A track of a disc.</summary>
/// <param name="Start">The first sector that is played, behind the pause before the track.</param>
/// <param name="Sectors">How many sectors belong to it, without the pause before the next one.</param>
internal sealed record CompactDiscTrack(int Number, bool IsAudio, int Start, int Sectors);

/// <summary>
/// An image of a compact disc: the files of its first track, which must hold data by ISO 9660, and its audio tracks. Reads whole
/// sectors (.img or .bin, with the .ccd or .cue file that lists the tracks) and plain sectors of 2048 bytes (.iso). See
/// docs/re/ultima5/fmtowns-formats.md.
/// </summary>
internal sealed partial class CompactDisc : IDisposable
{
    internal const int RawSector = 2352, DataSector = 2048;
    /// <summary>What an audio track holds: two channels of signed 16-bit samples, the low byte first.</summary>
    internal const int AudioRate = 44_100, AudioChannels = 2;
    private const int SectorsPerSecond = 75, RawDataStart = 16, ModeOffset = 15, LongestSheet = 64 * 1024;
    private const int DescriptorSector = 16, RootRecord = 156, LargestFolder = 1024 * 1024, DeepestFolder = 8, MostEntries = 20_000;
    private static readonly byte[] sync = [0, .. Enumerable.Repeat((byte)0xFF, 10), 0];

    /// <summary>A track as its sheet gives it: a place in a file, and where the pause before it starts there.</summary>
    private sealed record Place(int Number, bool IsAudio, string File, int SectorBytes, int Pause, int Start);

    private readonly Dictionary<string, FileStream> images = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (int Sector, int Length)> files = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(Place Place, int Sectors)> places = [];

    /// <summary>The tracks in their order. An image without a sheet has only the first.</summary>
    internal IReadOnlyList<CompactDiscTrack> Tracks { get; }

    /// <summary>The files by their paths, such as "FOLDER/NAME.EXT".</summary>
    internal IReadOnlyCollection<string> FileNames => files.Keys;

    private CompactDisc(IReadOnlyList<Place> sheet)
    {
        try
        {
            for (var i = 0; i < sheet.Count; i++)
            {
                var place = sheet[i];
                var end = i + 1 < sheet.Count && sheet[i + 1].File == place.File ? sheet[i + 1].Pause : SectorCount(place);
                if (place.Pause < 0 || place.Start < place.Pause || end <= place.Start || end > SectorCount(place))
                    throw new InvalidDataException($"Track {place.Number} of the disc image is outside its file.");
                places.Add((place, end - place.Start));
            }
            if (places.Count == 0 || places[0].Place.IsAudio)
                throw new InvalidDataException("The disc image does not start with a data track.");
            Tracks = [.. places.Select(entry => new CompactDiscTrack(entry.Place.Number, entry.Place.IsAudio, entry.Place.Start, entry.Sectors))];
            ReadFolders();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>
    /// Opens an image by its sheet or by itself. An image, or a .cue sheet, that has a .ccd file of the same name beside it is
    /// read by that, as it says where the tracks lie in the image and a .cue sheet made from it can be wrong about the pauses.
    /// </summary>
    internal static CompactDisc Open(string path)
    {
        path = Path.GetFullPath(path);
        ModulePaths.RejectLink(path);
        var kind = Path.GetExtension(path).ToLowerInvariant();
        if (kind != ".iso" && Beside(path, ".ccd") is { } control)
            return new(ReadControl(control));
        return new(kind switch
        {
            ".cue" => ReadCue(path),
            ".img" or ".bin" when Beside(path, ".cue") is { } cue => ReadCue(cue),
            _ => [new(1, false, path, SectorBytesOf(path), 0, 0)]
        });
    }

    /// <summary>The sheet that an image is opened by, or null for one that is opened by itself.</summary>
    internal static string? SheetOf(string path) => Beside(path, ".ccd") ?? Beside(path, ".cue");

    internal bool Contains(string path) => files.ContainsKey(path);

    /// <summary>Reads a file by its path in the disc. Case does not matter.</summary>
    internal byte[] ReadFile(string path)
    {
        if (!files.TryGetValue(path, out var file))
            throw new InvalidDataException($"The disc has no file '{path}'.");
        return ReadData(file.Sector, file.Length);
    }

    /// <summary>Reads the samples of an audio track, or a part of them.</summary>
    internal byte[] ReadAudio(int track, int firstSector = 0, int? sectors = null)
    {
        var (place, count) = places.Find(entry => entry.Place.Number == track);
        if (place is not { IsAudio: true })
            throw new InvalidDataException($"The disc image has no audio track {track}.");
        var wanted = sectors ?? count - firstSector;
        if (firstSector < 0 || wanted < 0 || firstSector + wanted > count)
            throw new ArgumentOutOfRangeException(nameof(firstSector));
        var samples = new byte[wanted * RawSector];
        var image = Image(place.File);
        image.Position = (long)(place.Start + firstSector) * RawSector;
        image.ReadExactly(samples);
        return samples;
    }

    public void Dispose()
    {
        foreach (var image in images.Values)
            image.Dispose();
    }

    private FileStream Image(string path)
    {
        if (!images.TryGetValue(path, out var image))
        {
            ModulePaths.RejectLink(path);
            images[path] = image = File.OpenRead(path);
        }
        return image;
    }

    private int SectorCount(Place place) => (int)Math.Min(Image(place.File).Length / place.SectorBytes, int.MaxValue);

    // The files

    private byte[] ReadData(int sector, int length)
    {
        var (place, count) = places[0];
        if (sector < 0 || length < 0 || sector + (length + (long)DataSector - 1) / DataSector > count)
            throw new InvalidDataException("A file of the disc is outside its data track.");
        var content = new byte[length];
        var image = Image(place.File);
        var raw = new byte[RawDataStart];
        for (var at = 0; at < length; at += DataSector, sector++)
        {
            image.Position = (long)(place.Start + sector) * place.SectorBytes;
            if (place.SectorBytes == RawSector)
            {
                image.ReadExactly(raw);
                if (!raw.AsSpan().StartsWith(sync) || raw[ModeOffset] != 1)
                    throw new InvalidDataException($"Sector {sector} of the disc image holds no data of mode 1.");
            }
            image.ReadExactly(content.AsSpan(at, Math.Min(DataSector, length - at)));
        }
        return content;
    }

    private void ReadFolders()
    {
        const int identifierOffset = 1;
        var descriptor = ReadData(DescriptorSector, DataSector);
        if (descriptor[0] != 1 || !descriptor.AsSpan(identifierOffset).StartsWith("CD001"u8))
            throw new InvalidDataException("The disc image has no ISO 9660 file system.");
        ReadFolder(descriptor.AsSpan(RootRecord), "", 0);
    }

    private int folders;

    private void ReadFolder(ReadOnlySpan<byte> record, string folder, int depth)
    {
        const int sectorOffset = 2, lengthOffset = 10, flagsOffset = 25, nameLengthOffset = 32, nameOffset = 33, folderFlag = 2;
        var length = BinaryPrimitives.ReadInt32LittleEndian(record[lengthOffset..]);
        // A damaged disc may have a folder that lies in itself.
        if (length is < 0 or > LargestFolder || depth > DeepestFolder || ++folders > MostEntries)
            throw new InvalidDataException("The disc has an invalid folder.");
        var content = ReadData(BinaryPrimitives.ReadInt32LittleEndian(record[sectorOffset..]), length);
        for (var at = 0; at < content.Length;)
        {
            var size = content[at];
            if (size == 0)
            {
                // A record does not cross into the next sector.
                at = (at / DataSector + 1) * DataSector;
                continue;
            }
            if (at + size > content.Length || size <= nameOffset || nameOffset + content[at + nameLengthOffset] > size)
                throw new InvalidDataException("The disc has an invalid folder.");
            var entry = content.AsSpan(at, size);
            at += size;
            var bytes = entry.Slice(nameOffset, entry[nameLengthOffset]);
            // The folder itself and the one it lies in.
            if (bytes is [0] or [1])
                continue;
            var name = folder + Encoding.Latin1.GetString(bytes).Split(';')[0].TrimEnd('.');
            if ((entry[flagsOffset] & folderFlag) != 0)
                ReadFolder(entry, name + "/", depth + 1);
            else if (!files.TryAdd(name, (BinaryPrimitives.ReadInt32LittleEndian(entry[sectorOffset..]),
                BinaryPrimitives.ReadInt32LittleEndian(entry[lengthOffset..]))) || files.Count > MostEntries)
                throw new InvalidDataException("The disc has an invalid folder.");
        }
    }

    // The sheets

    private static string? Beside(string path, string extension)
    {
        // The names may differ in case.
        var wanted = Path.GetFileNameWithoutExtension(path) + extension;
        return Path.GetDirectoryName(path) is { } folder && Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder).Order(StringComparer.Ordinal)
                .FirstOrDefault(file => Path.GetFileName(file).Equals(wanted, StringComparison.OrdinalIgnoreCase))
            : null;
    }

    private static int SectorBytesOf(string path)
    {
        using var image = File.OpenRead(path);
        var start = new byte[sync.Length];
        return image.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) == start.Length && start.AsSpan().SequenceEqual(sync)
            ? RawSector : DataSector;
    }

    private static string[] ReadSheet(string path)
    {
        ModulePaths.RejectLink(path);
        if (new FileInfo(path).Length > LongestSheet)
            throw new InvalidDataException($"'{Path.GetFileName(path)}' is too long for a list of tracks.");
        return [.. File.ReadAllLines(path, Encoding.Latin1).Select(line => line.Trim())];
    }

    /// <summary>CloneCD's control file. Its places count the sectors of the image, which holds the pauses too.</summary>
    private static List<Place> ReadControl(string path)
    {
        var image = Beside(path, ".img") ?? throw new InvalidDataException($"No .img file beside '{Path.GetFileName(path)}'.");
        var tracks = new List<Place>();
        foreach (var line in ReadSheet(path))
            if (ControlTrack().Match(line) is { Success: true } track)
                tracks.Add(new(Number(track.Groups[1]), true, image, RawSector, -1, -1));
            else if (line.StartsWith('['))
                continue;
            else if (tracks.Count > 0 && ControlField().Match(line) is { Success: true } field)
            {
                var value = Number(field.Groups[2]);
                tracks[^1] = field.Groups[1].Value.ToUpperInvariant() switch
                {
                    "MODE" => tracks[^1] with { IsAudio = value == 0 },
                    "INDEX 0" => tracks[^1] with { Pause = value },
                    _ => tracks[^1] with { Start = value }
                };
            }
        return [.. tracks.Select(track => track with { Pause = track.Pause < 0 ? track.Start : track.Pause })];
    }

    /// <summary>A cue sheet. A PREGAP is a pause that the image does not hold, so it moves nothing here.</summary>
    private static List<Place> ReadCue(string path)
    {
        var tracks = new List<Place>();
        string? image = null;
        foreach (var line in ReadSheet(path))
            if (CueFile().Match(line) is { Success: true } file)
            {
                if (!file.Groups[3].Value.Equals("BINARY", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The cue sheet names a file that is not a plain image.");
                // Only a file beside the sheet.
                var name = file.Groups[1].Success ? file.Groups[1].Value : file.Groups[2].Value;
                name = name[(name.LastIndexOfAny(['/', '\\']) + 1)..];
                image = Path.Combine(Path.GetDirectoryName(path)!, name);
                if (!File.Exists(image))
                    throw new InvalidDataException($"No '{name}' beside the cue sheet.");
            }
            else if (CueTrack().Match(line) is { Success: true } track)
            {
                var (isAudio, bytes) = track.Groups[2].Value.ToUpperInvariant() switch
                {
                    "AUDIO" => (true, RawSector),
                    "MODE1/2352" => (false, RawSector),
                    "MODE1/2048" => (false, DataSector),
                    var other => throw new InvalidDataException($"The cue sheet has a track of the kind {other}, which is not supported.")
                };
                tracks.Add(new(Number(track.Groups[1]), isAudio, image ?? throw new InvalidDataException("The cue sheet names no file."), bytes, -1, -1));
            }
            else if (tracks.Count > 0 && CueIndex().Match(line) is { Success: true } index)
            {
                var place = (Number(index.Groups[2]) * 60 + Number(index.Groups[3])) * SectorsPerSecond + Number(index.Groups[4]);
                tracks[^1] = Number(index.Groups[1]) switch
                {
                    0 => tracks[^1] with { Pause = place },
                    1 => tracks[^1] with { Start = place },
                    _ => tracks[^1]
                };
            }
        return [.. tracks.Select(track => track with { Pause = track.Pause < 0 ? track.Start : track.Pause })];
    }

    private static int Number(Group digits) => int.Parse(digits.ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^\[TRACK (\d{1,2})\]$", RegexOptions.IgnoreCase)]
    private static partial Regex ControlTrack();
    [GeneratedRegex(@"^(MODE|INDEX 0|INDEX 1)=(\d{1,7})$", RegexOptions.IgnoreCase)]
    private static partial Regex ControlField();
    [GeneratedRegex("""^FILE\s+(?:"([^"]+)"|(\S+))\s+(\S+)$""", RegexOptions.IgnoreCase)]
    private static partial Regex CueFile();
    [GeneratedRegex(@"^TRACK\s+(\d{1,2})\s+(\S+)$", RegexOptions.IgnoreCase)]
    private static partial Regex CueTrack();
    [GeneratedRegex(@"^INDEX\s+(\d{1,2})\s+(\d{1,2}):(\d{1,2}):(\d{1,2})$", RegexOptions.IgnoreCase)]
    private static partial Regex CueIndex();
}
