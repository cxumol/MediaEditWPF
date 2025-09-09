using CommunityToolkit.Mvvm.ComponentModel;

namespace MediaEditWPF.Models;

// Metadata extracted by ffprobe.
public partial class MediaMetadata : ObservableObject
{
    [ObservableProperty]
    private string? _formatName;

    [ObservableProperty]
    private string? _videoCodec;
    
    [ObservableProperty]
    private int _width;

    [ObservableProperty]
    private int _height;

    [ObservableProperty]
    private string? _frameRate; // e.g., "24/1", "30000/1001"

    [ObservableProperty]
    private string? _audioCodec;

    [ObservableProperty]
    private int _audioChannels;

    [ObservableProperty]
    private string? _sampleRate;

    public string Resolution => $"{Width}x{Height}";
}