using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaEditWPF.Models;

namespace MediaEditWPF.ViewModels;

public partial class LosslessCutViewModel : CutViewModelBase
{
    public PlayerViewModel? Player { get; set; }
    protected override string MergedFileNameSuffix => "clips_merged";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DefaultSegmentDurationSeconds))]
    private TimeSpan _defaultSegmentDuration = TimeSpan.FromSeconds(10);
    
    public double DefaultSegmentDurationSeconds
    {
        get => DefaultSegmentDuration.TotalSeconds;
        set
        {
            if (value > 0) DefaultSegmentDuration = TimeSpan.FromSeconds(value);
        }
    }
    
    public LosslessCutViewModel()
    {
        IsExcludeMode = false; // Default for lossless cut is to keep segments
        ClearSegmentsCommand.NotifyCanExecuteChanged();
    }
    
    partial void OnDefaultSegmentDurationChanged(TimeSpan value) => RequestParamChange();

    protected override void OnSelectedSegmentChangedHook(CutSegment? oldValue, CutSegment? newValue) => RemoveSegmentCommand.NotifyCanExecuteChanged();


    [RelayCommand]
    private void AddSegment()
    {
        var currentTime = Player?.Time ?? 0;
        var newStartTime = TimeSpan.FromMilliseconds(currentTime);
        AddSegmentAt(newStartTime);
    }

    public override void AddSegmentAt(TimeSpan time)
    {
        // RequestPause();
        var mediaDuration = Player?.Duration ?? 0;
        var myEndTime = time + DefaultSegmentDuration;
        if (mediaDuration > 0 && myEndTime.TotalMilliseconds > mediaDuration) myEndTime = TimeSpan.FromMilliseconds(mediaDuration);
        var myCutSegment = new CutSegment { StartTime = time, EndTime = myEndTime };
        Segments.Add(myCutSegment);
        SortSegments();
        SelectedSegment = myCutSegment;
    }
    
    [RelayCommand(CanExecute = nameof(CanRemoveSegment))]
    private void RemoveSegment()
    {
        if (SelectedSegment != null) Segments.Remove(SelectedSegment);
    }
    private bool CanRemoveSegment() => SelectedSegment != null;

    [RelayCommand(CanExecute = nameof(CanClearSegments))]
    private void ClearSegments() => Segments.Clear();
    private bool CanClearSegments() => Segments.Any();
}