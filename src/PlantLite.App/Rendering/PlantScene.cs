using System.Windows.Media;
using System.Windows.Media.Media3D;
using HelixToolkit.Wpf;
using PlantLite.App.ViewModels;
using PlantLite.Core.Geometry;
using PlantLite.Core.Model;

namespace PlantLite.App.Rendering;

/// <summary>
/// Turns the plant model into WPF 3D geometry, one mesh per element, and recolours
/// elements to show the current selection or clash.
/// </summary>
public sealed class PlantScene
{
    private static readonly Color EquipmentColour = Color.FromRgb(0x9A, 0xA9, 0xBA);
    private static readonly Color StructureColour = Color.FromRgb(0xC9, 0xA2, 0x4A);
    private static readonly Color PipeColour = Color.FromRgb(0x3F, 0xA7, 0xA0);
    private static readonly Color SelectionColour = Color.FromRgb(0xFF, 0x8C, 0x1A);
    private static readonly Color ClashColour = Color.FromRgb(0xD9, 0x3A, 0x3A);

    private readonly Dictionary<PlantElement, GeometryModel3D> _models = [];
    private readonly Dictionary<Model3D, PlantElement> _owners = [];
    private readonly List<GeometryModel3D> _drawOrder = [];

    public Model3DGroup Root { get; } = new();

    public void Build(Site? site)
    {
        Root.Children.Clear();
        _models.Clear();
        _owners.Clear();
        _drawOrder.Clear();
        if (site is null)
        {
            return;
        }

        foreach (var element in site.DescendantsAndSelf())
        {
            var mesh = element switch
            {
                Equipment e => EquipmentMesh(e),
                Structure s => PrimitivesMesh(s.Primitives),
                Pipe p => PipeMesh(p),
                _ => null,
            };
            if (mesh is null)
            {
                continue;
            }

            var model = new GeometryModel3D(mesh, null);
            _models[element] = model;
            _owners[model] = element;
            _drawOrder.Add(model);
        }

        Highlight([], HighlightStyle.None);
    }

    /// <summary>The element a picked model belongs to.</summary>
    public PlantElement? ElementOf(Model3D? model) =>
        model is not null && _owners.TryGetValue(model, out var element) ? element : null;

    public void Highlight(IReadOnlyCollection<PlantElement> focus, HighlightStyle style)
    {
        var emphasised = new HashSet<PlantElement>(focus.SelectMany(Drawable));
        var fade = style != HighlightStyle.None && emphasised.Count > 0;
        var focusColour = style == HighlightStyle.Clash ? ClashColour : SelectionColour;

        foreach (var (element, model) in _models)
        {
            Material material = emphasised.Contains(element)
                ? Solid(focusColour)
                : fade ? Ghost(BaseColour(element)) : Solid(BaseColour(element));
            model.Material = material;
            model.BackMaterial = material;
        }

        // WPF has no order-independent transparency: draw opaque models first so
        // faded ones in front do not hide them.
        Root.Children.Clear();
        foreach (var model in _drawOrder.OrderBy(m => fade && !emphasised.Contains(_owners[m]) ? 1 : 0))
        {
            Root.Children.Add(model);
        }
    }

    /// <summary>Combined bounds of the meshes that stand for these elements.</summary>
    public Rect3D BoundsOf(IEnumerable<PlantElement> elements)
    {
        var bounds = Rect3D.Empty;
        foreach (var element in elements.SelectMany(Drawable).Distinct())
        {
            bounds.Union(_models[element].Bounds);
        }

        return bounds;
    }

    // Elements with their own mesh that stand for `element`: itself, its modelled
    // descendants (zone, site) or its nearest modelled ancestor (nozzle).
    private IEnumerable<PlantElement> Drawable(PlantElement element)
    {
        if (_models.ContainsKey(element))
        {
            return [element];
        }

        var descendants = element.DescendantsAndSelf().Where(_models.ContainsKey).ToList();
        if (descendants.Count > 0)
        {
            return descendants;
        }

        var ancestor = element.Ancestors().FirstOrDefault(_models.ContainsKey);
        return ancestor is null ? [] : [ancestor];
    }

    private static Color BaseColour(PlantElement element) => element.Kind switch
    {
        ElementKind.Structure => StructureColour,
        ElementKind.Pipe => PipeColour,
        _ => EquipmentColour,
    };

    private static Material Solid(Color colour)
    {
        var material = MaterialHelper.CreateMaterial(colour);
        material.Freeze();
        return material;
    }

    private static Material Ghost(Color colour)
    {
        var material = new DiffuseMaterial(new SolidColorBrush(Color.FromArgb(0x38, colour.R, colour.G, colour.B)));
        material.Freeze();
        return material;
    }

    private static MeshGeometry3D EquipmentMesh(Equipment equipment)
    {
        var builder = new MeshBuilder();
        AddPrimitives(builder, equipment.Primitives);
        foreach (var nozzle in equipment.Nozzles)
        {
            // A short stub with a flange, pointing out of the equipment.
            var od = PipeSizes.OutsideDiameter(nozzle.NominalBore);
            var root = nozzle.Position - nozzle.Direction * 150;
            AddCylinder(builder, root, nozzle.Position, od);
            AddCylinder(builder, nozzle.Position - nozzle.Direction * 25, nozzle.Position, od * 1.7);
        }

        return builder.ToMesh(true);
    }

    private static MeshGeometry3D PrimitivesMesh(IReadOnlyList<Primitive> primitives)
    {
        var builder = new MeshBuilder();
        AddPrimitives(builder, primitives);
        return builder.ToMesh(true);
    }

    private static MeshGeometry3D PipeMesh(Pipe pipe)
    {
        var builder = new MeshBuilder();
        foreach (var segment in pipe.Segments)
        {
            AddCylinder(builder, segment.Start, segment.End, pipe.OutsideDiameter);
        }

        // Spheres stand in for elbows and keep the run visually continuous.
        foreach (var bend in pipe.Bends)
        {
            builder.AddSphere(Point(bend.Position), pipe.OutsideDiameter / 2, 24, 12);
        }

        // Mating flanges at both nozzles.
        foreach (var (at, toward) in new[] { (pipe.Path[0], pipe.Path[1]), (pipe.Path[^1], pipe.Path[^2]) })
        {
            var direction = (toward - at).Normalized();
            AddCylinder(builder, at, at + direction * 25, pipe.OutsideDiameter * 1.7);
        }

        return builder.ToMesh(true);
    }

    private static void AddPrimitives(MeshBuilder builder, IEnumerable<Primitive> primitives)
    {
        foreach (var primitive in primitives)
        {
            switch (primitive)
            {
                case BoxPrimitive box:
                    builder.AddBox(Point(box.Centre), box.Size.X, box.Size.Y, box.Size.Z);
                    break;
                case CylinderPrimitive cylinder:
                    AddCylinder(builder, cylinder.From, cylinder.To, cylinder.Diameter);
                    break;
            }
        }
    }

    private static void AddCylinder(MeshBuilder builder, Vec3 from, Vec3 to, double diameter)
    {
        var axis = to - from;
        var length = axis.Length;
        if (length <= 0)
        {
            return;
        }

        var radius = diameter / 2;
        var direction = axis / length;
        builder.AddCone(Point(from), new Vector3D(direction.X, direction.Y, direction.Z), radius, radius, length, true, true, 40);
    }

    private static Point3D Point(Vec3 v) => new(v.X, v.Y, v.Z);
}
