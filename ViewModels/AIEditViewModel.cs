using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaEditWPF.Models;
using MediaEditWPF.Services;

namespace MediaEditWPF.ViewModels;

public partial class AIEditViewModel : ViewModelBase, IScenarioViewModel
{
    private readonly AIService _aiService;
    public event Action? ParametersChanged;
    public event Action? PauseRequested;
    public event ReviewMessageRequestedEventHandler? ReviewMessageRequested;
    
    [ObservableProperty]
    private string _userPrompt = "Convert the video to webm format with VP9 codec and Opus audio.";

    [ObservableProperty]
    private string _generatedCommand = string.Empty;

    [ObservableProperty]
    private bool _isGenerating;

    public AIEditViewModel(AIService aiService)
    {
        _aiService = aiService;
    }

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
        if (string.IsNullOrWhiteSpace(GeneratedCommand) || GeneratedCommand.StartsWith("# ERROR"))
        {
            return GeneratedCommand;
        }

        if (!mediaFiles.Any())
        {
            return "# INFO: Load a media file to apply the command to.";
        }

        // Replace placeholder with actual file path
        var finalCommands = new System.Text.StringBuilder();
        foreach (var file in mediaFiles)
        {
            var inputPath = $"\"{file.FilePath}\"";
            var outDir = Path.GetDirectoryName(file.FilePath) ?? ".";
            var outName = $"{Path.GetFileNameWithoutExtension(file.FilePath)}.ai_edited";
            // A smarter replace might be needed, but this covers simple cases.
            var cmd = GeneratedCommand.Replace("INPUT_FILE", inputPath)
                                      .Replace("OUTPUT_FILE", $"\"{Path.Combine(outDir, outName)}\""); // Simple placeholder
            finalCommands.AppendLine(cmd);
        }
        
        return finalCommands.ToString();
    }
}