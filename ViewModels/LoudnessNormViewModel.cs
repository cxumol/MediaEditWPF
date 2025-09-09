using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using MediaEditWPF.Models;

namespace MediaEditWPF.ViewModels;

public partial class LoudnessNormViewModel : ViewModelBase, IScenarioViewModel
{
    public event Action? ParametersChanged;
    public event Action? PauseRequested;
    public event ReviewMessageRequestedEventHandler? ReviewMessageRequested;

    [ObservableProperty] private double _targetI = -23.0;
    [ObservableProperty] private double _targetLra = 7.0;
    [ObservableProperty] private double _targetTp = -2.0;

    partial void OnTargetIChanged(double value) => ParametersChanged?.Invoke();
    partial void OnTargetLraChanged(double value) => ParametersChanged?.Invoke();
    partial void OnTargetTpChanged(double value) => ParametersChanged?.Invoke();

    public string GenerateCommands(ObservableCollection<MediaFile> mediaFiles, ApplicationSettings settings)
    {
        if (!mediaFiles.Any()) return "# INFO: Load media files to normalize.";
        
        var sb = new StringBuilder();
        var ffmpeg = $"\"{settings.FfmpegPath}\"";

        foreach (var file in mediaFiles)
        {
            var input = $"\"{file.FilePath}\"";
            var ext = Path.GetExtension(file.FilePath);
            var name = Path.GetFileNameWithoutExtension(file.FilePath);
            var dir = Path.GetDirectoryName(file.FilePath) ?? ".";
            var output = $"\"{Path.Combine(dir, $"{name}.normalized{ext}")}\"";

            string filter = $"loudnorm=I={TargetI}:LRA={TargetLra}:TP={TargetTp}";

            sb.AppendLine($"{ffmpeg} -y -i {input} -af \"{filter}\" -ar 48000 -c:v copy {output}");
        }
        
        return sb.ToString();
    }
}