using System.Text;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Collections.ObjectModel; 
using MediaEditWPF.Models;


namespace MediaEditWPF.Services;

public class FfprobeService
{
    private readonly ProcessExecutionService _processService;
    public FfprobeService(ProcessExecutionService processService)
    {
        _processService = processService;
    }

    public async Task<Tuple<MediaMetadata?, ObservableCollection<StreamInfo>>> GetMediaDetailsAsync(string ffprobePath, string filePath, FfmpegTask? associatedTask = null)
    {
        var metadata = new MediaMetadata();
        var streams = new ObservableCollection<StreamInfo>();
        if (string.IsNullOrWhiteSpace(ffprobePath))
        {
            Debug.WriteLine("ffprobe path is not configured or the file does not exist.");
            return Tuple.Create<MediaMetadata?, ObservableCollection<StreamInfo>>(null, streams);
        }

        if (!File.Exists(filePath))
        {
            Debug.WriteLine($"Media file not found: {filePath}");
            return Tuple.Create<MediaMetadata?, ObservableCollection<StreamInfo>>(null, streams);
        }

        var arguments = $"-v quiet -print_format json -show_format -show_streams \"{filePath}\"";
        if (associatedTask != null)
        {
            associatedTask.Status = FfmpegTask.TaskStatus.Running;
            associatedTask.LogOutput = $"Executing: {ffprobePath} {arguments}\n\n";
        }

        try
        {
            var result = await _processService.RunAndGetOutputAsync(ffprobePath, arguments);
            
            if (associatedTask != null)
            {
                associatedTask.ExitCode = result.ExitCode;
                associatedTask.Status = result.ExitCode == 0 ? FfmpegTask.TaskStatus.Completed : FfmpegTask.TaskStatus.Failed;
                associatedTask.LogOutput += result.StandardError; // ffprobe might output warnings to stderr
                if (result.ExitCode != 0) associatedTask.LogOutput += $"\nffprobe failed for '{filePath}' with exit code {result.ExitCode}.";
            }
            
            if (result.ExitCode != 0)
            {
                Debug.WriteLine($"ffprobe failed for '{filePath}' with exit code {result.ExitCode}.");
                return Tuple.Create<MediaMetadata?, ObservableCollection<StreamInfo>>(null, new ObservableCollection<StreamInfo>());
            }
            
            
            ParseFfprobeJson(result.StandardOutput, metadata, streams);
            return Tuple.Create<MediaMetadata?, ObservableCollection<StreamInfo>>(metadata, streams);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Exception while running ffprobe for '{filePath}': {ex.Message}");
            if (associatedTask != null)
            {
                associatedTask.LogOutput += $"\n--- FATAL ERROR ---\n{ex.Message}";
                associatedTask.Status = FfmpegTask.TaskStatus.Failed;
                associatedTask.ExitCode = -1;
            }
            return Tuple.Create<MediaMetadata?, ObservableCollection<StreamInfo>>(null, new ObservableCollection<StreamInfo>());
        }
    }

    private void ParseFfprobeJson(string json, MediaMetadata metadata, ObservableCollection<StreamInfo> streams)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            
            if (root.TryGetProperty("format", out var formatElement) &&
                formatElement.TryGetProperty("format_name", out var formatName))
            {
                metadata.FormatName = formatName.GetString();
            }
            
            if (root.TryGetProperty("streams", out var streamsElement))
            {
                bool firstVideo = true, firstAudio = true;
                foreach (var stream in streamsElement.EnumerateArray())
                {
                    var streamInfo = new StreamInfo();
                    if (stream.TryGetProperty("index", out var index)) streamInfo.Index = index.GetInt32();
                    if (stream.TryGetProperty("codec_type", out var codecType)) streamInfo.CodecType = codecType.GetString();
                    if (stream.TryGetProperty("codec_name", out var codecName)) streamInfo.CodecName = codecName.GetString();
                    if (stream.TryGetProperty("tags", out var tags) && tags.TryGetProperty("language", out var lang))
                        streamInfo.Language = lang.GetString();

                    if (streamInfo.CodecType == "video")
                    {
                        var w = stream.TryGetProperty("width", out var width) ? width.GetInt32() : 0;
                        var h = stream.TryGetProperty("height", out var height) ? height.GetInt32() : 0;
                        var fr = stream.TryGetProperty("r_frame_rate", out var frameRate) ? frameRate.GetString() : "N/A";
                        streamInfo.Details = $"{w}x{h}, {fr}";
                        
                        if (firstVideo)
                        {
                            metadata.VideoCodec = streamInfo.CodecName;
                            metadata.Width = w;
                            metadata.Height = h;
                            metadata.FrameRate = fr;
                            firstVideo = false;
                        }
                    }
                    else if (streamInfo.CodecType == "audio")
                    {
                        var ch = stream.TryGetProperty("channels", out var channels) ? channels.GetInt32() : 0;
                        var sr = stream.TryGetProperty("sample_rate", out var sampleRate) ? sampleRate.GetString() : "N/A";
                        streamInfo.Details = $"{ch} channels, {sr} Hz";

                        if (firstAudio)
                        {
                            metadata.AudioCodec = streamInfo.CodecName;
                            metadata.AudioChannels = ch;
                            metadata.SampleRate = sr;
                            firstAudio = false;
                        }
                    }
                    streams.Add(streamInfo);
                }
            }
        }
        catch (JsonException ex)
        {
            Debug.WriteLine($"Failed to parse ffprobe JSON: {ex.Message}");
        }
    }
}