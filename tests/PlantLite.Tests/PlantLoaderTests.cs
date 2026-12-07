using PlantLite.Core.IO;
using PlantLite.Core.Model;

namespace PlantLite.Tests;

public class PlantLoaderTests
{
    [Fact]
    public void LoadsTheSamplePlant()
    {
        var site = TestPlants.LoadSample();

        Assert.Equal("DEMO-SITE", site.Name);
        Assert.Equal(["Z-100", "Z-200", "Z-900"], site.Zones.Select(z => z.Name));
        Assert.Equal(["T-101", "P-101", "E-101", "C-101"], site.Equipment.Select(e => e.Name));
        Assert.Equal(4, site.Structures.Count());
        Assert.Equal(["P-1001", "P-1002", "P-1003"], site.Pipes.Select(p => p.Name));
    }

    [Fact]
    public void ConnectsPipesToNozzles()
    {
        var site = TestPlants.LoadSample();
        var pipe = site.Pipes.Single(p => p.Name == "P-1003");

        Assert.Equal("E-101/N2", pipe.From.Reference);
        Assert.Equal("C-101/N1", pipe.To.Reference);
        Assert.Equal(pipe.From.Position, pipe.Path[0]);
        Assert.Equal(pipe.To.Position, pipe.Path[^1]);
        Assert.Same(site.Equipment.Single(e => e.Name == "C-101"), pipe.To.Equipment);
    }

    [Fact]
    public void ErrorNamesTheJsonPathOfAMissingNozzle()
    {
        var json = TestPlants.TwoTanks("""{ "name": "P1", "bore": 100, "from": "A/N1", "to": "B/N9" }""");

        var e = Assert.Throws<PlantFormatException>(() => PlantLoader.Load(json));

        Assert.Contains("zones[0].pipes[0].to", e.Message);
        Assert.Contains("B/N9", e.Message);
    }

    [Fact]
    public void RejectsABoreMismatchBetweenPipeAndNozzle()
    {
        var json = TestPlants.TwoTanks("""{ "name": "P1", "bore": 100, "from": "A/N1", "to": "B/N2" }""");

        var e = Assert.Throws<PlantFormatException>(() => PlantLoader.Load(json));

        Assert.Contains("reducer", e.Message);
    }

    [Fact]
    public void RejectsTwoPipesOnOneNozzle()
    {
        var json = TestPlants.TwoTanks("""
            { "name": "P1", "bore": 100, "from": "A/N1", "to": "B/N1" },
            { "name": "P2", "bore": 100, "from": "B/N1", "to": "A/N1" }
            """);

        var e = Assert.Throws<PlantFormatException>(() => PlantLoader.Load(json));

        Assert.Contains("already connected to pipe P1", e.Message);
    }

    [Fact]
    public void RejectsDuplicateNames()
    {
        var json = TestPlants.TwoTanks("""{ "name": "A", "bore": 100, "from": "A/N1", "to": "B/N1" }""");

        var e = Assert.Throws<PlantFormatException>(() => PlantLoader.Load(json));

        Assert.Contains("\"A\" is used more than once", e.Message);
    }

    [Theory]
    [InlineData("""{ "name": "P1", "bore": 100, "from": "A/N1", "to": "B/N1", "colour": "red" }""", "colour")]
    [InlineData("""{ "name": "P1", "bore": 99, "from": "A/N1", "to": "B/N1" }""", "DN99")]
    [InlineData("""{ "name": "P1", "bore": 100, "from": "A/N1", "to": "B/N1", "waypoints": [[1, 2]] }""", "waypoints[0]")]
    public void RejectsMalformedPipes(string pipeJson, string expectedInMessage)
    {
        var e = Assert.Throws<PlantFormatException>(() => PlantLoader.Load(TestPlants.TwoTanks(pipeJson)));

        Assert.Contains(expectedInMessage, e.Message);
    }

    [Fact]
    public void RejectsUnknownPrimitiveType()
    {
        var json = TestPlants.TwoTanks().Replace("\"type\": \"box\", \"min\": [0,0,0]", "\"type\": \"cone\", \"min\": [0,0,0]");

        Assert.Throws<PlantFormatException>(() => PlantLoader.Load(json));
    }

    [Fact]
    public void RejectsUnitsOtherThanMillimetres()
    {
        var json = TestPlants.TwoTanks().Replace("\"name\": \"TEST\",", "\"name\": \"TEST\", \"units\": \"in\",");

        var e = Assert.Throws<PlantFormatException>(() => PlantLoader.Load(json));

        Assert.Contains("units", e.Message);
    }
}
