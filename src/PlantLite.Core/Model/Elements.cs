using PlantLite.Core.Geometry;

namespace PlantLite.Core.Model;

/// <summary>The root of a plant model.</summary>
public sealed class Site(string name, string? description = null) : PlantElement(name, description)
{
    public override ElementKind Kind => ElementKind.Site;

    public IEnumerable<Zone> Zones => Children.OfType<Zone>();

    public IEnumerable<Equipment> Equipment => DescendantsAndSelf().OfType<Equipment>();

    public IEnumerable<Structure> Structures => DescendantsAndSelf().OfType<Structure>();

    public IEnumerable<Pipe> Pipes => DescendantsAndSelf().OfType<Pipe>();

    public Zone AddZone(Zone zone) => AddChild(zone);
}

/// <summary>A plant area that groups equipment, structures and pipes.</summary>
public sealed class Zone(string name, string? description = null) : PlantElement(name, description)
{
    public override ElementKind Kind => ElementKind.Zone;

    public Equipment AddEquipment(Equipment equipment) => AddChild(equipment);

    public Structure AddStructure(Structure structure) => AddChild(structure);

    public Pipe AddPipe(Pipe pipe) => AddChild(pipe);
}

/// <summary>An element whose shape is made of primitives (equipment and steelwork).</summary>
public interface ISolidElement
{
    IReadOnlyList<Primitive> Primitives { get; }
}

/// <summary>A vessel, pump, exchanger or other item of equipment, with its nozzles.</summary>
public sealed class Equipment(string name, string? description, IReadOnlyList<Primitive> primitives)
    : PlantElement(name, description), ISolidElement
{
    public override ElementKind Kind => ElementKind.Equipment;

    public IReadOnlyList<Primitive> Primitives { get; } = primitives;

    public IEnumerable<Nozzle> Nozzles => Children.OfType<Nozzle>();

    public Nozzle AddNozzle(Nozzle nozzle) => AddChild(nozzle);
}

/// <summary>Steelwork such as a pipe-rack frame or an instrument stand.</summary>
public sealed class Structure(string name, string? description, IReadOnlyList<Primitive> primitives)
    : PlantElement(name, description), ISolidElement
{
    public override ElementKind Kind => ElementKind.Structure;

    public IReadOnlyList<Primitive> Primitives { get; } = primitives;
}

/// <summary>A connection point on equipment where a pipe attaches.</summary>
public sealed class Nozzle : PlantElement
{
    public Nozzle(string name, Vec3 position, Vec3 direction, int nominalBore)
        : base(name, null)
    {
        if (!position.IsFinite)
        {
            throw new ArgumentException("Nozzle position must be finite.", nameof(position));
        }

        if (!direction.IsFinite || direction.Length == 0)
        {
            throw new ArgumentException("Nozzle direction must be a non-zero vector.", nameof(direction));
        }

        Position = position;
        Direction = direction.Normalized();
        NominalBore = nominalBore;
    }

    public override ElementKind Kind => ElementKind.Nozzle;

    public Vec3 Position { get; }

    /// <summary>Unit vector pointing out of the equipment.</summary>
    public Vec3 Direction { get; }

    /// <summary>Nominal bore (DN) in millimetres.</summary>
    public int NominalBore { get; }

    public Equipment? Equipment => Parent as Equipment;

    /// <summary>How pipes refer to this nozzle, e.g. "T-101/N1".</summary>
    public string Reference => Parent is null ? Name : $"{Parent.Name}/{Name}";
}

/// <summary>An in-line valve, listed by tag and type for the material take-off.</summary>
public sealed record Valve(string Tag, string Type);
