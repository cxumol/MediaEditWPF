using System.IO;
using System.Diagnostics;
using System.Windows;
using LibVLCSharp.Shared;

using MediaEditWPF.Models;
using MediaEditWPF.Services;


namespace MediaEditWPF;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
            ShowExceptionAndShutdown(args.ExceptionObject as Exception, "AppDomain.CurrentDomain.UnhandledException");

        DispatcherUnhandledException += (sender, args) =>
        {
            ShowExceptionAndShutdown(args.Exception, "DispatcherUnhandledException");
            args.Handled = true; // Mark as handled to prevent immediate shutdown
        };

        Core.Initialize(); // Initialize LibVLC
    }

    protected override void OnExit(ExitEventArgs e)
    {
        var settingsService = new SettingsService();
        var settings = settingsService.Load();

        if (settings.ClearTempPolicy == TempFileClearPolicy.OnExit)
        {
            try
            {
                if (Directory.Exists(settings.TempFolderPath))
                {
                    Directory.Delete(settings.TempFolderPath, true); // Recursively delete
                    Debug.WriteLine($"OnExit cleanup: Deleted temporary directory '{settings.TempFolderPath}'.");
                }
            }
            catch (Exception ex)
            {
                // Log if deletion fails, but don't prevent shutdown.
                Debug.WriteLine($"OnExit cleanup failed: {ex.Message}");
            }
        }

        base.OnExit(e);
    }
    private void ShowExceptionAndShutdown(Exception? ex, string eventName)
    {
        if (ex == null) return;

        var errorMessage = $"An unhandled exception occurred in {eventName}:\n\n{ex.Message}\n\nStack Trace:\n{ex.StackTrace}";
        Debug.WriteLine(errorMessage);
        MessageBox.Show(errorMessage, "Fatal Error", MessageBoxButton.OK, MessageBoxImage.Error);

        Current.Shutdown();
    }
}