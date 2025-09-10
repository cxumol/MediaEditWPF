using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using MediaEditWPF.Models;
using MediaEditWPF.Services;

namespace MediaEditWPF.ViewModels;

public partial class RemuxDemuxViewModel : ViewModelBase, IScenarioViewModel, IActiveMediaDependent
{
    public event Action? ParametersChanged;
    public event Action? PauseRequested;
    public event ReviewMessageRequestedEventHandler? ReviewMessageRequested;
    
    [ObservableProperty]
    private int _selectedTabIndex = 0; // 0 for Remux, 1 for Demux

    [ObservableProperty]
    private string _remuxContainer = ".mkv";

    public ObservableCollection<StreamInfo> MediaStreams { get; } = new();

    public RemuxDemuxViewModel()
    {
        MediaStreams.CollectionChanged += (s, e) => ParametersChanged?.Invoke();
    }
    
    partial void OnSelectedTabIndexChanged(int value) => ParametersChanged?.Invoke();
    partial void OnRemuxContainerChanged(string value) => ParametersChanged?.Invoke();

    public void UpdateMediaStreams(ObservableCollection<StreamInfo> streams)
    {
        MediaStreams.Clear();
        foreach (var stream in streams) MediaStreams.Add(stream);
    }
    public void SetActiveMediaFile(MediaFile? newMediaFile)
    {
        if (newMediaFile == null) MediaStreams.Clear();
        var streams = newMediaFile?.Streams ?? new ObservableCollection<StreamInfo>();
        UpdateMediaStreams(streams);
    }
    
    public string GenerateCommands(ObservableCollection<MediaFile> mediaFiles, ApplicationSettings settings)
    {
        if (!mediaFiles.Any()) return "# INFO: Load a media file.";

        var sb = new StringBuilder();
        var ffmpeg = $"\"{settings.FfmpegPath}\"";

        foreach (var file in mediaFiles) // This tool's philosophy: one setting for all files
        {
            var input = $"\"{file.FilePath}\"";
            var name = Path.GetFileNameWithoutExtension(file.FilePath);
            var dir = Path.GetDirectoryName(file.FilePath) ?? ".";

            if (SelectedTabIndex == 0) // Remux
            {
                var output = $"\"{Path.Combine(dir, $"{name}.remux{RemuxContainer}")}\"";
                sb.AppendLine($"{ffmpeg} -y -i {input} -c copy -map 0 {output}");
            }
            else // Demux
            {
                var selectedStreams = MediaStreams.Where(s => s.IsSelected).ToList();
                if (!selectedStreams.Any())
                {
                    sb.AppendLine($"# WARNING: No streams selected for demuxing '{name}'.");
                    continue;
                }
                foreach (var stream in selectedStreams)
                {
                    var ext = GetExtensionForCodec(stream.CodecName, stream.CodecType);
                    var streamOutput = $"\"{Path.Combine(dir, $"{name}.stream{stream.Index}{ext}")}\"";
                    sb.AppendLine($"{ffmpeg} -y -i {input} -map 0:{stream.Index} -c copy {streamOutput}");
                }
            }
        }
        return sb.ToString();
    }

    private string GetExtensionForCodec(string? codec, string? type)
    {
        if (type == "video")
        {
            return codec switch
            {
                "h264" => ".h264",
                "hevc" => ".h265",
                "vp9" => ".ivf",
                "av1" => ".ivf",
                _ => ".mkv"
            };
        }
        if (type == "audio")
        {
            return codec switch
            {
                "aac" => ".aac",
                "mp3" => ".mp3",
                "ac3" => ".ac3",
                "eac3" => ".eac3",
                "opus" => ".opus",
                "flac" => ".flac",
                _ => ".mka"
            };
        }
        if (type == "subtitle")
        {
            return codec switch
            {
                "subrip" => ".srt",
                "ass" => ".ass",
                _ => ".sup"
            };
        }
        return ".bin";
    }
}