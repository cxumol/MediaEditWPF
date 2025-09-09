using System.Collections.ObjectModel;
using MediaEditWPF.Models;

namespace MediaEditWPF.ViewModels;

public interface IScenarioViewModel
{
    event Action? ParametersChanged;
    event Action? PauseRequested;
    string GenerateCommands(ObservableCollection<MediaFile> mediaFiles, ApplicationSettings settings);
}

public interface ISegmentProvider
{
    ObservableCollection<CutSegment> Segments { get; }
}

public interface ITimelineInteractive
{
    void StartSegmentDrag(object segment, string? handleType);
    void UpdateSegmentDrag(TimeSpan newTime);
    void EndSegmentDrag();
    void AddSegmentAt(TimeSpan time);
    bool IsDraggingSegment { get; }
}