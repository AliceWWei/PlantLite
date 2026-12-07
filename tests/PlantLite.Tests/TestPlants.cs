using PlantLite.Core.IO;
using PlantLite.Core.Model;

namespace PlantLite.Tests;

internal static class TestPlants
{
    public static string SamplePath => Path.Combine(AppContext.BaseDirectory, "samples", "feed-section.json");

    public static Site LoadSample() => PlantLoader.LoadFile(SamplePath);

    /// <summary>
    /// Two boxes with one nozzle each, joined by one pipe. Callers can override the pipe JSON.
    /// </summary>
    public static string TwoTanks(string? pipeJson = null) => $$"""
        {
          "name": "TEST",
          "zones": [{
            "name": "Z1",
            "equipment": [
              { "name": "A", "primitives": [{ "type": "box", "min": [0,0,0], "max": [1000,1000,1000] }],
                "nozzles": [{ "name": "N1", "position": [1000,500,500], "direction": [1,0,0], "bore": 100 }] },
              { "name": "B", "primitives": [{ "type": "box", "min": [5000,0,0], "max": [6000,1000,1000] }],
                "nozzles": [{ "name": "N1", "position": [5000,500,500], "direction": [-1,0,0], "bore": 100 },
                            { "name": "N2", "position": [5500,500,1000], "direction": [0,0,1], "bore": 50 }] }
            ],
            "pipes": [{{pipeJson ?? """{ "name": "P1", "bore": 100, "from": "A/N1", "to": "B/N1" }"""}}]
          }]
        }
        """;
}
