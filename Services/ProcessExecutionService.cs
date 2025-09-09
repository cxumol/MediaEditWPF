using System.Diagnostics;
using MediaEditWPF.Models;

namespace MediaEditWPF.Services;

public class ProcessExecutionService
{
    public async Task ExecuteAsync(FfmpegTask task)
    {
        task.Status = FfmpegTask.TaskStatus.Running;
        task.LogOutput = $"Executing: {task.Command}\n\n";

        string executable, arguments;

        var command = task.Command.Trim();

        var processStartInfo = new ProcessStartInfo
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true, // Capture output from all commands
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        if (command.StartsWith("del ", StringComparison.OrdinalIgnoreCase) || 
            command.StartsWith("rmdir ", StringComparison.OrdinalIgnoreCase) || 
            command.StartsWith("erase ", StringComparison.OrdinalIgnoreCase))
        {
            processStartInfo.FileName = "cmd.exe";
            processStartInfo.Arguments = $"/c {command}";
        }
        else
        {
            if (command.StartsWith("\""))
            {
                var endQuoteIndex = command.IndexOf('"', 1);
                if (endQuoteIndex == -1)
                {
                    task.LogOutput += "FATAL ERROR: Malformed command with an unclosed quote.";
                    task.Status = FfmpegTask.TaskStatus.Failed;
                    task.ExitCode = -1;
                    return;
                }
                executable = command.Substring(1, endQuoteIndex - 1);
                arguments = command.Substring(endQuoteIndex + 1).TrimStart();
            }
            else
            {
                var firstSpaceIndex = command.IndexOf(' ');
                if (firstSpaceIndex == -1)
                {
                    executable = command;
                    arguments = string.Empty;
                }
                else
                {
                    executable = command.Substring(0, firstSpaceIndex);
                    arguments = command.Substring(firstSpaceIndex + 1);
                }
            }
            processStartInfo.FileName = executable;
            processStartInfo.Arguments = arguments;
        }

        using var process = new Process { StartInfo = processStartInfo };

        try
        { // Capture stdout and stderr
            process.OutputDataReceived += (sender, args) => {
                if(args.Data != null) App.Current.Dispatcher.Invoke(() => task.LogOutput += args.Data + "\n");
            };
            process.ErrorDataReceived += (sender, args) => {
                if (args.Data != null) App.Current.Dispatcher.Invoke(() => task.LogOutput += args.Data + "\n");
            };

            process.Start();
            process.BeginOutputReadLine(); // Read stdout/stderr in async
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