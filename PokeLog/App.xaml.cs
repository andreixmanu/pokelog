using System.IO;
using System.Windows;
using System.Windows.Threading;
using Wpf.Ui.Appearance;

namespace PokeLog;

public partial class App : Application
{
    private static readonly object CrashLogLock = new();
    private int _handlingException;

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        base.OnStartup(e);
        ApplicationThemeManager.Apply(ApplicationTheme.Dark);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        string logPath = WriteCrashLog(e.Exception);
        if (Interlocked.CompareExchange(ref _handlingException, 1, 0) != 0)
            return;

        try
        {
            MessageBox.Show(
                $"An unexpected error occurred:\n\n{e.Exception.Message}\n\nDetails were saved to:\n{logPath}",
                "PokéLog — Unexpected Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            Interlocked.Exchange(ref _handlingException, 0);
        }
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
            WriteCrashLog(ex);
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        WriteCrashLog(e.Exception);
        e.SetObserved();
    }

    private static string WriteCrashLog(Exception ex)
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PokeLog");
            string path = Path.Combine(dir, "crash.log");
            string entry = $"[{DateTimeOffset.Now:O}] {ex}\n\n";
            lock (CrashLogLock)
            {
                Directory.CreateDirectory(dir);
                File.AppendAllText(path, entry);
            }
            return path;
        }
        catch
        {
            return "(unable to write crash log)";
        }
    }
}
