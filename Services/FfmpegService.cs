using System.Diagnostics;
using System.Threading.Tasks;
using MediaEditWPF.Models;

namespace MediaEditWPF.Services;

public class FfmpegService
{
    // This will later come from settings
    private readonly string _ffmpegPath = "ffmpeg.exe";

    public async Task ExecuteAsync(FfmpegTask task)
    {
        task.Status = FfmpegTask.TaskStatus.Running;
        task.LogOutput = $"Executing: {_ffmpegPath} {task.Command}\n\n";

        var processStartInfo = new ProcessStartInfo
        {
            FileName = _ffmpegPath,
            Arguments = task.Command,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        using var process = new Process { StartInfo = processStartInfo };

        try
        {
            // Capture stderr
            process.ErrorDataReceived += (sender, args) =>
            {
                if (args.Data != null)
                {
                    // Append output on the UI thread if necessary, but for TextBox it's usually fine
                    MediaEditWPF.App.Current.Dispatcher.Invoke(() =>
                    {
                        task.LogOutput += args.Data + "\n";
                    });
                }
            };

            process.Start();
            process.BeginErrorReadLine(); // Start reading stderr asynchronously

            await process.WaitForExitAsync();

            task.ExitCode = process.ExitCode;
            task.Status = process.ExitCode == 0 ? FfmpegTask.TaskStatus.Completed : FfmpegTask.TaskStatus.Failed;
        }
        catch (Exception ex)
        {
            task.LogOutput += $"\n--- FATAL ERROR ---\n{ex.Message}";
            task.Status = FfmpegTask.TaskStatus.Failed;
            task.ExitCode = -1;
        }
    }
}