using CommunityToolkit.Mvvm.ComponentModel;

namespace MediaEditWPF.Models;

public partial class StreamInfo : ObservableObject
{
    [ObservableProperty]
    private int _index;

    [ObservableProperty]
    private string? _codecType; // "video", "audio", "subtitle"

    [ObservableProperty]
    private string? _codecName;

    [ObservableProperty]
    private string? _language;

    [ObservableProperty]
    private string? _details; // e.g., "1920x1080", "stereo, 48000 Hz"

    [ObservableProperty]
    private bool _isSelected = true; // For demuxing, default to selected

    public string DisplayName => $"[{Index}] {CodecType?.ToUpper()}: {CodecName} ({Language ?? "und"}) - {Details}";
}