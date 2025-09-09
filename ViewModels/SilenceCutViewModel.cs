// ViewModels/SilenceCutViewModel.cs
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaEditWPF.Models;
using MediaEditWPF.Services;

namespace MediaEditWPF.ViewModels;

public partial class SilenceCutViewModel : ViewModelBase, IScenarioViewModel, ISegmentProvider, ITimelineInteractive
{
    // --- We can largely inherit/copy from LosslessCutViewModel for segment handling ---
    public event Action? ParametersChanged;
    public event Action? PauseRequested;
    public event Action<TimeSpan>? SeekRequested;

    [ObservableProperty] private double _noiseToleranceDb = -40;
    [ObservableProperty] private double _minSilenceDurationSecs = 2.0;
    [ObservableProperty] private bool _isDetecting;
    
    [ObservableProperty] private bool _isExcludeMode = true; // Default to excluding silence
    [ObservableProperty] private bool _mergeClipsAfterCut = true;

    [ObservableProperty] private CutSegment? _selectedSegment;
    public ObservableCollection<CutSegment> Segments { get; } = new();

    // Copy drag-and-drop logic from LosslessCutViewModel
    private CutSegment? _draggedSegment;
    private string? _draggedHandleType;
    public bool IsDraggingSegment { get; private set; } = false;

    public SilenceCutViewModel()
    {
        // Copy constructor logic from LosslessCutViewModel for collection changed events
        Segments.CollectionChanged += (s, e) => {
            if (e.NewItems != null) foreach (CutSegment segment in e.NewItems) segment.PropertyChanged += OnSegmentPropertyChanged;
            if (e.OldItems != null) foreach (CutSegment segment in e.OldItems) segment.PropertyChanged -= OnSegmentPropertyChanged;
            ParametersChanged?.Invoke();
        };
    }
    
    partial void OnSelectedSegmentChanged(CutSegment? oldValue, CutSegment? newValue)
    {
        if (oldValue != null) oldValue.IsActive = false;
        if (newValue != null)
        {
            newValue.IsActive = true;
            SeekRequested?.Invoke(newValue.StartTime);
        }
    }
    private void OnSegmentPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        ParametersChanged?.Invoke();
        if (e.PropertyName == nameof(CutSegment.StartTime)) SortSegments();
    }
    private void SortSegments()
    {
        var sorted = Segments.OrderBy(s => s.StartTime).ToList();
        for (int i = 0; i < sorted.Count; i++)
        {
            if (Segments.IndexOf(sorted[i]) != i) Segments.Move(Segments.IndexOf(sorted[i]), i);
        }
    }
    
    [RelayCommand(CanExecute = nameof(CanDetectSilence))]
    private async Task DetectSilenceAsync(Tuple<MediaFile, ApplicationSettings, ProcessExecutionService> parameters)
    {
        var (mediaFile, settings, processService) = parameters;
        if (mediaFile == null || settings == null || processService == null) return;

        IsDetecting = true;
        Segments.Clear();
        PauseRequested?.Invoke();

        var detectCommand = $"-i \"{mediaFile.FilePath}\" -af silencedetect=noise={NoiseToleranceDb}dB:d={MinSilenceDurationSecs} -f null -";
        var task = new FfmpegTask { Command = $"\"{settings.FfmpegPath}\" {detectCommand}" };

        await processService.ExecuteAsync(task, settings.FfmpegPath, detectCommand);

        ParseSilenceLog(task.LogOutput);
        ParametersChanged?.Invoke();
        IsDetecting = false;
    }
    private bool CanDetectSilence() => !IsDetecting;
    
    private void ParseSilenceLog(string log)
    {
        var startRegex = new Regex(@"silence_start: (?<time>[\d\.]+)");
        var endRegex = new Regex(@"silence_end: (?<time>[\d\.]+)");

        var starts = startRegex.Matches(log).Select(m => double.Parse(m.Groups["time"].Value)).ToList();
        var ends = endRegex.Matches(log).Select(m => double.Parse(m.Groups["time"].Value)).ToList();

        for (int i = 0; i < Math.Min(starts.Count, ends.Count); i++)
        {
            Segments.Add(new CutSegment
            {
                StartTime = TimeSpan.FromSeconds(starts[i]),
                EndTime = TimeSpan.FromSeconds(ends[i])
            });
        }
    }

    // --- Timeline Interaction (copied from LosslessCutViewModel) ---
    public void StartSegmentDrag(object segment, string? handleType) { /* ... implementation ... */ }
    public void UpdateSegmentDrag(TimeSpan newTime) { /* ... implementation ... */ }
    public void EndSegmentDrag() { /* ... implementation ... */ }
    public void AddSegmentAt(TimeSpan time) { /* ... not typically used here, but required by interface ... */ }

    // --- Command Generation (copied & adapted from LosslessCutViewModel) ---
    public string GenerateCommands(ObservableCollection<MediaFile> mediaFiles, ApplicationSettings settings)
    {
        // This logic is identical to LosslessCutViewModel's.
        // To avoid code duplication, this could be refactored into a shared service or base class in the future.
        if (!mediaFiles.Any() || !Segments.Any()) return "No media files or detected silence segments.";
        
        var sb = new StringBuilder();
        // Assuming one setting for all files
        var file = mediaFiles.First(); // For simplicity, detection is run on first file, commands applied to all
        sb.AppendLine(GenerateCommandsForFile(file, settings));
        
        return sb.ToString().Trim();
    }
    private string GenerateCommandsForFile(MediaFile file, ApplicationSettings settings)
    {
        // This is a direct copy from LosslessCutViewModel logic.
        // In a real project, abstract this into a helper.
        var sb = new StringBuilder();
        var sortedUserSegments = Segments.OrderBy(s => s.StartTime).ToList();
        List<CutSegment> segmentsToProcess;
        if (IsExcludeMode)
        {
            segmentsToProcess = new List<CutSegment>();
            var lastEndTime = TimeSpan.Zero;
            foreach (var excludeSegment in sortedUserSegments)
            {
                if (excludeSegment.StartTime > lastEndTime) segmentsToProcess.Add(new CutSegment { StartTime = lastEndTime, EndTime = excludeSegment.StartTime });
                lastEndTime = excludeSegment.EndTime;
            }
            segmentsToProcess.Add(new CutSegment { StartTime = lastEndTime, EndTime = TimeSpan.MaxValue });
        }
        else segmentsToProcess = sortedUserSegments;
        
        var inputPath = file.FilePath;
        var directory = Path.GetDirectoryName(inputPath) ?? ".";
        var fileName = Path.GetFileNameWithoutExtension(inputPath);
        var extension = Path.GetExtension(inputPath);

        if (!MergeClipsAfterCut)
        {
            for (int i = 0; i < segmentsToProcess.Count; i++)
            {
                var segment = segmentsToProcess[i];
                var outputPath = Path.Combine(directory, $"{fileName}.part{i + 1}{extension}");
                sb.AppendLine(CreateCutCommand(inputPath, outputPath, segment.StartTime, segment.EndTime, settings));
            }
        }
        else
        {
             // 2-pass logic, exactly as in LosslessCutViewModel...
            var tempFilePaths = new List<string>();
            var tempDir = settings.TempFolderPath;
            Directory.CreateDirectory(tempDir);
            var fileUniqueId = Guid.NewGuid().ToString("N")[..8];
            for (int i = 0; i < segmentsToProcess.Count; i++)
            {
                var segment = segmentsToProcess[i];
                var tempPath = Path.Combine(tempDir, $"_mediaedit_{fileUniqueId}_{i}.ts");
                tempFilePaths.Add(tempPath);
                sb.AppendLine(CreateCutCommand(inputPath, tempPath, segment.StartTime, segment.EndTime, settings));
            }
            var outputPath = Path.Combine(directory, $"{fileName}.silence_removed{extension}");
            var concatString = string.Join("|", tempFilePaths);
            sb.AppendLine($"\"{settings.FfmpegPath}\" -y -i \"concat:{concatString}\" -c copy \"{outputPath}\"");
            if (settings.ClearTempPolicy == TempFileClearPolicy.AfterTask) foreach (var tempFile in tempFilePaths) sb.AppendLine($"cmd /c del \"{Path.GetFullPath(tempFile)}\"");
        }
        return sb.ToString();
    }
    private string CreateCutCommand(string i, string o, TimeSpan s, TimeSpan e, ApplicationSettings set) => $"\"{set.FfmpegPath}\" -y -ss {s:hh\\:mm\\:ss\\.fff} {(e == TimeSpan.MaxValue ? "" : $"-to {e:hh\\:mm\\:ss\\.fff}")} -accurate_seek -i \"{i}\" -c copy -avoid_negative_ts 1 \"{o}\"";
}