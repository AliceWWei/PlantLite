using System.Text.Json;
using PlantLite.Core.Geometry;
using PlantLite.Core.Model;

namespace PlantLite.Core.IO;

/// <summary>Thrown when a plant file cannot be read or breaks a modelling rule.</summary>
public sealed class PlantFormatException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Reads a plant model from JSON and checks it: names are unique, every pipe connects two
/// existing nozzles of its own bore, each nozzle takes at most one pipe, and geometry is valid.
/// Errors name the JSON path, e.g. <c>zones[0].pipes[1].from</c>, so they are easy to fix.
/// </summary>
public static class PlantLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        AllowOutOfOrderMetadataProperties = true,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

    public static Site LoadFile(string path)
    {
        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new PlantFormatException($"Cannot read '{path}': {e.Message}", e);
        }

        return Load(json);
    }

    public static Site Load(string json)
    {
        SiteDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<SiteDocument>(json, Options);
        }
        catch (JsonException e)
        {
            var where = e.Path is null ? string.Empty : $" at {e.Path}";
            throw new PlantFormatException($"Invalid plant file{where}: {e.Message}", e);
        }

        if (document is null)
        {
            throw new PlantFormatException("The plant file is empty.");
        }

        return new Builder().Build(document);
    }

    private sealed class Builder
    {
        private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Nozzle> _nozzles = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Nozzle, string> _connectedBy = [];

        public Site Build(SiteDocument doc)
        {
            if (doc.Units is not null && !string.Equals(doc.Units, "mm", StringComparison.OrdinalIgnoreCase))
            {
                throw new PlantFormatException($"units: only \"mm\" is supported, found \"{doc.Units}\".");
            }

            Claim(doc.Name, "name");
            var site = new Site(doc.Name, doc.Description);

            // Pipes may connect to equipment in any zone, so create all equipment first.
            var zones = new List<(Zone Zone, ZoneDocument Doc, string Path)>();
            for (var z = 0; z < doc.Zones.Count; z++)
            {
                var zoneDoc = doc.Zones[z];
                var path = $"zones[{z}]";
                Claim(zoneDoc.Name, $"{path}.name");
                var zone = site.AddZone(new Zone(zoneDoc.Name, zoneDoc.Description));
                zones.Add((zone, zoneDoc, path));

                for (var i = 0; i < zoneDoc.Equipment.Count; i++)
                {
                    zone.AddEquipment(BuildEquipment(zoneDoc.Equipment[i], $"{path}.equipment[{i}]"));
                }

                for (var i = 0; i < zoneDoc.Structures.Count; i++)
                {
                    var s = zoneDoc.Structures[i];
                    var sPath = $"{path}.structures[{i}]";
                    Claim(s.Name, $"{sPath}.name");
                    zone.AddStructure(new Structure(s.Name, s.Description, BuildPrimitives(s.Primitives, sPath)));
                }
            }

            foreach (var (zone, zoneDoc, path) in zones)
            {
                for (var i = 0; i < zoneDoc.Pipes.Count; i++)
                {
                    zone.AddPipe(BuildPipe(zoneDoc.Pipes[i], $"{path}.pipes[{i}]"));
                }
            }

            return site;
        }

        private Equipment BuildEquipment(EquipmentDocument doc, string path)
        {
            Claim(doc.Name, $"{path}.name");
            var equipment = new Equipment(doc.Name, doc.Description, BuildPrimitives(doc.Primitives, path));

            for (var n = 0; n < doc.Nozzles.Count; n++)
            {
                var nd = doc.Nozzles[n];
                var nPath = $"{path}.nozzles[{n}]";
                if (string.IsNullOrWhiteSpace(nd.Name))
                {
                    throw new PlantFormatException($"{nPath}.name: a name is required.");
                }

                RequireBore(nd.Bore, $"{nPath}.bore");
                var direction = Point(nd.Direction, $"{nPath}.direction");
                if (direction.Length == 0)
                {
                    throw new PlantFormatException($"{nPath}.direction: must not be zero.");
                }

                var nozzle = equipment.AddNozzle(new Nozzle(nd.Name, Point(nd.Position, $"{nPath}.position"), direction, nd.Bore));
                if (!_nozzles.TryAdd(nozzle.Reference, nozzle))
                {
                    throw new PlantFormatException($"{nPath}.name: nozzle {nozzle.Reference} is defined twice.");
                }
            }

            return equipment;
        }

        private Pipe BuildPipe(PipeDocument doc, string path)
        {
            Claim(doc.Name, $"{path}.name");
            RequireBore(doc.Bore, $"{path}.bore");
            var from = Connect(doc.From, doc, $"{path}.from");
            var to = Connect(doc.To, doc, $"{path}.to");
            if (ReferenceEquals(from, to))
            {
                throw new PlantFormatException($"{path}: a pipe cannot start and end at the same nozzle.");
            }

            var waypoints = doc.Waypoints.Select((w, i) => Point(w, $"{path}.waypoints[{i}]")).ToList();
            var valves = doc.Valves.Select(v => new Valve(v.Tag, v.Type)).ToList();
            try
            {
                return new Pipe(doc.Name, doc.Description, doc.Bore, from, to, waypoints, valves);
            }
            catch (ArgumentException e)
            {
                throw new PlantFormatException($"{path}: {e.Message}", e);
            }
        }

        private Nozzle Connect(string reference, PipeDocument pipe, string path)
        {
            if (!_nozzles.TryGetValue(reference, out var nozzle))
            {
                throw new PlantFormatException(
                    $"{path}: nozzle \"{reference}\" does not exist. Use \"EQUIPMENT/NOZZLE\", e.g. \"T-101/N1\".");
            }

            if (nozzle.NominalBore != pipe.Bore)
            {
                throw new PlantFormatException(
                    $"{path}: pipe {pipe.Name} is DN{pipe.Bore} but nozzle {nozzle.Reference} is DN{nozzle.NominalBore}; " +
                    "a reducer would be needed.");
            }

            if (!_connectedBy.TryAdd(nozzle, pipe.Name))
            {
                throw new PlantFormatException(
                    $"{path}: nozzle {nozzle.Reference} is already connected to pipe {_connectedBy[nozzle]}.");
            }

            return nozzle;
        }

        private static List<Primitive> BuildPrimitives(List<PrimitiveDocument> docs, string path)
        {
            if (docs.Count == 0)
            {
                throw new PlantFormatException($"{path}.primitives: at least one primitive is required.");
            }

            var primitives = new List<Primitive>();
            for (var i = 0; i < docs.Count; i++)
            {
                var pPath = $"{path}.primitives[{i}]";
                primitives.Add(docs[i] switch
                {
                    BoxDocument b => Box(Point(b.Min, $"{pPath}.min"), Point(b.Max, $"{pPath}.max"), pPath),
                    CylinderDocument c => Cylinder(Point(c.From, $"{pPath}.from"), Point(c.To, $"{pPath}.to"), c.Diameter, pPath),
                    _ => throw new PlantFormatException($"{pPath}: unknown primitive type."),
                });
            }

            return primitives;
        }

        private static BoxPrimitive Box(Vec3 min, Vec3 max, string path)
        {
            if (min.X > max.X || min.Y > max.Y || min.Z > max.Z)
            {
                throw new PlantFormatException($"{path}: min {min} must not exceed max {max} on any axis.");
            }

            return new BoxPrimitive(min, max);
        }

        private static CylinderPrimitive Cylinder(Vec3 from, Vec3 to, double diameter, string path)
        {
            if (!double.IsFinite(diameter) || diameter <= 0)
            {
                throw new PlantFormatException($"{path}.diameter: must be positive.");
            }

            if (Vec3.Distance(from, to) == 0)
            {
                throw new PlantFormatException($"{path}: from and to must differ.");
            }

            return new CylinderPrimitive(from, to, diameter);
        }

        private static Vec3 Point(double[] values, string path)
        {
            if (values.Length != 3 || values.Any(v => !double.IsFinite(v)))
            {
                throw new PlantFormatException($"{path}: expected [x, y, z] with three finite numbers.");
            }

            return new Vec3(values[0], values[1], values[2]);
        }

        private static void RequireBore(int bore, string path)
        {
            if (!PipeSizes.IsKnown(bore))
            {
                throw new PlantFormatException(
                    $"{path}: DN{bore} is not a supported size ({string.Join(", ", PipeSizes.NominalBores)}).");
            }
        }

        private void Claim(string name, string path)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new PlantFormatException($"{path}: a name is required.");
            }

            if (!_names.Add(name))
            {
                throw new PlantFormatException($"{path}: the name \"{name}\" is used more than once.");
            }
        }
    }
}
