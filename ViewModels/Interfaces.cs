using System.Collections.ObjectModel;
using MediaEditWPF.Models;

namespace MediaEditWPF.ViewModels;

public enum ConcatMethod
{
    Protocol, // concat:temp1.ts|temp2.ts
    Demuxer   // -f concat -safe 0 -i _.txt -c copy
}

public delegate void ReviewMessageRequestedEventHandler(object sender, IEnumerable<string> messages);
public interface IScenarioViewModel
{
    event Action? ParametersChanged;
    event Action? PauseRequested;
    event ReviewMessageRequestedEventHandler? ReviewMessageRequested;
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

public interface IActiveMediaDependent
{
    /// <summary>
    /// Called by the MainViewModel when the active media file changes.
    /// </summary>
    /// <param name="newMediaFile">The new active media file, or null if none.</param>
    void SetActiveMediaFile(MediaFile? newMediaFile);
}