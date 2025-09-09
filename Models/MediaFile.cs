using CommunityToolkit.Mvvm.ComponentModel;

namespace MediaEditWPF.Models;

public partial class MediaFile : ObservableObject
{
    [ObservableProperty]
    private string _filePath = string.Empty;

    [ObservableProperty]
    private TimeSpan _duration;
    
    [ObservableProperty]
    private MediaMetadata? _metadata;
}