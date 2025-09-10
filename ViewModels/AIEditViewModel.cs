using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaEditWPF.Models;
using MediaEditWPF.Services;

namespace MediaEditWPF.ViewModels;

public partial class AIEditViewModel : ViewModelBase, IScenarioViewModel, IActiveMediaDependent
{
    private readonly AIService _aiService;
    public event Action? ParametersChanged;
    public event Action? PauseRequested;
    public event ReviewMessageRequestedEventHandler? ReviewMessageRequested;

    [ObservableProperty] private MediaFile? _activeMediaFile;
    [ObservableProperty] private string _userPrompt = "Convert the file to mkv with libx265 and aac";


    [ObservableProperty]
    private string _generatedCommand = string.Empty;

    [ObservableProperty]
    private bool _isGenerating;

    public AIEditViewModel(AIService aiService)
    {
        _aiService = aiService;
    }
    public void SetActiveMediaFile(MediaFile? newMediaFile)
    {
        ActiveMediaFile = newMediaFile;
        InsertFilenameCommand.NotifyCanExecuteChanged();
    }
    
    [RelayCommand(CanExecute = nameof(CanInsertFilename))]
    private void InsertFilename()
    {
        if (ActiveMediaFile != null) UserPrompt += $"\n\"{Path.GetFileName(ActiveMediaFile.FilePath)}\"";
    }
    private bool CanInsertFilename() => ActiveMediaFile != null;

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private async Task GenerateCommandAsync(ApplicationSettings settings)
    {
        IsGenerating = true;
        GeneratedCommand = await _aiService.GenerateCommandAsync(UserPrompt, settings);
        ParametersChanged?.Invoke();
        IsGenerating = false;
    }

    private bool CanGenerate() => !IsGenerating && !string.IsNullOrWhiteSpace(UserPrompt);
    
    public string GenerateCommands(ObservableCollection<MediaFile> mediaFiles, ApplicationSettings settings)
    {
        if (string.IsNullOrWhiteSpace(GeneratedCommand) || GeneratedCommand.StartsWith("# ERROR")) return GeneratedCommand;

        if (!mediaFiles.Any()) return "# INFO: Load a media file to apply the command to.";

        // Replace placeholder with actual file path
        var finalCommands = new System.Text.StringBuilder();
        foreach (var file in mediaFiles)
        {
            var inputPath = $"\"{file.FilePath}\"";
            var outDir = Path.GetDirectoryName(file.FilePath) ?? ".";
            var outName = $"{Path.GetFileNameWithoutExtension(file.FilePath)}.ai_edited{Path.GetExtension(file.FilePath)}";
            // may need smarter replace
            var cmd = GeneratedCommand.Replace("INPUT_FILE", inputPath)
                                      .Replace("OUTPUT_FILE", $"\"{Path.Combine(outDir, outName)}\"");
            finalCommands.AppendLine(cmd);
        }
        
        return finalCommands.ToString();
    }
}