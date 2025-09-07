using System.Collections.ObjectModel;
using MediaEditWPF.Models;

namespace MediaEditWPF.ViewModels;

// An interface for ViewModels that can generate ffmpeg commands.
public interface IScenarioViewModel
{
    event Action? ParametersChanged;
    string GenerateCommands(ObservableCollection<MediaFile> mediaFiles, ApplicationSettings settings);
}