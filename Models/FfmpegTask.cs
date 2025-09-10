using CommunityToolkit.Mvvm.ComponentModel;
namespace MediaEditWPF.Models;

public partial class FfmpegTask : ObservableObject
{
    private static int _taskCounter = 0;
    public int Id { get; }
    
    public FfmpegTask()
    {
        Id = Interlocked.Increment(ref _taskCounter);
    }
    public enum TaskStatus { Waiting, Running, Completed, Failed, Canceled }

    [ObservableProperty] private string _command = string.Empty;
    [ObservableProperty] private string _logOutput = string.Empty;
    [ObservableProperty] private TaskStatus _status;
    [ObservableProperty][NotifyPropertyChangedFor(nameof(FormattedExitCode))] private int? _exitCode;
    public string FormattedExitCode
    {
        get
        {
            if (ExitCode is null) return string.Empty; // Task not finished yet
            return ExitCode == 0 ? "Success" : $"Fail ({ExitCode})";
        }
    }
}