using System.Diagnostics;
using System.Text;
using MediaEditWPF.Models;

namespace MediaEditWPF.Services;

public record ProcessResult(int ExitCode, string StandardOutput, string StandardError);
public class ProcessExecutionService
{
    public async Task<ProcessResult> RunAndGetOutputAsync(string executable, string arguments, CancellationToken cancellationToken = default)
    {
        var processStartInfo = new ProcessStartInfo
        {
            FileName = executable,
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
        };

        using var process = new Process { StartInfo = processStartInfo };

        var stdOutBuilder = new StringBuilder();
        var stdErrBuilder = new StringBuilder();

        process.OutputDataReceived += (s, e) => { if (e.Data != null) stdOutBuilder.AppendLine(e.Data); };
        process.ErrorDataReceived += (s, e) => { if (e.Data != null) stdErrBuilder.AppendLine(e.Data); };
        
        try
        {
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            await process.WaitForExitAsync(cancellationToken);

            return new ProcessResult(process.ExitCode, stdOutBuilder.ToString(), stdErrBuilder.ToString());
        }
        catch (TaskCanceledException)
        {
            if (!process.HasExited) process.Kill(true);
            throw; 
        }
    }
    public async Task ExecuteAsync(FfmpegTask task, string executable, string arguments, CancellationToken cancellationToken = default)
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
        void LogAppend(object _, DataReceivedEventArgs e)
    => App.Current.Dispatcher.BeginInvoke(() => { if (e.Data != null) task.LogOutput += e.Data + "\n"; });

        try
        {
            process.OutputDataReceived += LogAppend;
            process.ErrorDataReceived += LogAppend;

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            await process.WaitForExitAsync(cancellationToken);

            task.ExitCode = process.ExitCode;
            task.Status = process.ExitCode == 0 ? FfmpegTask.TaskStatus.Completed : FfmpegTask.TaskStatus.Failed;
        }
        catch (TaskCanceledException)
        {
            if (!process.HasExited) process.Kill(true);
            task.LogOutput += $"\n--- CANCELED BY USER ---";
            task.Status = FfmpegTask.TaskStatus.Canceled;
            task.ExitCode = -99; // Specific code for cancellation
        }
        catch (Exception ex)
        {
            task.LogOutput += $"\n--- FATAL ERROR ---\n{ex.Message}";
            task.Status = FfmpegTask.TaskStatus.Failed;
            task.ExitCode = -1;
        }
    }
}