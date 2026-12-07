using System.Windows;
using System.Windows.Threading;

namespace PlantLite.App;

public partial class App : Application
{
    // Last line of defence: report the problem instead of letting the app vanish.
    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            e.Exception.Message,
            "PlantLite – unexpected error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
