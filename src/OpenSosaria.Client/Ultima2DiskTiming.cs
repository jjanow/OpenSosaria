namespace OpenSosaria.Client;

/// <summary>Representative transfer intervals measured on an IBM 5150 with PC DOS 1.10.</summary>
internal static class Ultima2DiskTiming
{
    internal static readonly TimeSpan PlayerRead = TimeSpan.FromMilliseconds(600);
    internal static readonly TimeSpan MonsterRead = TimeSpan.FromMilliseconds(620);
    internal static readonly TimeSpan MapRead = TimeSpan.FromMilliseconds(800);
    internal static readonly TimeSpan ActorRead = TimeSpan.FromMilliseconds(538);
    internal static readonly TimeSpan DialogueRead = TimeSpan.FromMilliseconds(800);
    internal static readonly TimeSpan EndingMapRead = TimeSpan.FromMilliseconds(779);
    internal static readonly TimeSpan EarthWrite = TimeSpan.FromMilliseconds(3090);
    internal static readonly TimeSpan PlayerWrite = TimeSpan.FromMilliseconds(1000);
    internal static readonly TimeSpan InitialDragonRead = TimeSpan.FromMilliseconds(972);
    internal static readonly TimeSpan ReturningDragonRead = TimeSpan.FromMilliseconds(1326);
    internal static readonly TimeSpan[] DemoPictureReads =
        [TimeSpan.FromMilliseconds(1274), TimeSpan.FromMilliseconds(1200), TimeSpan.FromMilliseconds(1200),
            TimeSpan.FromMilliseconds(1400), TimeSpan.FromMilliseconds(1600)];
    internal static TimeSpan AreaRead => MapRead + ActorRead;
    internal static TimeSpan PlayRead => PlayerRead + MonsterRead + AreaRead;
}
