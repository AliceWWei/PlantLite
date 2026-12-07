using PlantLite.Core.Geometry;

namespace PlantLite.Core.Model;

/// <summary>A straight run of pipe between two points on the centre line.</summary>
public readonly record struct PipeSegment(Vec3 Start, Vec3 End)
{
    public double Length => Vec3.Distance(Start, End);
}

/// <summary>A change of direction on the centre line, fitted with an elbow.</summary>
public readonly record struct Bend(Vec3 Position, double AngleDegrees);

/// <summary>
/// A pipe running from one nozzle to another through a list of waypoints.
/// The centre line is nozzle → waypoints → nozzle, so a pipe is always connected at both ends.
/// </summary>
public sealed class Pipe : PlantElement
{
    /// <summary>Direction changes smaller than this are treated as straight (no elbow).</summary>
    public const double MinimumBendDegrees = 0.5;

    public Pipe(
        string name,
        string? description,
        int nominalBore,
        Nozzle from,
        Nozzle to,
        IEnumerable<Vec3> waypoints,
        IEnumerable<Valve> valves)
        : base(name, description)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (ReferenceEquals(from, to))
        {
            throw new ArgumentException("A pipe cannot start and end at the same nozzle.", nameof(to));
        }

        NominalBore = nominalBore;
        OutsideDiameter = PipeSizes.OutsideDiameter(nominalBore);
        From = from;
        To = to;
        Valves = valves.ToList();
        Path = BuildPath(from.Position, waypoints, to.Position);
        Segments = Path.Zip(Path.Skip(1), (a, b) => new PipeSegment(a, b)).ToList();
        Bends = FindBends(Segments);
    }

    public override ElementKind Kind => ElementKind.Pipe;

    /// <summary>Nominal bore (DN) in millimetres.</summary>
    public int NominalBore { get; }

    /// <summary>Outside diameter in millimetres, from the pipe size table.</summary>
    public double OutsideDiameter { get; }

    public Nozzle From { get; }

    public Nozzle To { get; }

    /// <summary>Centre-line points, starting and ending at the nozzles; no two consecutive points coincide.</summary>
    public IReadOnlyList<Vec3> Path { get; }

    public IReadOnlyList<PipeSegment> Segments { get; }

    public IReadOnlyList<Bend> Bends { get; }

    public IReadOnlyList<Valve> Valves { get; }

    public double CentrelineLength => Segments.Sum(s => s.Length);

    private static List<Vec3> BuildPath(Vec3 start, IEnumerable<Vec3> waypoints, Vec3 end)
    {
        var path = new List<Vec3>();
        foreach (var point in waypoints.Prepend(start).Append(end))
        {
            if (!point.IsFinite)
            {
                throw new ArgumentException("Pipe waypoints must be finite.", nameof(waypoints));
            }

            if (path.Count == 0 || Vec3.Distance(path[^1], point) > 1e-6)
            {
                path.Add(point);
            }
        }

        if (path.Count < 2)
        {
            throw new ArgumentException("A pipe needs a non-zero length.", nameof(waypoints));
        }

        return path;
    }

    private static List<Bend> FindBends(IReadOnlyList<PipeSegment> segments)
    {
        var bends = new List<Bend>();
        for (var i = 1; i < segments.Count; i++)
        {
            var incoming = segments[i - 1].End - segments[i - 1].Start;
            var outgoing = segments[i].End - segments[i].Start;
            var angle = Vec3.AngleDegrees(incoming, outgoing);
            if (angle >= MinimumBendDegrees)
            {
                bends.Add(new Bend(segments[i].Start, angle));
            }
        }

        return bends;
    }
}
