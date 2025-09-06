using System.Configuration;
using System.Data;
using System.Diagnostics; // Add this
using System.Windows;
using System.Windows.Threading; // Add this
using LibVLCSharp.Shared;

namespace MediaEditWPF;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        
        // --- ADD THIS EXCEPTION HANDLING CODE ---
        AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
            ShowExceptionAndShutdown(args.ExceptionObject as Exception, "AppDomain.CurrentDomain.UnhandledException");

        DispatcherUnhandledException += (sender, args) =>
        {
            ShowExceptionAndShutdown(args.Exception, "DispatcherUnhandledException");
            args.Handled = true; // Mark as handled to prevent immediate shutdown
        };

        // --- END OF ADDED CODE ---

        Core.Initialize(); // Initialize LibVLC
    }
    
    // --- ADD THIS HELPER METHOD ---
    private void ShowExceptionAndShutdown(Exception? ex, string eventName)
    {
        if (ex == null) return;
        
        var errorMessage = $"An unhandled exception occurred in {eventName}:\n\n{ex.Message}\n\nStack Trace:\n{ex.StackTrace}";
        
        // Log to debug output
        Debug.WriteLine(errorMessage);

        // Show a message box to the user
        MessageBox.Show(errorMessage, "Fatal Error", MessageBoxButton.OK, MessageBoxImage.Error);
        
        // Shutdown the application
        Current.Shutdown();
    }
}