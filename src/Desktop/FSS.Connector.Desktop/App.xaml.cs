using System.Windows;
using System.Windows.Threading;

namespace FSS.Connector.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        DispatcherUnhandledException += App_DispatcherUnhandledException;
        base.OnStartup(e);
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        MessageBox.Show(
            $"An unexpected error occurred: {e.Exception.GetType().Name} - {e.Exception.Message}",
            "FSS Tally Connector",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }
}
