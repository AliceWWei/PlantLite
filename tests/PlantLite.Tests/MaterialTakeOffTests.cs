using System.Globalization;
using PlantLite.Core.Mto;

namespace PlantLite.Tests;

public class MaterialTakeOffTests
{
    [Fact]
    public void SamplePlantTakeOff()
    {
        var lines = MaterialTakeOff.Calculate(TestPlants.LoadSample().Pipes);

        // P-1001: 800 + 200 + 1000 mm; P-1002: 4150 + 1500 + 5100 + 1500 + 3150;
        // P-1003: 1500 + 1500 + 3000 + 4500 + 1100.
        Assert.Equal(
            [
                new MtoLine("Pipe", 80, 27.0, "m"),
                new MtoLine("Pipe", 100, 2.0, "m"),
                new MtoLine("Elbow 90°", 80, 8, "ea"),
                new MtoLine("Elbow 90°", 100, 2, "ea"),
                new MtoLine("Weld neck flange", 80, 4, "ea"),
                new MtoLine("Weld neck flange", 100, 2, "ea"),
                new MtoLine("Gasket", 80, 4, "ea"),
                new MtoLine("Gasket", 100, 2, "ea"),
                new MtoLine("Check valve", 80, 1, "ea"),
                new MtoLine("Gate valve", 80, 1, "ea"),
                new MtoLine("Gate valve", 100, 1, "ea"),
            ],
            lines);
    }

    [Theory]
    [InlineData(90.0, "Elbow 90°")]
    [InlineData(89.4, "Elbow 90°")]
    [InlineData(45.0, "Elbow 45°")]
    [InlineData(60.0, "Elbow 60° (special)")]
    public void ElbowNames(double angle, string expected) => Assert.Equal(expected, MaterialTakeOff.ElbowName(angle));

    [Fact]
    public void CsvUsesInvariantNumbersWhateverTheCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE"); // uses ',' as the decimal separator
            using var writer = new StringWriter();

            MaterialTakeOff.WriteCsv(writer, [new MtoLine("Pipe", 80, 27.125, "m"), new MtoLine("Tee, equal", 80, 1, "ea")]);

            Assert.Equal(
                "Item,NB (mm),Quantity,Unit" + Environment.NewLine +
                "Pipe,80,27.125,m" + Environment.NewLine +
                "\"Tee, equal\",80,1,ea" + Environment.NewLine,
                writer.ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
