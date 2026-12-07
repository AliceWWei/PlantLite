using System.Collections.Frozen;

namespace PlantLite.Core.Model;

/// <summary>
/// Outside diameters for nominal pipe sizes. The outside diameter depends only on the
/// nominal bore; the wall thickness (schedule) changes the inside diameter instead.
/// Values follow ASME B36.10M.
/// </summary>
public static class PipeSizes
{
    private static readonly FrozenDictionary<int, double> OutsideDiameters = new Dictionary<int, double>
    {
        [15] = 21.3,
        [20] = 26.7,
        [25] = 33.4,
        [32] = 42.2,
        [40] = 48.3,
        [50] = 60.3,
        [65] = 73.0,
        [80] = 88.9,
        [100] = 114.3,
        [125] = 141.3,
        [150] = 168.3,
        [200] = 219.1,
        [250] = 273.0,
        [300] = 323.9,
    }.ToFrozenDictionary();

    public static IEnumerable<int> NominalBores => OutsideDiameters.Keys.Order();

    public static bool IsKnown(int nominalBore) => OutsideDiameters.ContainsKey(nominalBore);

    /// <summary>Outside diameter in millimetres for a nominal bore (DN) in millimetres.</summary>
    public static double OutsideDiameter(int nominalBore) =>
        OutsideDiameters.TryGetValue(nominalBore, out var od)
            ? od
            : throw new ArgumentOutOfRangeException(
                nameof(nominalBore),
                nominalBore,
                $"DN{nominalBore} is not a supported pipe size. Supported: {string.Join(", ", NominalBores)}.");
}
