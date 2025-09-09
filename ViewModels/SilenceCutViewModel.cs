using System.Text.RegularExpressions;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaEditWPF.Models;
using MediaEditWPF.Services;

namespace MediaEditWPF.ViewModels;

public partial class SilenceCutViewModel : CutViewModelBase, IActiveMediaDependent
{
    private readonly ApplicationSettings _settings;
    private readonly ProcessExecutionService _processService;
    protected override string MergedFileNameSuffix => "silence_removed";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DetectSilenceCommand))]
    private MediaFile? _activeMediaFile;
    [ObservableProperty] private double _noiseToleranceDb = -40;
    [ObservableProperty] private double _minSilenceDurationSecs = 2.0;
    [ObservableProperty] private bool _isDetecting;
    
    public SilenceCutViewModel(ApplicationSettings settings, ProcessExecutionService processService)
    {
        _settings = settings;
        _processService = processService;
    }

    public void SetActiveMediaFile(MediaFile? newMediaFile)
    {
        ActiveMediaFile = newMediaFile;
    }
    
    [RelayCommand(CanExecute = nameof(CanDetectSilence))]
    private async Task DetectSilenceAsync(object[] parameters)
    {
        if (ActiveMediaFile is null) return;

        IsDetecting = true;
        Segments.Clear();
        RequestPause();

        var detectCommand = $"-i \"{ActiveMediaFile.FilePath}\" -af silencedetect=noise={NoiseToleranceDb}dB:d={MinSilenceDurationSecs} -f null -";
        var task = new FfmpegTask { Command = $"\"{_settings.FfmpegPath}\" {detectCommand}" };

        await _processService.ExecuteAsync(task, _settings.FfmpegPath, detectCommand);

        ParseSilenceLog(task.LogOutput);
        if (!Segments.Any())
        {
            var messages = new List<string>
            {
                "INFO: No silent segments were detected with the current settings.",
                "TIP: You may want to adjust the 'Noise Level' (e.g., to -30dB from -40dB) or 'Min Duration'.",
                "--- FFmpeg Log (silencedetect) ---",
                task.LogOutput, // This will be one long string, but ItemsControl will handle it
                "--- End of Log ---"
            };
            RequestReviewMessages(messages);
        }
        else
        {
            var messages = new List<string>{$"SUCCESS: Detected {Segments.Count} silent segment(s)."};
            RequestReviewMessages(messages);
        }
            RequestParamChange();
            IsDetecting = false;
        }
    private bool CanDetectSilence() => !IsDetecting && ActiveMediaFile != null;
    
    private void ParseSilenceLog(string log)
    {
        var startRegex = new Regex(@"silence_start: (?<time>[\d\.]+)"); // "silence_start: 3.456"
        var endRegex = new Regex(@"silence_end: (?<time>[\d\.]+)");

        var starts = startRegex.Matches(log).Select(m => double.Parse(m.Groups["time"].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        var ends = endRegex.Matches(log).Select(m => double.Parse(m.Groups["time"].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        
        // The log might end with a start but no end, so we pair them up safely
        int pairCount = Math.Min(starts.Count, ends.Count);
        for (int i = 0; i < pairCount; i++)
        {
            Segments.Add(new CutSegment
            {
                StartTime = TimeSpan.FromSeconds(starts[i]),
                EndTime = TimeSpan.FromSeconds(ends[i])
            });
        }
    }
}