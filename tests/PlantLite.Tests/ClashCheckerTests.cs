using PlantLite.Core.Clash;
using PlantLite.Core.IO;

namespace PlantLite.Tests;

/// <summary>Tests of the managed side of clash checking, using a scripted engine.</summary>
public class ClashCheckerTests
{
    private sealed class ScriptedEngine(Func<ClashModel, IReadOnlyList<ShapeClash>> script) : IClashEngine
    {
        public ClashModel? LastModel { get; private set; }

        public IReadOnlyList<ShapeClash> Detect(ClashModel model, double clearanceMm)
        {
            LastModel = model;
            return script(model);
        }
    }

    [Fact]
    public void ModelHasOneCapsulePerPipeSegmentAndIgnoresConnectedEquipment()
    {
        var site = TestPlants.LoadSample();

        var model = ClashModel.FromSite(site);

        var p1003 = site.Pipes.Single(p => p.Name == "P-1003");
        Assert.Equal(p1003.Segments.Count, model.Shapes.Count(s => s.Owner == p1003));
        Assert.All(model.Shapes.Where(s => s.Owner == p1003), s => Assert.Equal(ClashShapeKind.Capsule, s.Kind));
        Assert.Contains(model.IgnoredPairs, p => p.A == p1003 && p.B.Name == "E-101");
        Assert.Contains(model.IgnoredPairs, p => p.A == p1003 && p.B.Name == "C-101");
        Assert.Equal(6, model.IgnoredPairs.Count);
    }

    [Fact]
    public void MergesShapeClashesPerElementPairAndKeepsTheWorst()
    {
        var site = TestPlants.LoadSample();
        var engine = new ScriptedEngine(model =>
        {
            int Index(string owner, int nth = 0) =>
                model.Shapes.Select((s, i) => (s, i)).Where(x => x.s.Owner.Name == owner).ElementAt(nth).i;

            return
            [
                new ShapeClash(Index("PR-F3", 0), Index("P-1003", 2), -40),
                new ShapeClash(Index("PR-F3", 1), Index("P-1003", 2), -90),
                new ShapeClash(Index("P-1001", 0), Index("IS-01"), 33),
            ];
        });

        var results = ClashChecker.Run(site, engine, clearanceMm: 50);

        Assert.Equal(2, results.Count);
        Assert.Equal(("P-1003", "PR-F3", -90.0, 2), (results[0].First.Name, results[0].Second.Name, results[0].DistanceMm, results[0].ShapePairs));
        Assert.Equal(ClashSeverity.Hard, results[0].Severity);
        Assert.Equal(ClashSeverity.Clearance, results[1].Severity);
    }

    [Fact]
    public void RejectsNegativeClearance()
    {
        var engine = new ScriptedEngine(_ => []);

        Assert.Throws<ArgumentOutOfRangeException>(() => ClashChecker.Run(TestPlants.LoadSample(), engine, -1));
    }

    [Fact]
    public void LoaderAndModelAgreeOnElementOrder()
    {
        // Results list the element that appears first in the model as First.
        var site = PlantLoader.Load(TestPlants.TwoTanks());
        var engine = new ScriptedEngine(model => [new ShapeClash(model.Shapes.Count - 1, 0, -1)]);

        var result = Assert.Single(ClashChecker.Run(site, engine, 0));

        Assert.Equal("A", result.First.Name);
        Assert.Equal("P1", result.Second.Name);
    }
}
