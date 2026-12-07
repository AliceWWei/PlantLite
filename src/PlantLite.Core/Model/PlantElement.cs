namespace PlantLite.Core.Model;

/// <summary>Element types of the plant hierarchy, with the short codes used in plant-design tools.</summary>
public enum ElementKind
{
    Site,
    Zone,
    Equipment,
    Structure,
    Nozzle,
    Pipe,
}

public static class ElementKindExtensions
{
    public static string Code(this ElementKind kind) => kind switch
    {
        ElementKind.Site => "SITE",
        ElementKind.Zone => "ZONE",
        ElementKind.Equipment => "EQUI",
        ElementKind.Structure => "STRU",
        ElementKind.Nozzle => "NOZZ",
        ElementKind.Pipe => "PIPE",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}

/// <summary>
/// A node in the plant hierarchy: SITE → ZONE → EQUI / STRU / PIPE, with NOZZ under EQUI.
/// Each element type decides which children it accepts, so an invalid tree cannot be built.
/// </summary>
public abstract class PlantElement
{
    private readonly List<PlantElement> _children = [];

    protected PlantElement(string name, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        Description = string.IsNullOrWhiteSpace(description) ? null : description;
    }

    public string Name { get; }

    public string? Description { get; }

    public abstract ElementKind Kind { get; }

    public PlantElement? Parent { get; private set; }

    public IReadOnlyList<PlantElement> Children => _children;

    public IEnumerable<PlantElement> DescendantsAndSelf()
    {
        yield return this;
        foreach (var child in _children)
        {
            foreach (var descendant in child.DescendantsAndSelf())
            {
                yield return descendant;
            }
        }
    }

    public IEnumerable<PlantElement> Ancestors()
    {
        for (var p = Parent; p is not null; p = p.Parent)
        {
            yield return p;
        }
    }

    protected T AddChild<T>(T child) where T : PlantElement
    {
        ArgumentNullException.ThrowIfNull(child);
        if (child.Parent is not null)
        {
            throw new InvalidOperationException($"{child} already belongs to {child.Parent}.");
        }

        child.Parent = this;
        _children.Add(child);
        return child;
    }

    public override string ToString() => $"{Kind.Code()} {Name}";
}
