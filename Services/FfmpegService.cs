using System.Diagnostics;
using System.Threading.Tasks;
using MediaEditWPF.Models;

namespace MediaEditWPF.Services;

public class FfmpegService
{
    public async Task ExecuteAsync(FfmpegTask task, string? ffmpegPath)
    {
        ffmpegPath ??= "ffmpeg.exe";
        task.Status = FfmpegTask.TaskStatus.Running;
        var cmdArgs = task.Command.TrimStart()
            .StartsWith("ffmpeg", StringComparison.OrdinalIgnoreCase)
                ? task.Command.TrimStart()[(task.Command.TrimStart()
                    .StartsWith("ffmpeg.exe", StringComparison.OrdinalIgnoreCase) ? 10 : 6)..]
                : task.Command;
        task.LogOutput = $"Executing: {ffmpegPath} {cmdArgs}\n\n";

        var processStartInfo = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments = cmdArgs,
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