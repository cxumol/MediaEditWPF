// ViewModels/CutViewModelBase.cs
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using MediaEditWPF.Models;

namespace MediaEditWPF.ViewModels;

public abstract partial class CutViewModelBase : ViewModelBase, IScenarioViewModel, ISegmentProvider, ITimelineInteractive
{
    public event Action? ParametersChanged;
    public event Action? PauseRequested;
    public event ReviewMessageRequestedEventHandler? ReviewMessageRequested;
    public event Action<TimeSpan>? SeekRequested;
    
    // --- Properties ---
    [ObservableProperty] private bool _isExcludeMode = true;
    [ObservableProperty] private bool _mergeClipsAfterCut = true;
    [ObservableProperty] private ConcatMethod _selectedConcatMethod = ConcatMethod.Protocol;
    [ObservableProperty] private CutSegment? _selectedSegment;

    public ObservableCollection<CutSegment> Segments { get; } = new();

    // --- Timeline Dragging Fields ---
    private CutSegment? _draggedSegment;
    private string? _draggedHandleType;
    public bool IsDraggingSegment { get; private set; } = false;

    /// <summary>
    /// Suffix for the merged output file, e.g., "clips_merged" or "silence_removed".
    /// </summary>
    protected abstract string MergedFileNameSuffix { get; }

    protected CutViewModelBase()
    {
        Segments.CollectionChanged += (s, e) => 
        {
            if (e.NewItems != null) foreach (CutSegment segment in e.NewItems) segment.PropertyChanged += OnSegmentPropertyChanged;
            if (e.OldItems != null) foreach (CutSegment segment in e.OldItems) segment.PropertyChanged -= OnSegmentPropertyChanged;
            ParametersChanged?.Invoke();
        };
    }

    // --- Hooks for Property Changes ---
    partial void OnIsExcludeModeChanged(bool value) => ParametersChanged?.Invoke();
    partial void OnMergeClipsAfterCutChanged(bool value) => ParametersChanged?.Invoke();
    partial void OnSelectedConcatMethodChanged(ConcatMethod value) => ParametersChanged?.Invoke();

    partial void OnSelectedSegmentChanged(CutSegment? oldValue, CutSegment? newValue)
    {
        if (oldValue != null) oldValue.IsActive = false;
        if (newValue != null)
        {
            newValue.IsActive = true;
            SeekRequested?.Invoke(newValue.StartTime);
        }
        ParametersChanged?.Invoke();
        OnSelectedSegmentChangedHook(oldValue, newValue);
    }

    // For derived Class
    protected virtual void OnSelectedSegmentChangedHook(CutSegment? oldValue, CutSegment? newValue) { }
    protected void RequestPause() => PauseRequested?.Invoke();
    protected void RequestParamChange() => ParametersChanged?.Invoke();
    protected void RequestReviewMessages(IEnumerable<string> messages) => ReviewMessageRequested?.Invoke(this, messages);
    
    private void OnSegmentPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        ParametersChanged?.Invoke();
        if (e.PropertyName == nameof(CutSegment.StartTime)) SortSegments();
    }

    protected void SortSegments()
    {
        var sorted = Segments.OrderBy(s => s.StartTime).ToList();
        for (int i = 0; i < sorted.Count; i++)
        {
            var item = sorted[i];
            int oldIndex = Segments.IndexOf(item);
            if (oldIndex != i) Segments.Move(oldIndex, i);
        }
    }

    // --- ITimelineInteractive Implementation ---
    public void StartSegmentDrag(object segment, string? handleType)
    {
        if (segment is not CutSegment cutSegment || string.IsNullOrEmpty(handleType)) return;
        
        IsDraggingSegment = true;
        _draggedSegment = cutSegment;
        _draggedHandleType = handleType;
        SelectedSegment = cutSegment;
        PauseRequested?.Invoke();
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

    public virtual void AddSegmentAt(TimeSpan time) { } // Can be overridden if needed

    // --- Command Generation ---
    public string GenerateCommands(ObservableCollection<MediaFile> mediaFiles, ApplicationSettings settings)
    {
        if (!mediaFiles.Any() || !Segments.Any()) return "# INFO: No media files or cut segments defined.";

        var sb = new StringBuilder();
        // The philosophy is one set of segments for all files
        foreach (var file in mediaFiles) sb.AppendLine(GenerateCommandsForFile(file, settings));
        return sb.ToString().Trim();
    }

    private string GenerateCommandsForFile(MediaFile file, ApplicationSettings settings)
    {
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
            if (file.Duration > lastEndTime) segmentsToProcess.Add(new CutSegment { StartTime = lastEndTime, EndTime = TimeSpan.MaxValue }); // add final segment only if there's time left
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
            for (int i = 0; i < segmentsToProcess.Count; i++)
            {
                var segment = segmentsToProcess[i];
                var outputPath = Path.Combine(directory, $"{fileName}.part{i + 1}{extension}");
                sb.AppendLine(CreateCutCommand(inputPath, outputPath, segment.StartTime, segment.EndTime, settings));
            }
        }
        else
        {
            var tempFilePaths = new List<string>();
            var tempDir = settings.TempFolderPath;
            Directory.CreateDirectory(tempDir);
            var fileUniqueId = Guid.NewGuid().ToString("N")[..8];

            for (int i = 0; i < segmentsToProcess.Count; i++)
            {
                var segment = segmentsToProcess[i];
                var tempExtension = SelectedConcatMethod == ConcatMethod.Protocol ? ".ts" : extension;
                var tempPath = Path.Combine(tempDir, $"_mediaedit_{fileUniqueId}_{i}{tempExtension}");
                tempFilePaths.Add(tempPath);
                sb.AppendLine(CreateCutCommand(inputPath, tempPath, segment.StartTime, segment.EndTime, settings));
            }

            var outputPath = Path.Combine(directory, $"{fileName}.{MergedFileNameSuffix}{extension}");
            string ffmpeg = $"\"{settings.FfmpegPath}\"";
            if (SelectedConcatMethod == ConcatMethod.Protocol)
            {
                var concatString = string.Join("|", tempFilePaths);
                sb.AppendLine($"{ffmpeg} -y -i \"concat:{concatString}\" -c copy \"{outputPath}\"");
            }
            else // Concat Demuxer
            {
                var fileListPath = Path.Combine(tempDir, $"_mediaedit_list_{fileUniqueId}.txt");
                try 
                {
                    File.WriteAllLines(fileListPath, tempFilePaths.Select(p => $"file '{p}'"), new UTF8Encoding(false) ); // Encoding.UTF8 if BOM
                }
                catch (Exception e) 
                {
                    return $"# ERROR: Could not write temporary file list: {e.Message}";
                }
                sb.AppendLine($"{ffmpeg} -y -f concat -safe 0 -i \"{fileListPath}\" -c copy \"{outputPath}\"");
                tempFilePaths.Add(fileListPath); // Also schedule list for deletion
            }

            if (settings.ClearTempPolicy == TempFileClearPolicy.AfterTask)
            {
                foreach (var tempFile in tempFilePaths) sb.AppendLine($"cmd /c del \"{Path.GetFullPath(tempFile)}\"");
            }
        }

        return sb.ToString();
    }

    private string CreateCutCommand(string inputPath, string outputPath, TimeSpan startTime, TimeSpan endTime, ApplicationSettings settings)
    {
        var ffmpeg = $"\"{settings.FfmpegPath}\"";
        var startArg = startTime.ToString(@"hh\:mm\:ss\.fff");
        var toArg = (endTime == TimeSpan.MaxValue || endTime == TimeSpan.Zero || endTime.TotalMilliseconds <= startTime.TotalMilliseconds)  ? "" : $"-to {endTime:hh\\:mm\\:ss\\.fff}";
        
        return $"{ffmpeg} -y -ss {startArg} {toArg} -accurate_seek -i \"{inputPath}\" -c copy -avoid_negative_ts 1 \"{outputPath}\"";
    }
}