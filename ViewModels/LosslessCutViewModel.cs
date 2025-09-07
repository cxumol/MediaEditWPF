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
    }

    public ObservableCollection<CutSegment> Segments { get; } = new();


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
        var myCutSegment = new CutSegment{StartTime = time, EndTime = time + DefaultSegmentDuration};

        myCutSegment.PropertyChanged += (s, e) => ParametersChanged?.Invoke();
        
        Segments.Add(myCutSegment);
        SelectedSegment = myCutSegment;
        ParametersChanged?.Invoke();
    }

    [RelayCommand(CanExecute = nameof(CanRemoveSegment))]
    private void RemoveSegment()
    {
        if (SelectedSegment != null)
        {
            Segments.Remove(SelectedSegment);
            ParametersChanged?.Invoke();
        }
    }

    private bool CanRemoveSegment() => SelectedSegment != null;

    public void UpdateAllSegmentsDuration(long duration)
    {
        _currentMediaDuration = duration;
    }
    
    /// <summary>
    /// Finds the nearest start or end handle of the currently selected segment
    /// and updates its time to the provided value.
    /// </summary>
    /// <param name="clickedTime">The time corresponding to the user's double-click.</param>
    public void UpdateNearestSegmentHandle(TimeSpan clickedTime)
    {
        if (SelectedSegment == null)
        {
            // If no segment is selected, do nothing.
            // Or, as a future improvement, you could find the nearest handle on ANY segment.
            return;
        }

        // Calculate distance to start and end handles
        var distanceToStart = Math.Abs((clickedTime - SelectedSegment.StartTime).TotalMilliseconds);
        var distanceToEnd = Math.Abs((clickedTime - SelectedSegment.EndTime).TotalMilliseconds);

        if (distanceToStart < distanceToEnd)
        {
            // Closer to the start handle, update StartTime
            // Ensure start time doesn't go past end time
            SelectedSegment.StartTime = clickedTime > SelectedSegment.EndTime ? SelectedSegment.EndTime : clickedTime;
        }
        else
        {
            // Closer to the end handle, update EndTime
            // Ensure end time doesn't go before start time
            SelectedSegment.EndTime = clickedTime < SelectedSegment.StartTime ? SelectedSegment.StartTime : clickedTime;
        }

        // The PropertyChanged event on the segment will trigger ParametersChanged?.Invoke()
        // which in turn updates the command preview.
    }

    public string GenerateCommands(ObservableCollection<MediaFile> mediaFiles)
    {
        if (!mediaFiles.Any() || !Segments.Any())
        {
            return "No media files or cut segments defined.";
        }

        if (IsExcludeMode)
        {
            return "Exclude mode (2-pass) is not yet implemented.";
        }

        var sb = new StringBuilder();

        foreach (var file in mediaFiles)
        {
            var inputPath = file.FilePath;
            var directory = Path.GetDirectoryName(inputPath) ?? ".";
            var fileName = Path.GetFileNameWithoutExtension(inputPath);
            var extension = Path.GetExtension(inputPath);

            // Sort segments by StartTime to ensure logical output file numbering
            var sortedSegments = Segments.OrderBy(s => s.StartTime).ToList();

            for (int i = 0; i < sortedSegments.Count; i++)
            {
                var segmentVM = sortedSegments[i];
                var outputPath = Path.Combine(directory, $"{fileName}.cut{i + 1}{extension}");

                var startTimeFormatted = segmentVM.StartTime.ToString(@"hh\:mm\:ss\.fff");
                var endTimeFormatted = segmentVM.EndTime.ToString(@"hh\:mm\:ss\.fff");

                sb.AppendLine($"ffmpeg -ss {startTimeFormatted} -to {endTimeFormatted} -accurate_seek -i \"{inputPath}\" -codec copy -avoid_negative_ts 1 \"{outputPath}\"");
            }
        }
        return sb.ToString().Trim();
    }
}