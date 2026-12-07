using System.Text.Json.Serialization;

namespace PlantLite.Core.IO;

// The JSON file format, kept separate from the domain model so the model can
// enforce its own rules and the format can change without touching it.
// Points are [x, y, z] arrays in millimetres.

internal sealed class SiteDocument
{
    public required string Name { get; init; }

    public string? Description { get; init; }

    public string? Units { get; init; }

    public required List<ZoneDocument> Zones { get; init; }
}

internal sealed class ZoneDocument
{
    public required string Name { get; init; }

    public string? Description { get; init; }

    public List<EquipmentDocument> Equipment { get; init; } = [];

    public List<StructureDocument> Structures { get; init; } = [];

    public List<PipeDocument> Pipes { get; init; } = [];
}

internal sealed class EquipmentDocument
{
    public required string Name { get; init; }

    public string? Description { get; init; }

    public required List<PrimitiveDocument> Primitives { get; init; }

    public List<NozzleDocument> Nozzles { get; init; } = [];
}

internal sealed class StructureDocument
{
    public required string Name { get; init; }

    public string? Description { get; init; }

    public required List<PrimitiveDocument> Primitives { get; init; }
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(BoxDocument), "box")]
[JsonDerivedType(typeof(CylinderDocument), "cylinder")]
internal abstract class PrimitiveDocument;

internal sealed class BoxDocument : PrimitiveDocument
{
    public required double[] Min { get; init; }

    public required double[] Max { get; init; }
}

internal sealed class CylinderDocument : PrimitiveDocument
{
    public required double[] From { get; init; }

    public required double[] To { get; init; }

    public required double Diameter { get; init; }
}

internal sealed class NozzleDocument
{
    public required string Name { get; init; }

    public required double[] Position { get; init; }

    public required double[] Direction { get; init; }

    public required int Bore { get; init; }
}

internal sealed class PipeDocument
{
    public required string Name { get; init; }

    public string? Description { get; init; }

    public required int Bore { get; init; }

    public required string From { get; init; }

    public required string To { get; init; }

    public List<double[]> Waypoints { get; init; } = [];

    public List<ValveDocument> Valves { get; init; } = [];
}

internal sealed class ValveDocument
{
    public required string Tag { get; init; }

    public required string Type { get; init; }
}
