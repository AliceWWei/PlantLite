using PlantLite.Core.Geometry;
using PlantLite.Core.Model;

namespace PlantLite.Core.Clash;

public enum ClashShapeKind
{
    /// <summary>Axis-aligned box; <see cref="ClashShape.A"/> and <see cref="ClashShape.B"/> are its min and max corners.</summary>
    Box,

    /// <summary>Flat-ended cylinder between A and B (vessels).</summary>
    Cylinder,

    /// <summary>Segment A–B swept by a sphere (pipe runs, so consecutive runs join smoothly at bends).</summary>
    Capsule,
}

/// <summary>One solid handed to the clash engine, tagged with the element it belongs to.</summary>
public sealed record ClashShape(PlantElement Owner, ClashShapeKind Kind, Vec3 A, Vec3 B, double Radius);

/// <summary>
/// The plant reduced to what clash detection needs: a flat list of solids, plus the element
/// pairs that are allowed to touch. A pipe is always in contact with the equipment it is
/// connected to, so those pairs are excluded instead of being reported as clashes.
/// </summary>
public sealed class ClashModel
{
    private ClashModel(IReadOnlyList<ClashShape> shapes, IReadOnlyList<(PlantElement A, PlantElement B)> ignored)
    {
        Shapes = shapes;
        IgnoredPairs = ignored;
    }

    public IReadOnlyList<ClashShape> Shapes { get; }

    public IReadOnlyList<(PlantElement A, PlantElement B)> IgnoredPairs { get; }

    public static ClashModel FromSite(Site site)
    {
        ArgumentNullException.ThrowIfNull(site);
        var shapes = new List<ClashShape>();
        var ignored = new List<(PlantElement, PlantElement)>();

        foreach (var element in site.DescendantsAndSelf())
        {
            switch (element)
            {
                case ISolidElement solid:
                    shapes.AddRange(solid.Primitives.Select(p => FromPrimitive(element, p)));
                    break;
                case Pipe pipe:
                    var radius = pipe.OutsideDiameter / 2;
                    shapes.AddRange(pipe.Segments.Select(s =>
                        new ClashShape(pipe, ClashShapeKind.Capsule, s.Start, s.End, radius)));
                    foreach (var nozzle in new[] { pipe.From, pipe.To })
                    {
                        if (nozzle.Equipment is { } equipment)
                        {
                            ignored.Add((pipe, equipment));
                        }
                    }

                    break;
            }
        }

        return new ClashModel(shapes, ignored);
    }

    private static ClashShape FromPrimitive(PlantElement owner, Primitive primitive) => primitive switch
    {
        BoxPrimitive b => new ClashShape(owner, ClashShapeKind.Box, b.Min, b.Max, 0),
        CylinderPrimitive c => new ClashShape(owner, ClashShapeKind.Cylinder, c.From, c.To, c.Radius),
        _ => throw new NotSupportedException($"Primitive type {primitive.GetType().Name} is not supported."),
    };
}
