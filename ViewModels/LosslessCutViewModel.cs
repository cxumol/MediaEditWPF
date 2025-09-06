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
        var myCutSegment = new CutSegment { StartTime = TimeSpan.Zero, EndTime = TimeSpan.FromSeconds(10) };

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
                
                sb.AppendLine($"-ss {startTimeFormatted} -to {endTimeFormatted} -accurate_seek -i \"{inputPath}\" -codec copy -avoid_negative_ts 1 \"{outputPath}\"");
            }
        }
        return sb.ToString().Trim();
    }
}