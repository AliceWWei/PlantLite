using System.Globalization;
using PlantLite.Core.Clash;

namespace PlantLite.App.ViewModels;

/// <summary>A row of the clash table.</summary>
public sealed class ClashRow(int number, ClashResult result)
{
    public int Number { get; } = number;

    public ClashResult Result { get; } = result;

    public bool IsHard => Result.Severity == ClashSeverity.Hard;

    public string Severity => IsHard ? "Hard" : "Clearance";

    public string First => Result.First.ToString();

    public string Second => Result.Second.ToString();

    /// <summary>Overlap depth for hard clashes, gap for clearance clashes.</summary>
    public string Distance => IsHard
        ? string.Create(CultureInfo.CurrentCulture, $"{-Result.DistanceMm:0.0} overlap")
        : string.Create(CultureInfo.CurrentCulture, $"{Result.DistanceMm:0.0} gap");

    public int Contacts => Result.ShapePairs;
}
