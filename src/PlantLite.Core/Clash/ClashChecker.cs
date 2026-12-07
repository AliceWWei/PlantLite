using PlantLite.Core.Model;

namespace PlantLite.Core.Clash;

/// <summary>A clash between two solids of the model, by index into <see cref="ClashModel.Shapes"/>.</summary>
public readonly record struct ShapeClash(int ShapeA, int ShapeB, double Distance);

/// <summary>Finds pairs of solids closer than a clearance. The native C++ engine implements this.</summary>
public interface IClashEngine
{
    IReadOnlyList<ShapeClash> Detect(ClashModel model, double clearanceMm);
}

public enum ClashSeverity
{
    /// <summary>The solids overlap.</summary>
    Hard,

    /// <summary>The solids do not touch but are closer than the required clearance.</summary>
    Clearance,
}

/// <summary>A clash between two plant elements, merged over all their solids.</summary>
public sealed record ClashResult(PlantElement First, PlantElement Second, double DistanceMm, int ShapePairs)
{
    public ClashSeverity Severity => DistanceMm < 0 ? ClashSeverity.Hard : ClashSeverity.Clearance;
}

public static class ClashChecker
{
    /// <summary>
    /// Runs clash detection and reports one result per pair of elements (a pipe crossing a
    /// two-column frame is one clash, not two), worst first.
    /// </summary>
    public static IReadOnlyList<ClashResult> Run(Site site, IClashEngine engine, double clearanceMm)
    {
        ArgumentNullException.ThrowIfNull(engine);
        if (!double.IsFinite(clearanceMm) || clearanceMm < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(clearanceMm), clearanceMm, "Clearance must be zero or more.");
        }

        var model = ClashModel.FromSite(site);
        var order = new Dictionary<PlantElement, int>();
        foreach (var shape in model.Shapes)
        {
            order.TryAdd(shape.Owner, order.Count);
        }

        return engine.Detect(model, clearanceMm)
            .Select(c => (A: model.Shapes[c.ShapeA].Owner, B: model.Shapes[c.ShapeB].Owner, c.Distance))
            .Where(c => !ReferenceEquals(c.A, c.B))
            .Select(c => order[c.A] <= order[c.B] ? c : (A: c.B, B: c.A, c.Distance))
            .GroupBy(c => (c.A, c.B))
            .Select(g => new ClashResult(g.Key.A, g.Key.B, g.Min(c => c.Distance), g.Count()))
            .OrderBy(r => r.DistanceMm)
            .ThenBy(r => r.First.Name, StringComparer.Ordinal)
            .ThenBy(r => r.Second.Name, StringComparer.Ordinal)
            .ToList();
    }
}
