using CommunityToolkit.Mvvm.ComponentModel;
using System.IO;

namespace MediaEditWPF.Models;

public enum TempFileClearPolicy
{
    AfterTask,
    OnExit,
    Keep
}

public partial class ApplicationSettings : ObservableObject
{
    [ObservableProperty]
    private string _ffmpegPath = "ffmpeg.exe";

    [ObservableProperty]
    private string _ffprobePath = "ffprobe.exe";

    [ObservableProperty]
    private string _tempFolderPath = Path.Combine(Path.GetTempPath(), "MediaEditWPF");

    [ObservableProperty]
    private TempFileClearPolicy _clearTempPolicy = TempFileClearPolicy.OnExit;

    [ObservableProperty]
    private string _ChatCompUrl = string.Empty;

    [ObservableProperty]
    private string _apiKey = string.Empty;

    [ObservableProperty]
    private string _apiModel = string.Empty;

    [ObservableProperty]
    private string _apiSystemPrompt = "You are an expert in ffmpeg. Your task is to generate a single-line, complete ffmpeg command for windows cmd.exe based on the user's request. If filenames are not specified, use INPUT_FILE and OUTPUT_FILE as placeholder. Only output the command itself, with no explanation or surrounding text.";
}