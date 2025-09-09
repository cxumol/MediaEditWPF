using System.Collections.ObjectModel;
using MediaEditWPF.Models;

namespace MediaEditWPF.ViewModels;

public interface IScenarioViewModel
{
    event Action? ParametersChanged;
    string GenerateCommands(ObservableCollection<MediaFile> mediaFiles, ApplicationSettings settings);
}

public interface ISegmentProvider
{
    ObservableCollection<CutSegment> Segments { get; }
}