using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaEditWPF.Models;
using System.Diagnostics;
using System.Text;
using System.IO;

namespace MediaEditWPF.ViewModels;

public enum ConcatMethod
{
    Protocol, // concat:temp1.ts|temp2.ts
    Demuxer   // -f concat -safe 0 -i _.txt -c copy
}

public partial class LosslessCutViewModel : ViewModelBase, IScenarioViewModel, ISegmentProvider, ITimelineInteractive
{
    public PlayerViewModel? Player { get; set; }
    public event Action? ParametersChanged;
    public event Action? PauseRequested;
    public event Action<TimeSpan>? SeekRequested;

    private long _currentMediaDuration = 0;
    private CutSegment? _draggedSegment;
    private string? _draggedHandleType;
    public bool IsDraggingSegment { get; private set; } = false;

    [ObservableProperty]
    private bool _isExcludeMode; // false for Keep, true for Exclude

    [ObservableProperty]
    private bool _mergeClipsAfterCut; // If true, a second pass will merge the generated clips

    [ObservableProperty]
    private ConcatMethod _selectedConcatMethod = ConcatMethod.Protocol;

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

    public ObservableCollection<CutSegment> Segments { get; } = new();

    public LosslessCutViewModel()
    {
        Segments.CollectionChanged += (s, e) => 
        {
            if (e.NewItems != null)
            {
                foreach (CutSegment segment in e.NewItems)
                {
                    segment.PropertyChanged += OnSegmentPropertyChanged;
                }
            }
            if (e.OldItems != null)
            {
                foreach (CutSegment segment in e.OldItems)
                {
                    segment.PropertyChanged -= OnSegmentPropertyChanged;
                }
            }

            ParametersChanged?.Invoke(); 
            ClearSegmentsCommand.NotifyCanExecuteChanged(); 
        };
        ClearSegmentsCommand.NotifyCanExecuteChanged();
    }
    
    // partial methods as hooks
    partial void OnIsExcludeModeChanged(bool value) => ParametersChanged?.Invoke();
    partial void OnMergeClipsAfterCutChanged(bool value) => ParametersChanged?.Invoke();
    partial void OnSelectedConcatMethodChanged(ConcatMethod value) => ParametersChanged?.Invoke();
    partial void OnDefaultSegmentDurationChanged(TimeSpan value) => ParametersChanged?.Invoke();
    
    partial void OnSelectedSegmentChanged(CutSegment? oldValue, CutSegment? newValue)
    {
        if (oldValue != null) oldValue.IsActive = false;
        
        if (newValue != null)
        {
            newValue.IsActive = true;
            Debug.WriteLine($"Segment selected: Start={newValue.StartTime}, IsActive={newValue.IsActive}");
            SeekRequested?.Invoke(newValue.StartTime);
        }
        ParametersChanged?.Invoke();
        RemoveSegmentCommand.NotifyCanExecuteChanged();
    }
    private void OnSegmentPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        ParametersChanged?.Invoke();
        if (e.PropertyName == nameof(CutSegment.StartTime)) SortSegments();
    }

    // --- Commands ---
    [RelayCommand]
    private void AddSegment()
    {
        var currentTime = Player?.Time ?? 0;
        var newStartTime = TimeSpan.FromMilliseconds(currentTime);
        AddSegmentAt(newStartTime);
    }

    public void AddSegmentAt(TimeSpan time)
    {
        PauseRequested?.Invoke();
        var myCutSegment = new CutSegment { StartTime = time, EndTime = time + DefaultSegmentDuration };
        Segments.Add(myCutSegment);
        SortSegments();
        SelectedSegment = myCutSegment;
    }
    private void SortSegments()
    {
        var sorted = Segments.OrderBy(s => s.StartTime).ToList();
        for (int i = 0; i < sorted.Count; i++)
        {
            var item = sorted[i];
            int oldIndex = Segments.IndexOf(item);
            if (oldIndex != i)
            {
                Segments.Move(oldIndex, i);
            }
        }
    }

    public void StartSegmentDrag(CutSegment segment, string? handleType)
    {
        if (handleType == null) return;
        
        IsDraggingSegment = true;
        _draggedSegment = segment;
        _draggedHandleType = handleType;
        SelectedSegment = segment;
    }
    void ITimelineInteractive.StartSegmentDrag(object segment, string? handleType)
    {
        if (segment is CutSegment cutSegment) StartSegmentDrag(cutSegment, handleType);
    }

    public void UpdateSegmentDrag(TimeSpan newTime)
    {
        if (!IsDraggingSegment || _draggedSegment == null) return;

        if (_draggedHandleType == "Start" && newTime < _draggedSegment.EndTime)
        {
            _draggedSegment.StartTime = newTime;
            SeekRequested?.Invoke(newTime);
        }
        else if (_draggedHandleType == "End" && newTime > _draggedSegment.StartTime)
        {
            _draggedSegment.EndTime = newTime;
            SeekRequested?.Invoke(newTime);
        }
    }

    public void EndSegmentDrag()
    {
        IsDraggingSegment = false;
        _draggedSegment = null;
        _draggedHandleType = null;
    }

    [RelayCommand(CanExecute = nameof(CanRemoveSegment))]
    private void RemoveSegment()
    {
        if (SelectedSegment != null)
        {
            Segments.Remove(SelectedSegment);
        }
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
            sb.AppendLine(GenerateCommandsForFile(file, settings));
        }
        return sb.ToString().Trim();
    }

    private string GenerateCommandsForFile(MediaFile file, ApplicationSettings settings)
    {
        var sb = new StringBuilder();
        var sortedUserSegments = Segments.OrderBy(s => s.StartTime).ToList();

        // Segments durations under Keep/Exclude mode
        List<CutSegment> segmentsToProcess;
        if (IsExcludeMode)
        {
            segmentsToProcess = new List<CutSegment>();
            var lastEndTime = TimeSpan.Zero;
            foreach (var excludeSegment in sortedUserSegments)
            {
                if (excludeSegment.StartTime > lastEndTime)
                {
                    segmentsToProcess.Add(new CutSegment { StartTime = lastEndTime, EndTime = excludeSegment.StartTime });
                }
                lastEndTime = excludeSegment.EndTime;
            }
            TimeSpan _verybig = TimeSpan.FromHours(99), mediaDuration = TimeSpan.FromMilliseconds(Player?.Duration ?? 0);
            TimeSpan maxTimeSpan = _verybig > mediaDuration ? _verybig : mediaDuration;
            segmentsToProcess.Add(new CutSegment { StartTime = lastEndTime, EndTime = maxTimeSpan });
        }
        else
        {
            segmentsToProcess = sortedUserSegments;
        }

        var inputPath = file.FilePath;
        var directory = Path.GetDirectoryName(inputPath) ?? ".";
        var fileName = Path.GetFileNameWithoutExtension(inputPath);
        var extension = Path.GetExtension(inputPath);

        if (!MergeClipsAfterCut)
        {
            // --- 1-PASS: output clips ---
            for (int i = 0; i < segmentsToProcess.Count; i++)
            {
                var segment = segmentsToProcess[i];
                var outputPath = Path.Combine(directory, $"{fileName}.part{i + 1}{extension}");
                sb.AppendLine(CreateCutCommand(inputPath, outputPath, segment.StartTime, segment.EndTime, settings));
            }
        }
        else
        {
            // --- 2-PASS: Cut to temp files, then merge ---
            var tempFilePaths = new List<string>();
            var tempDir = settings.TempFolderPath;
            Directory.CreateDirectory(tempDir);
            var fileUniqueId = Guid.NewGuid().ToString("N")[..8];

            // Pass 1: temporary segments files
            for (int i = 0; i < segmentsToProcess.Count; i++)
            {
                var segment = segmentsToProcess[i];
                var tempExtension = SelectedConcatMethod == ConcatMethod.Protocol ? ".ts" : extension;
                var tempPath = Path.Combine(tempDir, $"_mediaedit_{fileUniqueId}_{i}{tempExtension}");
                tempFilePaths.Add(tempPath);

                sb.AppendLine(CreateCutCommand(inputPath, tempPath, segment.StartTime, segment.EndTime, settings));
            }

            // Pass 2: to merge temp segments
            var outputPath = Path.Combine(directory, $"{fileName}.clips_merged{extension}");
            string ffmpegExecutable = $"\"{settings.FfmpegPath}\"";
            if (SelectedConcatMethod == ConcatMethod.Protocol)
            {
                var concatString = string.Join("|", tempFilePaths);
                sb.AppendLine($"{ffmpegExecutable} -y -i \"concat:{concatString}\" -c copy \"{outputPath}\"");
            }
            else // Concat Demuxer
            {
                var fileListPath = Path.Combine(tempDir, $"_mediaedit_list_{fileUniqueId}.txt");
                var fileListContent = string.Join(Environment.NewLine, tempFilePaths.Select(p => $"file '{p}'"));
                try { File.WriteAllText(fileListPath, fileListContent); }
                catch (Exception e) { return $"# ERROR: Could not write temporary file list: {e.Message}"; }

                sb.AppendLine($"{ffmpegExecutable} -y -f concat -safe 0 -i \"{fileListPath}\" -c copy \"{outputPath}\"");
                tempFilePaths.Add(fileListPath);
            }

            if (settings.ClearTempPolicy == TempFileClearPolicy.AfterTask)
            {
                foreach (var tempFile in tempFilePaths)
                {
                    sb.AppendLine($"cmd /c del \"{Path.GetFullPath(tempFile)}\"");
                }
            }
        }

        return sb.ToString();
    }

    private string CreateCutCommand(string inputPath, string outputPath, TimeSpan startTime, TimeSpan endTime, ApplicationSettings settings)
    {
        var ffmpegExecutable = $"\"{settings.FfmpegPath}\"";
        var startTimeFormatted = startTime.ToString(@"hh\:mm\:ss\.fff");
        var toArgument = $"-to {endTime:hh\\:mm\\:ss\\.fff}";
        // no need h264_mp4toannexb on current ffmpeg versions for h264
        var codecOptions = "-codec copy";
        
        return $"{ffmpegExecutable} -y -ss {startTimeFormatted} {toArgument} -accurate_seek -i \"{inputPath}\" {codecOptions} -avoid_negative_ts 1 \"{outputPath}\"";
    }
}