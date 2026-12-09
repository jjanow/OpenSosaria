using OpenSosaria.Core;
using static OpenSosaria.Core.Ultima1DungeonFloor;

namespace OpenSosaria.Data.Tests;

public class Ultima1IigsDungeonTests
{
    [Theory]
    [InlineData(Ultima1DungeonFloor.Open, NoFixture, Ultima1IigsDungeon.Open)]
    [InlineData(Ultima1DungeonFloor.Wall, NoFixture, Ultima1IigsDungeon.Wall)]
    [InlineData(ConcealedDoor, NoFixture, Ultima1IigsDungeon.SecretDoor)]
    [InlineData(Doorway, NoFixture, Ultima1IigsDungeon.Door)]
    [InlineData(DownLadder, NoFixture, Ultima1IigsDungeon.LadderDown)]
    [InlineData(UpLadder, NoFixture, Ultima1IigsDungeon.LadderUp)]
    [InlineData(Ultima1DungeonFloor.ForceField, NoFixture, Ultima1IigsDungeon.ForceField)]
    [InlineData(Ultima1DungeonFloor.Open, Ultima1DungeonFloor.Chest, Ultima1IigsDungeon.Chest)]
    [InlineData(Ultima1DungeonFloor.Open, Ultima1DungeonFloor.Coffin, Ultima1IigsDungeon.Coffin)]
    public void DosCellsBindToVitesseCellCodes(ushort geometry, ushort fixture, int code)
    {
        Assert.Equal(code, Ultima1IigsDungeon.CellCode(new(geometry, NoCreature, fixture, 0)));
    }

    [Fact]
    public void WallFacesHalveTheirDistanceToTheCentreAtEachStep()
    {
        int[] left = [0, 64, 96, 112, 120, 124, 126, 127, 127, 127, 127];
        int[] top = [0, 32, 48, 56, 60, 62, 63, 63, 63, 63, 63];
        for (var d = 0; d < left.Length; d++)
        {
            Assert.Equal(left[d], Ultima1IigsDungeon.WallLeft(d));
            Assert.Equal(255 - left[d], Ultima1IigsDungeon.WallRight(d));
            Assert.Equal(top[d], Ultima1IigsDungeon.WallTop(d));
            Assert.Equal(127 - top[d], Ultima1IigsDungeon.WallBottom(d));
        }
        Assert.Equal([16, 8, 4, 2, 1, 0, 0], Enumerable.Range(0, 7).Select(Ultima1IigsDungeon.Step));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(5, 4)]
    [InlineData(9, 4)]
    public void CreaturesUseTheNextLargerPictureAndContainersTheirOwnDistance(int distance, int creatureSize)
    {
        Assert.Equal(creatureSize, Ultima1IigsDungeon.CreatureSize(distance));
        Assert.Equal(Math.Min(distance, 4), Ultima1IigsDungeon.ContainerSize(distance));
    }
}
