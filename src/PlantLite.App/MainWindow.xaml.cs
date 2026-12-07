using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Media3D;
using HelixToolkit.Wpf;
using Microsoft.Win32;
using PlantLite.App.Rendering;
using PlantLite.App.ViewModels;
using PlantLite.Native;

namespace PlantLite.App;

/// <summary>
/// The view: wires the view model to the 3D scene and provides the dialogs.
/// Everything that is not about pixels or windows lives in <see cref="MainViewModel"/>.
/// </summary>
public partial class MainWindow : Window, IUserDialogs
{
    private readonly MainViewModel _viewModel;
    private readonly PlantScene _scene = new();

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel(this, new NativeClashEngine());
        DataContext = _viewModel;
        SceneVisual.Content = _scene.Root;

        _viewModel.SiteChanged += (_, _) =>
        {
            _scene.Build(_viewModel.Site);
            ResetView();
        };
        _viewModel.HighlightRequested += (_, request) =>
        {
            _scene.Highlight(request.Elements, request.Style);
            if (request.Style == HighlightStyle.Clash)
            {
                FlyTo(_scene.BoundsOf(request.Elements));
            }
        };

        Loaded += (_, _) =>
        {
            NativeVersionRun.Text = TryGetNativeVersion();
            _viewModel.LoadStartupPlant();
        };
    }

    public string? PickPlantFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open plant",
            Filter = "Plant files (*.json)|*.json|All files (*.*)|*.*",
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    public string? PickCsvSaveFile(string suggestedName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export material take-off",
            Filter = "CSV files (*.csv)|*.csv",
            FileName = suggestedName,
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    public void ShowError(string title, string message) =>
        MessageBox.Show(this, message, title, MessageBoxButton.OK, MessageBoxImage.Warning);

    private static string TryGetNativeVersion()
    {
        try
        {
            return NativeClashEngine.NativeVersion;
        }
        catch (DllNotFoundException)
        {
            return "not found";
        }
    }

    private void OnTreeSelectionChanged(object sender, RoutedPropertyChangedEventArgs<object> e) =>
        _viewModel.SelectedNode = e.NewValue as ElementNode;

    private void OnViewportClick(object sender, MouseButtonEventArgs e)
    {
        var hit = Viewport.Viewport.FindHits(e.GetPosition(Viewport.Viewport)).FirstOrDefault();
        _viewModel.SelectElement(_scene.ElementOf(hit?.Model));
    }

    private void OnZoomToFit(object sender, RoutedEventArgs e) => ResetView();

    // Look at the plant from the south-west, above, and fit the plant itself
    // (not the ground grid) into the view.
    private void ResetView()
    {
        if (Viewport.Camera is not ProjectionCamera camera || _scene.Root.Bounds.IsEmpty)
        {
            return;
        }

        camera.LookDirection = new Vector3D(0.55, 1, -0.6);
        camera.UpDirection = new Vector3D(0, 0, 1);
        Viewport.ZoomExtents(_scene.Root.Bounds, 300);
    }

    // Frame the clashing elements, keeping the current viewing direction.
    private void FlyTo(Rect3D bounds)
    {
        if (bounds.IsEmpty)
        {
            return;
        }

        const double margin = 1500; // mm of context around the clash
        bounds = new Rect3D(
            bounds.X - margin, bounds.Y - margin, bounds.Z - margin,
            bounds.SizeX + 2 * margin, bounds.SizeY + 2 * margin, bounds.SizeZ + 2 * margin);
        Viewport.ZoomExtents(bounds, 500);
    }
}
