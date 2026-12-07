using System.Globalization;
using System.Text;
using PlantLite.Core.Model;

namespace PlantLite.Core.Mto;

/// <summary>One line of a material take-off: how much of an item, at which nominal bore.</summary>
public sealed record MtoLine(string Item, int NominalBore, double Quantity, string Unit);

/// <summary>
/// Material take-off (MTO): the bill of piping materials a design implies, summed per item and size.
/// Pipe is measured along the centre line; each pipe has a flanged joint, with a gasket, at both nozzles.
/// </summary>
public static class MaterialTakeOff
{
    public static IReadOnlyList<MtoLine> Calculate(IEnumerable<Pipe> pipes)
    {
        var list = pipes.ToList();
        var lines = new List<(int Order, MtoLine Line)>();

        foreach (var group in list.GroupBy(p => p.NominalBore))
        {
            var metres = Math.Round(group.Sum(p => p.CentrelineLength) / 1000.0, 3);
            lines.Add((0, new MtoLine("Pipe", group.Key, metres, "m")));
            lines.Add((2, new MtoLine("Weld neck flange", group.Key, 2 * group.Count(), "ea")));
            lines.Add((3, new MtoLine("Gasket", group.Key, 2 * group.Count(), "ea")));
        }

        var elbows = list.SelectMany(p => p.Bends.Select(b => (Item: ElbowName(b.AngleDegrees), p.NominalBore)));
        foreach (var group in elbows.GroupBy(e => e))
        {
            lines.Add((1, new MtoLine(group.Key.Item, group.Key.NominalBore, group.Count(), "ea")));
        }

        var valves = list.SelectMany(p => p.Valves.Select(v => (Item: $"{v.Type} valve", p.NominalBore)));
        foreach (var group in valves.GroupBy(v => v))
        {
            lines.Add((4, new MtoLine(group.Key.Item, group.Key.NominalBore, group.Count(), "ea")));
        }

        return lines
            .OrderBy(l => l.Order)
            .ThenBy(l => l.Line.Item, StringComparer.Ordinal)
            .ThenBy(l => l.Line.NominalBore)
            .Select(l => l.Line)
            .ToList();
    }

    /// <summary>Standard elbows are 90° and 45°; any other angle needs a special (cut) fitting.</summary>
    public static string ElbowName(double angleDegrees) => angleDegrees switch
    {
        _ when Math.Abs(angleDegrees - 90) <= 1 => "Elbow 90°",
        _ when Math.Abs(angleDegrees - 45) <= 1 => "Elbow 45°",
        _ => string.Create(CultureInfo.InvariantCulture, $"Elbow {angleDegrees:0}° (special)"),
    };

    /// <summary>Writes the take-off as CSV. Numbers always use '.' so files open the same everywhere.</summary>
    public static void WriteCsv(TextWriter writer, IEnumerable<MtoLine> lines)
    {
        writer.WriteLine("Item,NB (mm),Quantity,Unit");
        foreach (var line in lines)
        {
            writer.WriteLine(string.Join(
                ',',
                Escape(line.Item),
                line.NominalBore.ToString(CultureInfo.InvariantCulture),
                line.Quantity.ToString("0.###", CultureInfo.InvariantCulture),
                Escape(line.Unit)));
        }
    }

    /// <summary>Saves CSV as UTF-8 with a byte-order mark so Excel shows "°" correctly.</summary>
    public static void WriteCsvFile(string path, IEnumerable<MtoLine> lines)
    {
        using var writer = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        WriteCsv(writer, lines);
    }

    private static string Escape(string value) =>
        value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
}
