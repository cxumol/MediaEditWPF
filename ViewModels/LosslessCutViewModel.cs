using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaEditWPF.Models;
using System.Diagnostics;
using System.Text;
using System.IO;

namespace MediaEditWPF.ViewModels;

public partial class LosslessCutViewModel : ViewModelBase, IScenarioViewModel
{
    public PlayerViewModel? Player { get; set; }
    public event Action? ParametersChanged;
    public event Action<TimeSpan>? SeekRequested;

    private long _currentMediaDuration = 0;

    [ObservableProperty]
    private bool _isExcludeMode; // false for Keep, true for Exclude
    partial void OnIsExcludeModeChanged(bool value)
    {
        ParametersChanged?.Invoke();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DefaultSegmentDurationSeconds))]
    private TimeSpan _defaultSegmentDuration = TimeSpan.FromSeconds(10);
    public double DefaultSegmentDurationSeconds
    {
        get => DefaultSegmentDuration.TotalSeconds;
        set
        {
            if (value > 0 && Math.Abs(DefaultSegmentDuration.TotalSeconds - value) > 0.001)
            { // System.TimeSpan.TotalSeconds is read-only, so add setter with OnPropertyChanged
                DefaultSegmentDuration = TimeSpan.FromSeconds(value);
            }
        }
    }

    [ObservableProperty]
    private CutSegment? _selectedSegment;
    partial void OnSelectedSegmentChanged(CutSegment? oldValue, CutSegment? newValue)
    {
        if (oldValue != null)
        {
            oldValue.IsActive = false;
        }
        if (newValue != null)
        {
            newValue.IsActive = true;
            Debug.WriteLine($"Segment selected: Start={newValue.StartTime}, IsActive={newValue.IsActive}");
            SeekRequested?.Invoke(newValue.StartTime);
        }
        ParametersChanged?.Invoke();
        RemoveSegmentCommand.NotifyCanExecuteChanged();
    }

    public ObservableCollection<CutSegment> Segments { get; } = new();

    public LosslessCutViewModel()
    {
        Segments.CollectionChanged += (s, e) => ParametersChanged?.Invoke();
        ClearSegmentsCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void AddSegment()
    {
        var currentTime = Player?.Time ?? 0;
        var newStartTime = TimeSpan.FromMilliseconds(currentTime);
        var myCutSegment = new CutSegment { StartTime = newStartTime, EndTime = newStartTime + DefaultSegmentDuration };
        myCutSegment.PropertyChanged += (s, e) => ParametersChanged?.Invoke();
        Segments.Add(myCutSegment);
        SelectedSegment = myCutSegment;
        ParametersChanged?.Invoke();
    }

    public void AddSegmentAt(TimeSpan time)
    {
        var myCutSegment = new CutSegment { StartTime = time, EndTime = time + DefaultSegmentDuration };
        myCutSegment.PropertyChanged += (s, e) => ParametersChanged?.Invoke();
        Segments.Add(myCutSegment);
        SelectedSegment = myCutSegment;
        ParametersChanged?.Invoke();
    }

    [RelayCommand(CanExecute = nameof(CanRemoveSegment))]
    private void RemoveSegment()
    {
        if (SelectedSegment == null) return;
        Segments.Remove(SelectedSegment);
        ParametersChanged?.Invoke();
        RemoveSegmentCommand.NotifyCanExecuteChanged();
        ClearSegmentsCommand.NotifyCanExecuteChanged(); 
    }
    private bool CanRemoveSegment() => SelectedSegment != null;

    [RelayCommand(CanExecute = nameof(CanClearSegments))]
    private void ClearSegments()
    {
        Segments.Clear();
    }
    private bool CanClearSegments() => Segments.Any();

    public void UpdateAllSegmentsDuration(long duration)
    {
        _currentMediaDuration = duration;
    }

    public string GenerateCommands(ObservableCollection<MediaFile> mediaFiles, ApplicationSettings settings)
    {
        if (!mediaFiles.Any() || !Segments.Any())
        {
            return "No media files or cut segments defined.";
        }

        var sb = new StringBuilder();

        foreach (var file in mediaFiles)
        {
            if (IsExcludeMode)
            {
                sb.AppendLine(GenerateExcludeCommandsForFile(file, settings));
            }
            else
            {
                sb.AppendLine(GenerateKeepCommandsForFile(file));
            }
        }
        return sb.ToString().Trim();
    }

    // This method needs access to settings for the temp folder path
    string IScenarioViewModel.GenerateCommands(ObservableCollection<MediaFile> mediaFiles, ApplicationSettings settings)
    {
        return GenerateCommands(mediaFiles, settings);
    }


    private string GenerateKeepCommandsForFile(MediaFile file)
    {
        var sb = new StringBuilder();
        var inputPath = file.FilePath;
        var directory = Path.GetDirectoryName(inputPath) ?? ".";
        var fileName = Path.GetFileNameWithoutExtension(inputPath);
        var extension = Path.GetExtension(inputPath);

            // Sort segments by StartTime to ensure logical output file numbering
        var sortedSegments = Segments.OrderBy(s => s.StartTime).ToList();

        for (int i = 0; i < sortedSegments.Count; i++)
        {
            var segment = sortedSegments[i];
            var outputPath = Path.Combine(directory, $"{fileName}.cut{i + 1}{extension}");
            var startTimeFormatted = segment.StartTime.ToString(@"hh\:mm\:ss\.fff");
            var endTimeFormatted = segment.EndTime.ToString(@"hh\:mm\:ss\.fff");

            sb.AppendLine($"ffmpeg -ss {startTimeFormatted} -to {endTimeFormatted} -accurate_seek -i \"{inputPath}\" -codec copy -avoid_negative_ts 1 \"{outputPath}\"");
        }
        return sb.ToString();
    }

    private string GenerateExcludeCommandsForFile(MediaFile file, ApplicationSettings settings)
    {
        var sb = new StringBuilder();
        var fileUniqueId = Guid.NewGuid().ToString("N")[..8];
        var inputPath = file.FilePath;
        

        // --- Calculate segments to keep ---
        var keepSegments = new List<(TimeSpan Start, TimeSpan End)>();
        var sortedExcludeSegments = Segments.OrderBy(s => s.StartTime).ToList();
        var lastEndTime = TimeSpan.Zero;

        foreach (var excludeSegment in sortedExcludeSegments)
        {
            if (excludeSegment.StartTime > lastEndTime)
            {
                keepSegments.Add((lastEndTime, excludeSegment.StartTime));
            }
            lastEndTime = excludeSegment.EndTime;
        }
        // Add the final segment from the last exclusion to the end of the video
        // Using a very large timestamp as a proxy for "the end" which ffmpeg handles well
        keepSegments.Add((lastEndTime, TimeSpan.FromHours(24)));

        if (!keepSegments.Any())
        {
            return $"# No segments to keep for file {Path.GetFileName(inputPath)}";
        }

        // --- Generate 2-pass commands for exclude-mode ---
        var tempFilePaths = new List<string>();
        var tempDir = settings.TempFolderPath;
        Directory.CreateDirectory(tempDir); // Ensure temp directory exists

        // Pass 1: Create .ts files for each segment to keep
        for (int i = 0; i < keepSegments.Count; i++)
        {
            var keep = keepSegments[i];
            var tempTsPath = Path.Combine(tempDir, $"_mediaedit_{fileUniqueId}_{i}.ts");
            tempFilePaths.Add(tempTsPath);
            var startTimeFormatted = keep.Start.ToString(@"hh\:mm\:ss\.fff");

            // Use -to for all but the last segment. For the last, omit -to to go to the end.
            var toArgument = (i == keepSegments.Count - 1) ? "" : $"-to {keep.End:hh\\:mm\\:ss\\.fff}";

            sb.AppendLine($"ffmpeg -ss {startTimeFormatted} {toArgument} -accurate_seek -i \"{inputPath}\" -c copy \"{tempTsPath}\"");
        }

        // Pass 2: Concatenate all .ts files
        var concatString = string.Join("|", tempFilePaths.Select(Path.GetFileName));
        var directory = Path.GetDirectoryName(inputPath) ?? ".";
        var fileName = Path.GetFileNameWithoutExtension(inputPath);
        var extension = Path.GetExtension(inputPath);
        var outputPath = Path.Combine(directory, $"{fileName}.trimmed{extension}");

        concatString = string.Join("|", tempFilePaths);

        sb.AppendLine($"ffmpeg -i \"concat:{concatString}\" -c copy \"{outputPath}\"");

        return sb.ToString();
    }
}