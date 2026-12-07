using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Input;
using PlantLite.Core.Clash;
using PlantLite.Core.IO;
using PlantLite.Core.Model;
using PlantLite.Core.Mto;

namespace PlantLite.App.ViewModels;

public enum HighlightStyle
{
    None,
    Selection,
    Clash,
}

/// <summary>Asks the 3D view to emphasise some elements and fade the rest.</summary>
public sealed record HighlightRequest(IReadOnlyCollection<PlantElement> Elements, HighlightStyle Style);

public sealed class MainViewModel : ObservableObject
{
    private readonly IUserDialogs _dialogs;
    private readonly IClashEngine _engine;
    private Site? _site;
    private string? _filePath;
    private string _clearanceText = "50";
    private string _status = "Open a plant file to begin.";
    private string _clashSummary = "Run a clash check to list clashes here.";
    private string _modelSummary = string.Empty;
    private string _details = "Select an element in the tree or click it in the 3D view.";
    private ElementNode? _selectedNode;
    private ClashRow? _selectedClash;
    private int _selectedTab;

    public MainViewModel(IUserDialogs dialogs, IClashEngine engine)
    {
        _dialogs = dialogs;
        _engine = engine;
        OpenCommand = new RelayCommand(Open);
        RunClashCheckCommand = new RelayCommand(RunClashCheck, () => _site is not null);
        ExportTakeOffCommand = new RelayCommand(ExportTakeOff, () => TakeOff.Count > 0);
        ClearHighlightCommand = new RelayCommand(ClearSelection);
    }

    public event EventHandler? SiteChanged;

    public event EventHandler<HighlightRequest>? HighlightRequested;

    public Site? Site => _site;

    public ObservableCollection<ElementNode> Tree { get; } = [];

    public ObservableCollection<ClashRow> Clashes { get; } = [];

    public ObservableCollection<MtoLine> TakeOff { get; } = [];

    public ICommand OpenCommand { get; }

    public ICommand RunClashCheckCommand { get; }

    public ICommand ExportTakeOffCommand { get; }

    public ICommand ClearHighlightCommand { get; }

    public string WindowTitle => _filePath is null ? "PlantLite" : $"{Path.GetFileName(_filePath)} – PlantLite";

    public string ClearanceText
    {
        get => _clearanceText;
        set => SetProperty(ref _clearanceText, value);
    }

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    public string ClashSummary
    {
        get => _clashSummary;
        private set => SetProperty(ref _clashSummary, value);
    }

    public string ModelSummary
    {
        get => _modelSummary;
        private set => SetProperty(ref _modelSummary, value);
    }

    public string Details
    {
        get => _details;
        private set => SetProperty(ref _details, value);
    }

    /// <summary>0 = clash check, 1 = material take-off.</summary>
    public int SelectedTab
    {
        get => _selectedTab;
        set => SetProperty(ref _selectedTab, value);
    }

    public ElementNode? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (!SetProperty(ref _selectedNode, value))
            {
                return;
            }

            Details = value is null ? string.Empty : Describe(value.Element);
            if (value is not null)
            {
                _selectedClash = null;
                OnPropertyChanged(nameof(SelectedClash));
                HighlightRequested?.Invoke(this, new HighlightRequest([value.Element], HighlightStyle.Selection));
            }
        }
    }

    public ClashRow? SelectedClash
    {
        get => _selectedClash;
        set
        {
            if (!SetProperty(ref _selectedClash, value) || value is null)
            {
                return;
            }

            var r = value.Result;
            Details = string.Create(
                CultureInfo.CurrentCulture,
                $"Clash {value.Number}: {value.Severity.ToLowerInvariant()}\n{r.First}\n{r.Second}\n{value.Distance} (mm), {r.ShapePairs} contact(s)");
            HighlightRequested?.Invoke(this, new HighlightRequest([r.First, r.Second], HighlightStyle.Clash));
        }
    }

    /// <summary>Loads the bundled sample so the app opens on something to look at.</summary>
    public void LoadStartupPlant()
    {
        var sample = Path.Combine(AppContext.BaseDirectory, "samples", "feed-section.json");
        if (File.Exists(sample))
        {
            Load(sample);
        }
    }

    public bool Load(string path)
    {
        Site site;
        try
        {
            site = PlantLoader.LoadFile(path);
        }
        catch (PlantFormatException e)
        {
            _dialogs.ShowError("Cannot open plant file", e.Message);
            return false;
        }

        _site = site;
        _filePath = path;
        OnPropertyChanged(nameof(WindowTitle));

        Tree.Clear();
        Tree.Add(new ElementNode(site, null));
        Clashes.Clear();
        ClashSummary = "Run a clash check to list clashes here.";
        TakeOff.Clear();
        foreach (var line in MaterialTakeOff.Calculate(site.Pipes))
        {
            TakeOff.Add(line);
        }

        ModelSummary = string.Create(
            CultureInfo.CurrentCulture,
            $"{site.Equipment.Count()} equipment · {site.Structures.Count()} structures · {site.Pipes.Count()} pipes");
        Status = $"Loaded {Path.GetFileName(path)}.";
        Details = "Select an element in the tree or click it in the 3D view.";
        _selectedNode = null;
        _selectedClash = null;
        SiteChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Selects an element picked in the 3D view, expanding the tree down to it.</summary>
    public void SelectElement(PlantElement? element)
    {
        if (element is null)
        {
            ClearSelection();
            return;
        }

        var node = Tree.SelectMany(n => n.DescendantsAndSelf()).FirstOrDefault(n => n.Element == element);
        if (node is null)
        {
            return;
        }

        for (var p = node.Parent; p is not null; p = p.Parent)
        {
            p.IsExpanded = true;
        }

        node.IsSelected = true; // the tree reports this back through SelectedNode
    }

    private void Open()
    {
        var path = _dialogs.PickPlantFile();
        if (path is not null)
        {
            Load(path);
        }
    }

    private void RunClashCheck()
    {
        if (_site is null)
        {
            return;
        }

        if (!double.TryParse(ClearanceText, NumberStyles.Float, CultureInfo.CurrentCulture, out var clearance) ||
            !double.IsFinite(clearance) || clearance < 0)
        {
            _dialogs.ShowError("Invalid clearance", "Enter the required clearance in millimetres, e.g. 50 (0 checks for overlaps only).");
            return;
        }

        IReadOnlyList<ClashResult> results;
        try
        {
            results = ClashChecker.Run(_site, _engine, clearance);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or Native.PlantCoreException)
        {
            _dialogs.ShowError("Clash check failed", e.Message);
            return;
        }

        Clashes.Clear();
        for (var i = 0; i < results.Count; i++)
        {
            Clashes.Add(new ClashRow(i + 1, results[i]));
        }

        var hard = results.Count(r => r.Severity == ClashSeverity.Hard);
        ClashSummary = results.Count == 0
            ? string.Create(CultureInfo.CurrentCulture, $"No clashes at {clearance:0.#} mm clearance.")
            : string.Create(
                CultureInfo.CurrentCulture,
                $"{results.Count} clash(es) at {clearance:0.#} mm clearance: {hard} hard, {results.Count - hard} clearance. Select a row to show it.");
        Status = ClashSummary;
        SelectedTab = 0;
    }

    private void ExportTakeOff()
    {
        var suggested = Path.GetFileNameWithoutExtension(_filePath ?? "plant") + "-mto.csv";
        var path = _dialogs.PickCsvSaveFile(suggested);
        if (path is null)
        {
            return;
        }

        try
        {
            MaterialTakeOff.WriteCsvFile(path, TakeOff);
            Status = $"Material take-off saved to {path}.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _dialogs.ShowError("Cannot save the take-off", e.Message);
        }
    }

    private void ClearSelection()
    {
        if (_selectedNode is not null)
        {
            _selectedNode.IsSelected = false;
        }

        SelectedNode = null;
        _selectedClash = null;
        OnPropertyChanged(nameof(SelectedClash));
        Details = "Select an element in the tree or click it in the 3D view.";
        HighlightRequested?.Invoke(this, new HighlightRequest([], HighlightStyle.None));
    }

    private string Describe(PlantElement element)
    {
        var text = new StringBuilder();
        text.AppendLine(element.ToString());
        if (element.Description is not null)
        {
            text.AppendLine(element.Description);
        }

        switch (element)
        {
            case Equipment e:
                text.AppendLine(Invariant($"{e.Primitives.Count} primitive(s)"));
                foreach (var n in e.Nozzles)
                {
                    text.AppendLine(Invariant($"Nozzle {n.Name}: DN{n.NominalBore} at {n.Position}{ConnectedPipe(n)}"));
                }

                break;
            case Structure s:
                text.AppendLine(Invariant($"{s.Primitives.Count} member(s)"));
                break;
            case Nozzle n:
                text.AppendLine(Invariant($"DN{n.NominalBore} at {n.Position}, facing {n.Direction}{ConnectedPipe(n)}"));
                break;
            case Pipe p:
                text.AppendLine(Invariant($"DN{p.NominalBore}, OD {p.OutsideDiameter} mm"));
                text.AppendLine($"{p.From.Reference} → {p.To.Reference}");
                text.AppendLine(Invariant($"{p.CentrelineLength / 1000:0.00} m, {p.Bends.Count} bend(s)"));
                if (p.Valves.Count > 0)
                {
                    text.AppendLine("Valves: " + string.Join(", ", p.Valves.Select(v => $"{v.Tag} ({v.Type})")));
                }

                break;
            case Zone z:
                text.AppendLine($"{z.Children.Count} item(s)");
                break;
            case Site site:
                text.AppendLine(ModelSummary);
                break;
        }

        return text.ToString().TrimEnd();
    }

    private string ConnectedPipe(Nozzle nozzle)
    {
        var pipe = _site?.Pipes.FirstOrDefault(p => p.From == nozzle || p.To == nozzle);
        return pipe is null ? ", unconnected" : $", to {pipe.Name}";
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
