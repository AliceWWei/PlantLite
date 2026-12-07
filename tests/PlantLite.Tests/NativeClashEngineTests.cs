using PlantLite.Core.Clash;
using PlantLite.Native;

namespace PlantLite.Tests;

/// <summary>End-to-end tests through P/Invoke into plantcore.dll.</summary>
public class NativeClashEngineTests
{
    private readonly NativeClashEngine _engine = new();

    [Fact]
    public void ReportsTheNativeVersion() => Assert.Equal("0.1.0", NativeClashEngine.NativeVersion);

    [Fact]
    public void SamplePlantHasExactlyOneHardClash()
    {
        var results = ClashChecker.Run(TestPlants.LoadSample(), _engine, clearanceMm: 0);

        var clash = Assert.Single(results);
        Assert.Equal(("P-1003", "PR-F3"), (clash.First.Name, clash.Second.Name));
        Assert.Equal(ClashSeverity.Hard, clash.Severity);
        Assert.Equal(2, clash.ShapePairs); // through both columns of the frame
    }

    [Fact]
    public void ClearanceCheckAlsoFindsTheNearMiss()
    {
        var results = ClashChecker.Run(TestPlants.LoadSample(), _engine, clearanceMm: 50);

        Assert.Equal(2, results.Count);
        var nearMiss = results.Single(r => r.Severity == ClashSeverity.Clearance);
        // Results name elements in model order; IS-01 is defined before the pipes of its zone.
        Assert.Equal(("IS-01", "P-1001"), (nearMiss.First.Name, nearMiss.Second.Name));
        Assert.Equal(90 - 114.3 / 2, nearMiss.DistanceMm, precision: 6);
    }

    [Fact]
    public void ConnectedEquipmentIsNotReported()
    {
        var results = ClashChecker.Run(TestPlants.LoadSample(), _engine, clearanceMm: 0);

        Assert.DoesNotContain(results, r => r.First.Name == "P-1003" && r.Second.Name is "E-101" or "C-101");
    }
}
