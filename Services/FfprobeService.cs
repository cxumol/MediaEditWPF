using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using MediaEditWPF.Models;

namespace MediaEditWPF.Services;

public class FfprobeService
{
    public async Task<MediaMetadata?> GetMetadataAsync(string ffprobePath, string filePath)
    {
        if (string.IsNullOrWhiteSpace(ffprobePath) || !File.Exists(ffprobePath))
        {
            Debug.WriteLine("ffprobe path is not configured or the file does not exist.");
            return null;
        }

        if (!File.Exists(filePath))
        {
            Debug.WriteLine($"Media file not found: {filePath}");
            return null;
        }

        var arguments = $"-v quiet -print_format json -show_format -show_streams \"{filePath}\"";
        
        var processStartInfo = new ProcessStartInfo
        {
            FileName = ffprobePath,
            Arguments = arguments,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8 // Ensure correct encoding for JSON
        };

        using var process = new Process { StartInfo = processStartInfo };
        
        try
        {
            process.Start();
            string jsonOutput = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();

            if (process.ExitCode != 0)
            {
                Debug.WriteLine($"ffprobe failed for '{filePath}' with exit code {process.ExitCode}.");
                return null;
            }
            
            return ParseFfprobeJson(jsonOutput);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Exception while running ffprobe for '{filePath}': {ex.Message}");
            return null;
        }
    }

    private MediaMetadata? ParseFfprobeJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            
            var metadata = new MediaMetadata();
            
            // Get format info
            if (root.TryGetProperty("format", out var formatElement))
            {
                if (formatElement.TryGetProperty("format_name", out var formatName))
                {
                    metadata.FormatName = formatName.GetString();
                }
            }
            
            // Find video and audio streams
            if (root.TryGetProperty("streams", out var streamsElement))
            {
                foreach (var stream in streamsElement.EnumerateArray())
                {
                    if (stream.TryGetProperty("codec_type", out var codecType))
                    {
                        var type = codecType.GetString();
                        if (type == "video" && metadata.VideoCodec == null) // Take first video stream
                        {
                            if (stream.TryGetProperty("codec_name", out var codecName)) metadata.VideoCodec = codecName.GetString();
                            if (stream.TryGetProperty("width", out var width)) metadata.Width = width.GetInt32();
                            if (stream.TryGetProperty("height", out var height)) metadata.Height = height.GetInt32();
                            if (stream.TryGetProperty("r_frame_rate", out var frameRate)) metadata.FrameRate = frameRate.GetString();
                        }
                        else if (type == "audio" && metadata.AudioCodec == null) // Take first audio stream
                        {
                            if (stream.TryGetProperty("codec_name", out var codecName)) metadata.AudioCodec = codecName.GetString();
                            if (stream.TryGetProperty("channels", out var channels)) metadata.AudioChannels = channels.GetInt32();
                            if (stream.TryGetProperty("sample_rate", out var sampleRate)) metadata.SampleRate = sampleRate.GetString();
                        }
                    }
                }
            }
            return metadata;
        }
        catch (JsonException ex)
        {
            Debug.WriteLine($"Failed to parse ffprobe JSON: {ex.Message}");
            return null;
        }
    }
}