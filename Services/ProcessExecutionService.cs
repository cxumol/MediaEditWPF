using System.Diagnostics;
using MediaEditWPF.Models;

namespace MediaEditWPF.Services;

public class ProcessExecutionService
{
    public async Task ExecuteAsync(FfmpegTask task, string executable, string arguments)
    {
        task.Status = FfmpegTask.TaskStatus.Running;
        task.LogOutput = $"Executing: {executable} {arguments}\n\n";

        var processStartInfo = new ProcessStartInfo
        {
            FileName = executable,
            Arguments = arguments,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        
        using var process = new Process { StartInfo = processStartInfo };

        try
        {
            process.OutputDataReceived += (sender, args) => {
                if(args.Data != null) App.Current.Dispatcher.Invoke(() => task.LogOutput += args.Data + "\n");
            };
            process.ErrorDataReceived += (sender, args) => {
                if (args.Data != null) App.Current.Dispatcher.Invoke(() => task.LogOutput += args.Data + "\n");
            };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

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