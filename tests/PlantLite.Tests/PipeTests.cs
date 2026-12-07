using PlantLite.Core.Geometry;
using PlantLite.Core.IO;
using PlantLite.Core.Model;

namespace PlantLite.Tests;

public class PipeTests
{
    private static Pipe LoadPipe(string waypointsJson)
    {
        var site = PlantLoader.Load(TestPlants.TwoTanks(
            $$"""{ "name": "P1", "bore": 100, "from": "A/N1", "to": "B/N1", "waypoints": {{waypointsJson}} }"""));
        return site.Pipes.Single();
    }

    [Fact]
    public void StraightPipeHasNoBends()
    {
        var pipe = LoadPipe("[]");

        Assert.Single(pipe.Segments);
        Assert.Empty(pipe.Bends);
        Assert.Equal(4000, pipe.CentrelineLength, precision: 9);
    }

    [Fact]
    public void LoopOverAnObstacleHasFourNinetyDegreeBends()
    {
        // Out, up, across, down, and out again: an elbow at each corner.
        var pipe = LoadPipe("[[2000,500,500],[2000,500,1500],[4000,500,1500],[4000,500,500]]");

        Assert.Equal(4, pipe.Bends.Count);
        Assert.All(pipe.Bends, b => Assert.Equal(90, b.AngleDegrees, precision: 9));
        Assert.Equal(1000 + 1000 + 2000 + 1000 + 1000, pipe.CentrelineLength, precision: 9);
    }

    [Fact]
    public void CollinearWaypointIsNotABend()
    {
        var pipe = LoadPipe("[[3000,500,500]]");

        Assert.Equal(2, pipe.Segments.Count);
        Assert.Empty(pipe.Bends);
    }

    [Fact]
    public void RepeatedWaypointsAreMerged()
    {
        var pipe = LoadPipe("[[1000,500,500],[2500,500,500],[2500,500,500]]");

        Assert.Equal([new Vec3(1000, 500, 500), new Vec3(2500, 500, 500), new Vec3(5000, 500, 500)], pipe.Path);
    }

    [Fact]
    public void FortyFiveDegreeOffsetIsMeasured()
    {
        var pipe = LoadPipe("[[2000,500,500],[3000,1500,500],[4000,1500,500],[4000,500,500]]");

        Assert.Equal([45.0, 45.0, 90.0, 90.0], pipe.Bends.Select(b => Math.Round(b.AngleDegrees, 6)));
    }

    [Fact]
    public void OutsideDiameterComesFromTheSizeTable()
    {
        Assert.Equal(114.3, LoadPipe("[]").OutsideDiameter);
        Assert.Throws<ArgumentOutOfRangeException>(() => PipeSizes.OutsideDiameter(90));
    }
}
