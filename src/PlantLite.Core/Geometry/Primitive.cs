namespace PlantLite.Core.Geometry;

/// <summary>A simple solid that equipment and structures are modelled from.</summary>
public abstract record Primitive;

/// <summary>Axis-aligned box, e.g. a pump skid or a steel member.</summary>
public sealed record BoxPrimitive(Vec3 Min, Vec3 Max) : Primitive
{
    public Vec3 Centre => (Min + Max) * 0.5;
    public Vec3 Size => Max - Min;
}

/// <summary>Flat-ended cylinder between two axis points, e.g. a vessel shell.</summary>
public sealed record CylinderPrimitive(Vec3 From, Vec3 To, double Diameter) : Primitive
{
    public double Radius => Diameter / 2;
    public double Length => Vec3.Distance(From, To);
}
