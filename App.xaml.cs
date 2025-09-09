using System.IO;
using System.Diagnostics;
using System.Windows;
using LibVLCSharp.Shared;

using MediaEditWPF.Models;
using MediaEditWPF.Services;


namespace MediaEditWPF;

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

        LibVLCSharp.Shared.Core.Initialize();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        var settingsService = new SettingsService();
        var settings = settingsService.Load();

        if (settings.ClearTempPolicy == TempFileClearPolicy.OnExit)
        {
            CleanupTemporaryDirectory(settings.TempFolderPath);
        }

        base.OnExit(e);
    }
    private void CleanupTemporaryDirectory(string tempFolderPath)
    {
        if (string.IsNullOrWhiteSpace(tempFolderPath) || !Directory.Exists(tempFolderPath))
        {
            Debug.WriteLine("OnExit cleanup skipped: Temporary directory is not set or does not exist.");
            return;
        }

        // Normalize paths to avoid comparison issues
        var fullTempPath = Path.GetFullPath(tempFolderPath);
        var defaultAppTempPath = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "MediaEditWPF"));

        if (!fullTempPath.StartsWith(defaultAppTempPath, StringComparison.OrdinalIgnoreCase))
        {
            var safetyCheckResult = MessageBox.Show(
                $"Warning: The configured temporary directory is not in a standard location:\n\n\"{fullTempPath}n\"\n\nDeleting this directory and all its contents could lead to data loss. " +
                "Are you absolutely sure you want to proceed with the cleanup?",
                "Unsafe Temporary Path - Confirm Cleanup",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No); // Default to No
            if (safetyCheckResult == MessageBoxResult.No) return;
        }
        var result = MessageBox.Show(
            $"You have configured the application to clear temporary files on exit.\n\n" +
            $"This will permanently delete the following directory and all its contents:\n\n" +
            $"\"{fullTempPath}\"\n\n" +
            $"Do you want to proceed?",
            "Confirm Temporary File Cleanup",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.Yes); // Default to Yes for convenience
        if (result == MessageBoxResult.No) return;

        try
        {
            Directory.Delete(fullTempPath, true); // Recursively delete
            Debug.WriteLine($"OnExit cleanup: Successfully deleted temporary directory '{fullTempPath}'.");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"OnExit cleanup failed for '{fullTempPath}': {ex.Message}");
            MessageBox.Show($"Failed to delete the temporary directory:\n\n'{fullTempPath}'\n\nError: {ex.Message}",
                "Cleanup Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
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